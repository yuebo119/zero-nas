using System.Text;
using Hangfire;
using Hangfire.Storage.SQLite;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Nexus.API.Endpoints;
using Nexus.API.Hubs;
using Nexus.API.Middleware;
using Nexus.API.Services;
using Microsoft.AspNetCore.Localization;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Docker;
using Nexus.Infrastructure.Docker.Terminal;
using Nexus.Infrastructure.Jobs;
using Nexus.API.Extensions;
using Nexus.Infrastructure.Health;
using Nexus.Infrastructure.Storage;
using Scalar.AspNetCore;
using Serilog;

// ========================================
// Serilog 早期初始化（用于捕获启动错误）
// ========================================
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("正在启动 Nexus NAS API...");

    var builder = WebApplication.CreateBuilder(args);

    // ========================================
    // Serilog 配置（测试环境跳过）
    // ========================================
    if (!builder.Environment.IsEnvironment("Testing"))
    {
        builder.Host.UseSerilog((context, services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithThreadId()
                // 添加 TraceId 和 SpanId 关联（从 Activity.Current 读取）
                .Enrich.With(new Nexus.API.Observability.ActivityEnricher());

            // 配置 Serilog OpenTelemetry Sink（当 OtlpEndpoint 配置时启用）
            var observabilityOptions = context.Configuration
                .GetSection(Nexus.Core.Configuration.ObservabilityOptions.SectionName)
                .Get<Nexus.Core.Configuration.ObservabilityOptions>();

            if (!string.IsNullOrWhiteSpace(observabilityOptions?.OtlpEndpoint))
            {
                configuration.WriteTo.OpenTelemetry(opts =>
                {
                    opts.Endpoint = observabilityOptions.OtlpEndpoint;
                    opts.Protocol = observabilityOptions.OtlpProtocol.Equals("http", StringComparison.OrdinalIgnoreCase)
                        ? Serilog.Sinks.OpenTelemetry.OtlpProtocol.HttpProtobuf
                        : Serilog.Sinks.OpenTelemetry.OtlpProtocol.Grpc;
                    opts.ResourceAttributes = new Dictionary<string, object>
                    {
                        ["service.name"] = observabilityOptions.ServiceName,
                        ["service.version"] = observabilityOptions.ServiceVersion
                    };
                });
            }
        });
    }

    // ========================================
    // 服务配置
    // ========================================

    // 添加 OpenAPI 支持
    builder.Services.AddOpenApi(options =>
    {
        // 注册健康检查与可观测性端点的 OpenAPI 文档转换器
        // 为 MapHealthChecks/MapPrometheusScrapingEndpoint 端点补充响应 Schema 和示例
        // 使用 delegate 方式避免跨程序集类型引用问题
        options.AddDocumentTransformer((document, context, cancellationToken) =>
        {
            Nexus.API.OpenApi.HealthCheckOpenApiEnricher.EnrichDocument(document);
            return Task.CompletedTask;
        });
    });

    // 配置 JSON 序列化选项（确保使用 camelCase，枚举序列化为字符串）
    builder.Services.ConfigureHttpJsonOptions(options =>
    {
        options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.SerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
        // 枚举序列化为字符串（如 "Downloading" 而不是 1）
        options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

    // 添加响应压缩
    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
        options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
        options.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(
            new[] { "application/json", "text/json", "application/javascript", "text/css" });
    });

    builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(options =>
    {
        options.Level = System.IO.Compression.CompressionLevel.Fastest;
    });

    builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(options =>
    {
        options.Level = System.IO.Compression.CompressionLevel.Fastest;
    });

    // 添加响应缓存
    builder.Services.AddResponseCaching();

    // 添加输出缓存（用于端点级别缓存）
    builder.Services.AddOutputCache();

    // 添加 CORS 支持
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins("http://localhost:3000") // Next.js 开发服务器
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
    });

    // ========================================
    // 国际化本地化配置
    // ========================================
    // ResourcesPath 设为空字符串，因为 ErrorMessages 标记类位于 Nexus.Shared.Resources 命名空间，
    // 嵌入资源的完整名称为 "Nexus.Shared.Resources.ErrorMessages"，
    // 与标记类的完整类型名完全一致。
    // 如果设置 ResourcesPath = "Resources"，ResourceManagerStringLocalizerFactory 会在类型名中
    // 额外插入 "Resources" 前缀，导致查找 "Nexus.Shared.Resources.Resources.ErrorMessages"，
    // 从而找不到资源文件，回退到异常的原始消息（始终为中文）。
    builder.Services.AddLocalization(options => options.ResourcesPath = string.Empty);
    builder.Services.Configure<RequestLocalizationOptions>(options =>
    {
        var supportedCultures = new[] { "zh-CN", "en" };
        options.SetDefaultCulture("zh-CN");
        options.AddSupportedCultures(supportedCultures);
        options.AddSupportedUICultures(supportedCultures);
    });

    // ========================================
    // 健康检查配置
    // ========================================
    builder.Services.Configure<HealthCheckOptions>(
        builder.Configuration.GetSection(HealthCheckOptions.SectionName));

    // 注册磁盘空间信息提供者（Singleton，无状态）
    builder.Services.AddSingleton<IDiskSpaceInfoProvider, DriveInfoDiskSpaceProvider>();

    // 注册健康检查服务
    // 从配置中读取全局超时时间
    var healthCheckConfig = builder.Configuration
        .GetSection(HealthCheckOptions.SectionName)
        .Get<HealthCheckOptions>() ?? new HealthCheckOptions();
    var globalTimeout = TimeSpan.FromSeconds(healthCheckConfig.DefaultTimeoutSeconds);

    builder.Services.AddHealthChecks()
        // SQLite 数据库：tags = ["ready", "startup"]
        .AddCheck<SqliteHealthCheck>(
            "sqlite",
            tags: ["ready", "startup"],
            timeout: globalTimeout)
        // Hangfire 后台任务：tags = ["ready"]
        .AddCheck<HangfireHealthCheck>(
            "hangfire",
            tags: ["ready"],
            timeout: globalTimeout)
        // SignalR 实时通信：tags = []（仅在 /health 聚合中）
        .AddCheck<SignalRHealthCheck>(
            "signalr",
            tags: [],
            timeout: globalTimeout)
        // 磁盘空间：tags = ["ready"]
        .AddCheck<DiskSpaceHealthCheck>(
            "disk-space",
            tags: ["ready"],
            timeout: globalTimeout)
        // AI 模型：tags = ["startup"]
        .AddCheck<AiModelHealthCheck>(
            "ai-model",
            tags: ["startup"],
            timeout: globalTimeout)
        // 存活检查：tags = ["live"]（使用内置的简单检查）
        .AddCheck("liveness", () =>
            Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy("进程存活"),
            tags: ["live"]);

    // 注册 SignalRHealthCheck 所需的 Hub 类型列表
    builder.Services.AddSingleton<IEnumerable<Type>>(new Type[]
    {
        typeof(AIProcessingHub),
        typeof(BackupHub),
        typeof(ComposeHub),
        typeof(NotificationHub),
        typeof(TerminalHub)
    });

    // ========================================
    // OpenTelemetry 可观测性配置
    // ========================================
    builder.Services.AddNexusOpenTelemetry(builder.Configuration);

    // ========================================
    // SQLite + EF Core 10 配置
    // ========================================
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
        ?? "Data Source=nexus.db";
    
    builder.Services.AddDbContext<AppDbContext>(options =>
    {
        options.UseSqlite(connectionString, sqliteOptions =>
        {
            // SQLite 性能优化：降低命令超时，快速失败
            sqliteOptions.CommandTimeout(10);
        });
        
        // 开发环境启用敏感数据日志
        if (builder.Environment.IsDevelopment())
        {
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        }
        
        // 性能优化：禁用跟踪（只读查询更快）
        options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
    });
    
    // 注册 DbContext 基类，供 DownloadService 等服务使用
    builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<AppDbContext>());

    // ========================================
    // JWT 认证配置
    // ========================================
    var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()!;
    builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
    builder.Services.Configure<AuthSettings>(builder.Configuration.GetSection(AuthSettings.SectionName));

    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero // 不允许时钟偏移
        };

        // SignalR JWT 支持（从查询字符串获取 Token）
        // 同时支持文件预览、缩略图和下载端点
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var token = context.Request.Query["token"];
                var path = context.HttpContext.Request.Path;
                
                // SignalR 使用 access_token 参数
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                // 文件预览、缩略图和下载使用 token 参数
                else if (!string.IsNullOrEmpty(token) && 
                    (path.Value?.Contains("/preview") == true || 
                     path.Value?.Contains("/thumbnail") == true ||
                     path.Value?.Contains("/download") == true))
                {
                    context.Token = token;
                }
                
                return Task.CompletedTask;
            }
        };
    });

    builder.Services.AddAuthorization(options =>
    {
        // 管理员专用策略
        // 使用完整的 claim 类型 URI，因为 JWT 中使用的是标准 claim 类型
        options.AddPolicy("AdminOnly", policy =>
            policy.RequireClaim(System.Security.Claims.ClaimTypes.Role, "Admin"));
    });

    // ========================================
    // HTTP 上下文访问器
    // ========================================
    builder.Services.AddHttpContextAccessor();

    // ========================================
    // 业务服务注册
    // ========================================
    builder.Services.AddScoped<IUserRepository, UserRepository>();
    builder.Services.AddScoped<IFileRepository, FileRepository>();
    builder.Services.AddScoped<IShareRepository, ShareRepository>();
    builder.Services.AddScoped<IMediaRepository, MediaRepository>();
    builder.Services.AddScoped<ISearchRepository, SearchRepository>();
    builder.Services.AddScoped<ISettingsRepository, SettingsRepository>();
    builder.Services.AddScoped<IStorageProvider, LocalStorageProvider>();

    // 回收站服务（根据操作系统自动选择实现）
    builder.Services.AddRecycleBin();
    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IFileService, FileService>();
    builder.Services.AddScoped<IShareService, ShareService>();
    
    // 媒体元数据提取器
    builder.Services.AddScoped<MediaMetadataExtractor>();
    builder.Services.AddScoped<IMediaService, MediaService>();
    builder.Services.AddScoped<ISystemService>(sp =>
    {
        var fileRepository = sp.GetRequiredService<IFileRepository>();
        var userRepository = sp.GetRequiredService<IUserRepository>();
        var logger = sp.GetRequiredService<ILogger<SystemService>>();
        var dbContext = sp.GetRequiredService<AppDbContext>();
        var modelManager = sp.GetRequiredService<OnnxModelManager>();
        
        // 数据库连接检查函数
        Func<Task<bool>> checkDatabaseConnection = async () => await dbContext.Database.CanConnectAsync();
        
        // AI 服务状态检查函数
        Func<bool> checkAiServiceStatus = () => modelManager.IsInitialized;
        
        return new SystemService(fileRepository, userRepository, logger, checkDatabaseConnection, checkAiServiceStatus);
    });
    builder.Services.AddScoped<ISearchService, SearchService>();
    builder.Services.AddScoped<IUserService, UserService>();
    builder.Services.AddScoped<ISettingsService, SettingsService>();

    // 权限配额服务
    builder.Services.AddScoped<IRoleRepository, RoleRepository>();
    builder.Services.AddScoped<IQuotaRepository, QuotaRepository>();
    builder.Services.AddScoped<IFolderPermissionRepository, FolderPermissionRepository>();
    builder.Services.AddScoped<IRoleService, RoleService>();
    builder.Services.AddScoped<IPermissionService, PermissionService>();
    builder.Services.AddScoped<IQuotaService, QuotaService>();

    // 文件同步服务
    builder.Services.AddScoped<IFileSyncService, FileSyncService>();

    // 内存缓存（用于设置服务）
    builder.Services.AddMemoryCache();

    // 通知服务
    builder.Services.AddScoped<INotificationService, NotificationService>();

    // AI 处理通知服务
    builder.Services.AddScoped<IAIProcessingNotificationService, AIProcessingNotificationService>();

    // AI 处理通知器（桥接 Core 层接口到 SignalR）
    builder.Services.AddScoped<IAIProcessingNotifier, AIProcessingNotifier>();

    // 存储分析服务
    builder.Services.AddScoped<IStorageAnalyzerService, StorageAnalyzerService>();

    // 审计日志服务
    builder.Services.AddScoped<IAuditRepository, AuditRepository>();
    builder.Services.AddScoped<IAuditService, AuditService>();

    // Docker 管理服务
    builder.Services.AddSingleton<IDockerService, DockerService>();

    // 容器终端服务
    builder.Services.AddSingleton<ITerminalSessionManager, TerminalSessionManager>();
    builder.Services.AddSingleton<ITerminalService, TerminalService>();

    // 下载服务
    builder.Services.AddHttpClient("DownloadClient");
    builder.Services.AddSingleton<IDownloadService, DownloadService>();

    // 备份服务
    builder.Services.AddScoped<IBackupRepository, BackupRepository>();
    builder.Services.AddScoped<IBackupService, BackupService>();
    
    // 备份进度服务（单例，用于跨请求跟踪进度）
    builder.Services.AddSingleton<IBackupProgressService, BackupProgressService>();
    
    // 备份通知服务（用于 SignalR 推送）
    builder.Services.AddScoped<IBackupNotificationService, BackupNotificationService>();

    // Compose 通知服务（用于 SignalR 推送部署进度和实时日志）
    builder.Services.AddScoped<IComposeNotificationService, ComposeNotificationService>();

    // ========================================
    // Docker Compose 服务注册
    // ========================================
    // Compose 文件验证器（YAML 语法和 Docker Compose 规范验证）
    builder.Services.AddScoped<IComposeFileValidator, ComposeFileValidator>();
    // 环境变量管理器（.env 文件解析、生成和环境变量 CRUD）
    builder.Services.AddScoped<IEnvironmentManager, EnvironmentManager>();
    // Compose CLI 执行器（封装 docker compose 命令行调用）
    builder.Services.AddScoped<IComposeExecutor, ComposeExecutor>();
    // Compose 项目管理服务（项目 CRUD、部署、停止、重启、扩缩容、版本管理）
    builder.Services.AddScoped<IComposeService, ComposeService>();
    // Compose 模板服务（预置模板查询和部署）
    builder.Services.AddScoped<ITemplateService, TemplateService>();
    
    // 执行日志服务（用于记录备份/恢复操作的详细日志）
    // 需求: 4.1
    builder.Services.AddScoped<IExecutionLogService, ExecutionLogService>();
    
    // 备份健康检查服务（用于监控备份系统健康状态）
    // 需求: 7.1, 7.2, 7.3, 7.4, 7.6
    builder.Services.AddScoped<IBackupHealthService, BackupHealthService>();

    // 安全服务
    builder.Services.AddScoped<ISecurityService, SecurityService>();

    // ========================================
    // AI 服务配置
    // ========================================
    builder.Services.AddSingleton<OnnxModelManager>();
    builder.Services.AddScoped<IAIService, AIService>();
    builder.Services.AddScoped<PhotoProcessingJob>();
    builder.Services.AddScoped<AuditCleanupJob>();
    builder.Services.AddScoped<QuotaRecalculationJob>();
    builder.Services.AddScoped<QuotaWarningJob>();
    builder.Services.AddScoped<StorageUsageHistoryJob>();

    // ========================================
    // Hangfire 后台任务配置
    // ========================================
    var hangfireConnectionString = builder.Configuration["Hangfire:Storage:ConnectionString"] 
        ?? "Data Source=hangfire.db";
    
    builder.Services.AddHangfire(configuration => configuration
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSQLiteStorage(hangfireConnectionString));

    builder.Services.AddHangfireServer(options =>
    {
        options.WorkerCount = Environment.ProcessorCount;
        options.Queues = ["default", "media", "ai"];
    });

    // ========================================
    // SignalR 实时通信配置
    // ========================================
    builder.Services.AddSignalR(options =>
    {
        options.EnableDetailedErrors = builder.Environment.IsDevelopment();
        options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
        options.MaximumReceiveMessageSize = 32 * 1024; // 32KB
    });

    var app = builder.Build();

    // ========================================
    // 数据库初始化
    // ========================================
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        
        // 确保数据库已创建
        await dbContext.Database.EnsureCreatedAsync();
        
        // SQLite 性能优化 PRAGMA 设置（合并为单条命令，减少往返）
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            await connection.OpenAsync();
            
            using var pragmaCmd = connection.CreateCommand();
            pragmaCmd.CommandText = @"
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA cache_size=-8000;
                PRAGMA mmap_size=268435456;
                PRAGMA temp_store=MEMORY;
                PRAGMA busy_timeout=5000;
            ";
            await pragmaCmd.ExecuteNonQueryAsync();
            
            Log.Information("SQLite 性能优化 PRAGMA 设置完成");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "设置 SQLite PRAGMA 时出错");
        }
        
        // 手动迁移：添加 ShareLinks.IsBatch 列（如果不存在）
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('ShareLinks') WHERE name='IsBatch'";
            var result = await command.ExecuteScalarAsync();
            if (Convert.ToInt32(result) == 0)
            {
                using var alterCommand = connection.CreateCommand();
                alterCommand.CommandText = "ALTER TABLE ShareLinks ADD COLUMN IsBatch INTEGER NOT NULL DEFAULT 0";
                await alterCommand.ExecuteNonQueryAsync();
                Log.Information("数据库迁移：添加 ShareLinks.IsBatch 列");
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "检查/添加 IsBatch 列时出错（可能列已存在）");
        }
        
        // 手动迁移：创建 DownloadTasks 表（如果不存在）
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();
            
            using var checkCommand = connection.CreateCommand();
            checkCommand.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='DownloadTasks'";
            var tableExists = Convert.ToInt32(await checkCommand.ExecuteScalarAsync()) > 0;
            
            if (!tableExists)
            {
                using var createCommand = connection.CreateCommand();
                createCommand.CommandText = @"
                    CREATE TABLE DownloadTasks (
                        Id TEXT PRIMARY KEY NOT NULL,
                        Name TEXT NOT NULL,
                        Url TEXT NOT NULL,
                        Type INTEGER NOT NULL DEFAULT 0,
                        Status INTEGER NOT NULL DEFAULT 0,
                        TotalSize INTEGER NOT NULL DEFAULT 0,
                        DownloadedSize INTEGER NOT NULL DEFAULT 0,
                        SavePath TEXT NOT NULL,
                        ErrorMessage TEXT,
                        Seeds INTEGER,
                        Peers INTEGER,
                        Ratio REAL,
                        OwnerId TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL,
                        CompletedAt TEXT,
                        UpdatedAt TEXT NOT NULL,
                        FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
                    );
                    CREATE INDEX IX_DownloadTasks_OwnerId ON DownloadTasks(OwnerId);
                    CREATE INDEX IX_DownloadTasks_Status ON DownloadTasks(Status);
                    CREATE INDEX IX_DownloadTasks_CreatedAt ON DownloadTasks(CreatedAt);
                ";
                await createCommand.ExecuteNonQueryAsync();
                Log.Information("数据库迁移：创建 DownloadTasks 表");
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "检查/创建 DownloadTasks 表时出错");
        }
        
        // 手动迁移：添加 Users.PreferredLocale 列（如果不存在）
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();
            using var checkLocaleCommand = connection.CreateCommand();
            checkLocaleCommand.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Users') WHERE name='PreferredLocale'";
            var localeColumnExists = Convert.ToInt32(await checkLocaleCommand.ExecuteScalarAsync()) > 0;
            if (!localeColumnExists)
            {
                using var addLocaleCommand = connection.CreateCommand();
                addLocaleCommand.CommandText = "ALTER TABLE Users ADD COLUMN PreferredLocale TEXT NOT NULL DEFAULT 'zh-CN'";
                await addLocaleCommand.ExecuteNonQueryAsync();
                Log.Information("数据库迁移：添加 Users.PreferredLocale 列");
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "检查/添加 PreferredLocale 列时出错（可能列已存在）");
        }
        
        Log.Information("数据库初始化完成");

        // 种子数据：创建默认管理员账号
        if (!await dbContext.Users.AnyAsync())
        {
            var adminUser = new Nexus.Core.Entities.User
            {
                Id = "usr_admin_001",
                Username = "admin",
                Email = "admin@nexus.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                Role = Nexus.Core.Entities.UserRole.Admin,
                StorageQuota = 1099511627776, // 1TB
                StorageUsed = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            dbContext.Users.Add(adminUser);
            await dbContext.SaveChangesAsync();
            Log.Information("默认管理员账号已创建: admin / admin123");
        }

        // AI 模型初始化改为后台异步执行，不阻塞启动
        // 这样可以让应用快速启动，AI 功能在后台准备就绪后自动可用
        var modelManager = scope.ServiceProvider.GetRequiredService<OnnxModelManager>();
        _ = Task.Run(async () =>
        {
            try
            {
                await modelManager.InitializeAsync();
                Log.Information("AI 模型初始化完成（后台）");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "AI 模型初始化失败，AI 功能将不可用");
            }
        });
    }

    // ========================================
    // 中间件管道配置
    // ========================================

    // 全局异常处理中间件（必须放在最前面）
    app.UseErrorHandling();

    // 启用响应压缩（放在其他中间件之前）
    app.UseResponseCompression();

    // 启用响应缓存
    app.UseResponseCaching();

    // 启用输出缓存
    app.UseOutputCache();

    // Serilog 请求日志（测试环境跳过）
    if (!app.Environment.IsEnvironment("Testing"))
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} 响应 {StatusCode} 耗时 {Elapsed:0.0000}ms";
        });
    }

    // 开发环境启用 OpenAPI 和 Scalar
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        
        // Scalar API 文档
        app.MapScalarApiReference(options =>
        {
            options.Title = "Nexus NAS API";
            options.Theme = ScalarTheme.BluePlanet;
            options.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);
            options.ShowSidebar = true;
        });
    }

    // 启用 CORS
    app.UseCors();

    // 启用请求本地化（根据 Accept-Language 头部设置请求的 Culture）
    app.UseRequestLocalization();

    // 指标收集中间件（在认证之前，记录所有请求包括未认证的）
    app.UseMetricsCollection();

    // 认证和授权中间件
    app.UseAuthentication();
    app.UseAuthorization();

    // Metrics 端点 API Key 认证（在认证之后，保护 /metrics 端点）
    app.UseMetricsApiKeyAuth();

    // 审计日志中间件（在认证之后，记录已认证用户的操作）
    app.UseAuditLogging();

    // 权限验证中间件（在审计之后，检查功能权限）
    app.UsePermissionValidation();

    // Hangfire 仪表盘
    var hangfireDashboardEnabled = builder.Configuration.GetValue<bool>("Hangfire:Dashboard:Enabled");
    if (hangfireDashboardEnabled)
    {
        var hangfirePath = builder.Configuration["Hangfire:Dashboard:Path"] ?? "/hangfire";
        app.UseHangfireDashboard(hangfirePath, new DashboardOptions
        {
            DashboardTitle = "Nexus NAS 后台任务",
            // TODO: 添加认证授权
            // Authorization = new[] { new HangfireAuthorizationFilter() }
        });
    }

    // 注册定时任务
    RecurringJob.AddOrUpdate<AuditCleanupJob>(
        "audit-cleanup",
        job => job.ExecuteAsync(),
        Cron.Daily(3, 0), // 每天凌晨 3 点执行
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
    );

    // AI 照片处理任务 - 每分钟检查并处理未处理的照片
    RecurringJob.AddOrUpdate<PhotoProcessingJob>(
        "ai-photo-processing",
        job => job.ProcessPendingPhotosAsync(10),
        "*/1 * * * *", // 每分钟执行一次
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
    );

    // 配额重新计算任务 - 每小时执行一次
    RecurringJob.AddOrUpdate<QuotaRecalculationJob>(
        "quota-recalculation",
        job => job.ExecuteAsync(),
        Cron.Hourly(30), // 每小时的第 30 分钟执行
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
    );

    // 配额警告检查任务 - 每 6 小时执行一次
    RecurringJob.AddOrUpdate<QuotaWarningJob>(
        "quota-warning",
        job => job.ExecuteAsync(),
        "0 */6 * * *", // 每 6 小时执行一次
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
    );

    // 存储使用历史记录任务 - 每天凌晨 1 点执行
    RecurringJob.AddOrUpdate<StorageUsageHistoryJob>(
        "storage-usage-history",
        job => job.ExecuteAsync(),
        Cron.Daily(1, 0), // 每天凌晨 1 点执行
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
    );

    // ========================================
    // SignalR Hub 端点
    // ========================================
    app.MapHub<NotificationHub>("/hubs/notification");
    app.MapHub<BackupHub>("/hubs/backup");
    app.MapHub<AIProcessingHub>("/hubs/ai-processing");
    app.MapHub<ComposeHub>("/hubs/compose");
    app.MapHub<TerminalHub>("/hubs/terminal");

    // ========================================
    // API 端点
    // ========================================

    // 认证端点
    app.MapAuthEndpoints();

    // 文件管理端点
    app.MapFileEndpoints();

    // 分享管理端点
    app.MapShareEndpoints();

    // 媒体中心端点
    app.MapMediaEndpoints();

    // 搜索端点
    app.MapSearchEndpoints();

    // 用户管理端点
    app.MapUserEndpoints();

    // 权限管理端点
    app.MapPermissionEndpoints();

    // 配额管理端点
    app.MapQuotaEndpoints();

    // 系统状态端点
    app.MapSystemEndpoints();

    // AI 智能相册端点
    app.MapAIEndpoints();

    // 存储分析端点
    app.MapStorageEndpoints();

    // 系统设置端点
    app.MapSettingsEndpoints();

    // 审计日志端点
    app.MapAuditEndpoints();

    // Docker 管理端点
    app.MapDockerEndpoints();

    // Docker Compose 管理端点
    app.MapComposeEndpoints();

    // 下载中心端点
    app.MapDownloadEndpoints();

    // 备份恢复端点
    app.MapBackupEndpoints();

    // 安全中心端点
    app.MapSecurityEndpoints();

    // 健康检查端点（基于 ASP.NET Core 健康检查框架）
    app.MapHealthCheckEndpoints();

    // OpenTelemetry Prometheus 端点（/metrics）
    app.MapNexusOpenTelemetryEndpoints();

    // API 版本信息（带缓存）
    app.MapGet("/api/v1", () => ApiResponse<object>.Ok(new
    {
        Name = "Nexus NAS API",
        Version = "1.0.0",
        Description = "现代化个人云存储系统 API"
    }))
    .WithName("ApiInfo")
    .WithTags("System")
    .WithDescription("API 版本信息")
    .CacheOutput(policy => policy.Expire(TimeSpan.FromMinutes(5)));

    // TODO: 后续任务将添加以下端点组
    // - /api/v1/media - 媒体中心端点
    // - /api/v1/users - 用户管理端点
    // - /api/v1/system - 系统管理端点

    // ========================================
    // 异常处理测试端点（仅开发环境）
    // ========================================
    if (app.Environment.IsDevelopment())
    {
        var testGroup = app.MapGroup("/api/test/errors")
            .WithTags("Test")
            .WithDescription("异常处理测试端点（仅开发环境）");

        // 测试自定义异常
        testGroup.MapGet("/unauthorized", () =>
        {
            throw new UnauthorizedException("测试未授权异常");
        }).WithName("TestUnauthorized").WithDescription("测试未授权异常");

        testGroup.MapGet("/file-not-found", () =>
        {
            throw new FileItemNotFoundException("test-file-id");
        }).WithName("TestFileNotFound").WithDescription("测试文件未找到异常");

        testGroup.MapGet("/quota-exceeded", () =>
        {
            throw new QuotaExceededException(10737418240, 10737418240); // 10GB
        }).WithName("TestQuotaExceeded").WithDescription("测试配额超限异常");

        testGroup.MapGet("/path-traversal", () =>
        {
            throw new PathTraversalException("../../../etc/passwd");
        }).WithName("TestPathTraversal").WithDescription("测试路径遍历攻击异常");

        testGroup.MapGet("/internal-error", () =>
        {
            throw new InvalidOperationException("测试内部错误");
        }).WithName("TestInternalError").WithDescription("测试内部错误");
    }

    Log.Information("Nexus NAS API 启动成功");
    
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "应用程序启动失败");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
