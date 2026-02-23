using System.Text;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.Storage.SQLite;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Nexus.API.Endpoints;
using Nexus.API.Hubs;
using Nexus.API.Middleware;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Health;
using Nexus.API.Extensions;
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

    // 配置反向代理头解析（将 X-Forwarded-For 安全解析到 RemoteIpAddress）
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        if (builder.Environment.IsDevelopment())
        {
            // 开发环境允许任意代理
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        }
        else
        {
            // 生产环境：从配置读取受信任的代理 IP（如 Nginx/Caddy 的内网 IP）
            // 配置示例: "ForwardedHeaders:KnownProxies": ["172.17.0.1", "10.0.0.1"]
            var knownProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>();
            if (knownProxies is { Length: > 0 })
            {
                options.KnownProxies.Clear();
                foreach (var proxy in knownProxies)
                {
                    if (System.Net.IPAddress.TryParse(proxy, out var ip))
                    {
                        options.KnownProxies.Add(ip);
                    }
                }
            }
            else
            {
                // 未配置时回退到 Docker 默认网络
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            }
        }
    });

    // 添加请求频率限制
    builder.Services.AddRateLimiter(options =>
    {
        // 认证端点限流：每 IP 每分钟最多 10 次
        options.AddFixedWindowLimiter("auth", limiterOptions =>
        {
            limiterOptions.PermitLimit = 10;
            limiterOptions.Window = TimeSpan.FromMinutes(1);
            limiterOptions.QueueLimit = 0;
        });
        // 匿名端点限流：每 IP 每分钟最多 30 次（用于 client-errors 等无认证端点）
        options.AddFixedWindowLimiter("anonymous", limiterOptions =>
        {
            limiterOptions.PermitLimit = 30;
            limiterOptions.Window = TimeSpan.FromMinutes(1);
            limiterOptions.QueueLimit = 0;
        });
        // 全局默认限流：每 IP 每秒 50 次
        options.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(
            context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                {
                    PermitLimit = 50,
                    Window = TimeSpan.FromSeconds(1),
                    QueueLimit = 0
                }));
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    });

    // 添加 CORS 支持（从配置读取允许的域名）
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                         ?? ["http://localhost:3000"];
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .WithHeaders("Content-Type", "Accept", "Accept-Language", "Authorization", "X-CSRF-Token")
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
        
        // 注意：不再全局禁用跟踪，改为在各 Repository 只读查询中显式 .AsNoTracking()
        // 全局 NoTracking 会导致写操作（Add/Update/Remove）需要手动 Attach，容易出错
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
            ClockSkew = TimeSpan.FromSeconds(30) // 容忍 30 秒时钟偏差（分布式部署安全裕量）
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
                // 从 httpOnly Cookie 读取 Access Token（当 Authorization header 缺失时）
                else if (string.IsNullOrEmpty(context.Token))
                {
                    var cookieToken = context.Request.Cookies["nexus_access_token"];
                    if (!string.IsNullOrEmpty(cookieToken))
                    {
                        context.Token = cookieToken;
                    }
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
    // 业务服务注册（详见 Extensions/ 目录）
    // ========================================
    builder.Services.AddNexusRepositories();
    builder.Services.AddNexusCoreServices();
    builder.Services.AddNexusInfraServices();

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
        // SQLite 单写入者模型，过多 worker 会频繁 SQLITE_BUSY
        options.WorkerCount = Math.Min(Environment.ProcessorCount, 2);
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
    // 数据库初始化（详见 DatabaseMigrationExtensions）
    // ========================================
    await app.InitializeDatabaseAsync(builder);

    // ========================================
    // 中间件管道配置
    // ========================================

    // 反向代理头解析（必须最先，将 X-Forwarded-For 安全解析到 RemoteIpAddress）
    app.UseForwardedHeaders();

    // 全局异常处理中间件（必须放在最前面）
    app.UseErrorHandling();

    // 安全响应头（CSP / X-Frame-Options / X-Content-Type-Options 等）
    app.UseSecurityHeaders();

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

    // 启用请求频率限制
    app.UseRateLimiter();

    // 启用 CORS
    app.UseCors();

    // 启用请求本地化（根据 Accept-Language 头部设置请求的 Culture）
    app.UseRequestLocalization();

    // 指标收集中间件（在认证之前，记录所有请求包括未认证的）
    app.UseMetricsCollection();

    // 认证和授权中间件
    app.UseAuthentication();
    app.UseAuthorization();

    // UserId 日志富化（认证之后，将 UserId 推入 Serilog LogContext）
    app.UseUserIdEnricher();

    // CSRF Double Submit Cookie 验证（认证之后）
    app.UseCsrfProtection();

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
            Authorization = new[] { new Nexus.API.Filters.HangfireAuthorizationFilter() }
        });
    }

    // 注册定时任务（详见 HangfireJobExtensions）
    app.RegisterHangfireJobs();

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
