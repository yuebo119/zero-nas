using System.Text;
using System.Threading;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.Storage.SQLite;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;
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
// 测试环境通过 WebApplicationFactory 设置静默 Logger，此处跳过
// ========================================
if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") != "Testing")
{
    Log.Logger = new LoggerConfiguration()
        .WriteTo.Console()
        .CreateBootstrapLogger();
}

try
{
    Log.Information("正在启动 Nexus NAS API...");

    var builder = WebApplication.CreateBuilder(args);

    // ========================================
    // 单文件 exe：以程序集内嵌的 appsettings.json 作为默认配置兜底
    // 插在配置源首位（最低优先级）：外部 appsettings.json、环境变量（JWT__SECRET 等）与命令行仍可覆盖。
    // ========================================
    using (var embeddedDefaults = typeof(Nexus.API.Frontend.FrontendAssets).Assembly
        .GetManifestResourceStream("Nexus.API.Embedded.appsettings.json"))
    {
        if (embeddedDefaults is not null)
        {
            // 配置源在 Build 时读取流，复制到内存后即可安全释放文件资源引用
            var memory = new MemoryStream();
            embeddedDefaults.CopyTo(memory);
            memory.Position = 0;
            builder.Configuration.Sources.Insert(0, new Microsoft.Extensions.Configuration.Json.JsonStreamConfigurationSource
            {
                Stream = memory
            });
        }
    }

    // ========================================
    // 请求并发闸门（数据库并发约束）
    // SQLite 在 Windows 高连接数下存在并发天花板（实测 32 连接时吞吐从约
    // 12.5k 跌到约 4k ops/s，每请求耗时 0.08ms 劣化到约 8ms；原生
    // Microsoft.Data.Sqlite 同样复现，非 ORM 层问题）。用中间件信号量把
    // 过载行为从「延迟劣化/连接重置」变为「有界排队」：请求等待闸门而非
    // 被拒绝。默认 16，可经 Concurrency:MaxConcurrentRequests 调整，
    // 0 或不设则不限。
    // ========================================
    var maxConcurrentRequests = builder.Configuration.GetValue<int?>("Concurrency:MaxConcurrentRequests") ?? 16;
    if (maxConcurrentRequests > 0)
    {
        builder.Services.AddSingleton(new SemaphoreSlim(maxConcurrentRequests, maxConcurrentRequests));
    }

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
        // 数据库读出的 DateTime 无 Kind：统一按 UTC 输出带 Z 的 ISO-8601，
        // 避免前端把 UTC 当本地时间解析（上传后显示 8 小时前）。
        options.SerializerOptions.Converters.Add(new Nexus.API.Json.UtcDateTimeJsonConverter());
        options.SerializerOptions.Converters.Add(new Nexus.API.Json.NullableUtcDateTimeJsonConverter());
    });

    // 添加响应压缩
    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
        options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
        options.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(
            ["application/json", "text/json", "application/javascript", "text/css"]);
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
            //
            // 未配置时保持默认的"仅信任回环"，绝不清空信任列表：
            // 清空 KnownProxies + KnownIPNetworks 等于信任任意来源的 X-Forwarded-*，
            // 任何人都能伪造客户端 IP 绕过 IP 防火墙/限流分区/审计来源。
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
                Console.WriteLine(
                    "[警告] 未配置 ForwardedHeaders:KnownProxies，X-Forwarded-* 仅接受回环来源；"
                    + "若部署在反向代理之后，请配置受信代理 IP，否则客户端 IP 相关功能（IP 防火墙、限流分区）将不生效。");
            }
        }
    });

    // 添加请求频率限制
    var isTesting = builder.Environment.EnvironmentName == "Testing";
    // 开发环境放宽：dotnet watch 热重载与前端 HMR 会制造瞬时突发，生产档
    // 50 次/秒会把本地开发请求打崩（曾出现一分钟一万多次 429 的风暴）。
    // Testing 默认关闭限流（集成测试会高频打端点），但允许用
    // RateLimiting:Enabled=true 显式打开，用于验证限流策略本身真的会拒绝。
    var isDevelopment = builder.Environment.EnvironmentName == "Development";
    var rateLimitEnabled = !isTesting || builder.Configuration.GetValue<bool>("RateLimiting:Enabled");
    var globalPermitLimit = isDevelopment ? 1000 : 50;
    var authPermitLimit = isDevelopment ? 100 : 10;
    var anonymousPermitLimit = isDevelopment ? 300 : 30;
    var globalQueueLimit = 10;
    builder.Services.AddRateLimiter(options =>
    {
        // 命名策略必须按调用者分区：AddFixedWindowLimiter 注册的是单个全局窗口，
        // 所有客户端共享同一配额——攻击者每分钟 10 次请求即可让全站登录/注册/刷新 429。
        options.AddPolicy("auth", context => rateLimitEnabled
            ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                ClientIpKey(context),
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                })
            : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("disabled"));
        // 匿名端点限流：每 IP 每分钟最多 30 次（关闭时不受限）
        options.AddPolicy("anonymous", context => rateLimitEnabled
            ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                ClientIpKey(context),
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                {
                    PermitLimit = anonymousPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                })
            : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("disabled"));
        // 分享密码校验/下载：按 IP 限流，防止对已知 token 高速穷举弱口令
        // （此前只有全局 50 次/秒/IP，BCrypt 校验本身是 CPU 消耗点）
        options.AddPolicy("share", context => rateLimitEnabled
            ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                ClientIpKey(context),
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                })
            : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("disabled"));
        // 全局默认限流：每 IP 每秒 50 次（关闭时不受限）
        options.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(
            context => rateLimitEnabled
                ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                    {
                        PermitLimit = globalPermitLimit,
                        Window = TimeSpan.FromSeconds(1),
                        // 小队列吸收突发：超限请求排队等下一个窗口而非直接拒绝
                        QueueLimit = globalQueueLimit
                    })
                : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("disabled"));
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // 拒绝时补 Retry-After 头：FixedWindowRateLimiter 的 RetryAfter 元数据
        // 指向下一个窗口边界（.NET 11 起为准确值），让客户端按服务端指定的
        // 间隔退避，而不是靠固定延迟盲猜。RejectionStatusCode 已在本回调
        // 之前设置为 429，此处再设一次作为兜底。
        options.OnRejected = (context, cancellationToken) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                // 向上取整为整秒，避免把客户端导向比窗口边界更早的重试
                var retryAfterSeconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
                if (retryAfterSeconds > 0)
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        retryAfterSeconds.ToString(System.Globalization.NumberFormatInfo.InvariantInfo);
                }
            }

            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

            return new ValueTask();
        };
    });

    // 添加 CORS 支持（从配置读取允许的域名）
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                         ?? ["http://localhost:3000", "http://localhost:3200", "http://127.0.0.1:3000", "http://127.0.0.1:3200"];
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  // X-Requested-With / X-SignalR-User-Agent：SignalR JS 客户端在 negotiate
                  // 预检里会带这两个自定义头。不在允许列表时浏览器直接拒绝协商
                  // （跨源部署下实时功能全挂）。
                  .WithHeaders("Content-Type", "Accept", "Accept-Language", "Authorization",
                      "X-CSRF-Token", "X-Requested-With", "X-SignalR-User-Agent")
                  // 前端下载要读响应头里的原文件名（RFC 5987 编码），
                  // 跨域下不显式暴露该头，JS 侧只能拿到 null。
                  .WithExposedHeaders("Content-Disposition")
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
    builder.Services.AddSingleton<IEnumerable<Type>>(
    [
        typeof(AIProcessingHub),
        typeof(BackupHub),
        typeof(ComposeHub),
        typeof(NotificationHub),
        typeof(TerminalHub)
    ]);

    // ========================================
    // OpenTelemetry 可观测性配置
    // ========================================
    builder.Services.AddNexusOpenTelemetry(builder.Configuration);

    // ========================================
    // SQLite + PalORM 配置（schema 与数据访问均走 PalORM）
    // ========================================
    // 数据库统一配置：数据目录 database.json（系统设置可改）。
    // 生效值写回 IConfiguration，后续 PalORM 注册、Hangfire、备份、健康检查无感读取。
    var dataDirectory = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData");

    // 生产/单机零配置启动：未显式设置 Jwt:Secret 时在数据目录生成并持久化随机签名密钥。
    // 所有非 Testing 环境生效；显式配置（外部 appsettings / 环境变量 JWT__SECRET）始终优先。
    if (!builder.Environment.IsEnvironment("Testing")
        && Nexus.API.Security.JwtSecretBootstrapper.Ensure(
            builder.Configuration, dataDirectory, out var jwtSecretPath, out var jwtSecretPersisted))
    {
        if (jwtSecretPersisted)
        {
            Log.Information(
                "未配置 Jwt:Secret，已自动生成随机签名密钥并持久化到数据目录: {SecretPath}（多实例部署请统一设置环境变量 JWT__SECRET 或共享该文件）",
                jwtSecretPath);
        }
        else
        {
            Log.Warning(
                "未配置 Jwt:Secret 且数据目录不可写，本次启动使用临时随机签名密钥（重启后登录会话将失效；请显式设置 Jwt__Secret）");
        }
    }

    var databaseOptionsStore = new Nexus.Infrastructure.Configuration.DatabaseOptionsStore(
        builder.Configuration, dataDirectory);
    databaseOptionsStore.ApplyToConfiguration(builder.Configuration);
    builder.Services.AddSingleton(databaseOptionsStore);

    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=nexus_dev.db";

    // 连接级 PRAGMA 必须每会话执行：SessionSetupSql 让池里每个物理连接首次激活时
    // 都应用 database.json 的设置，而不是只有启动时那一个会话生效。
    var sessionPragmas = Nexus.Core.Data.SqlitePragmaInitializer
        .BuildSessionSetupSql(databaseOptionsStore.GetEffectivePragmas());

    builder.Services.AddSingleton(PalSessionPool.Create(
        new DbOptions
        {
            ConnectionString = connectionString,
            SessionSetupSql = sessionPragmas
        }, maxIdleSize: 64));

    // ========================================
    // JWT 认证配置
    // ========================================
    var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
        ?? throw new InvalidOperationException("缺少 Jwt 配置节，无法启动");

    // 测试环境用进程内随机密钥兜底（不落盘，避免测试互相影响）。
    // 非 Testing 环境缺失密钥已在上方由 JwtSecretBootstrapper 自动生成并持久化到数据目录；
    // 仅当显式配置了仓库内置/示例占位密钥时在下方拒绝启动。
    if (builder.Environment.IsEnvironment("Testing") && string.IsNullOrWhiteSpace(jwtSettings.Secret))
    {
        jwtSettings.Secret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        builder.Configuration[$"{JwtSettings.SectionName}:Secret"] = jwtSettings.Secret;
    }

    // 随仓库分发的示例密钥必须被覆盖：所有沿用默认值的部署会共享同一签名密钥，
    // 任何拿到源码的人都能伪造任意用户的令牌。开发与测试环境放行以便本地启动。
    var isNonDevEnvironment = !builder.Environment.IsDevelopment()
        && !builder.Environment.IsEnvironment("Testing");
    if (isNonDevEnvironment
        && (jwtSettings.Secret == JwtSettings.InsecureDefaultSecret
            || jwtSettings.Secret.Contains("CHANGE-ME", StringComparison.OrdinalIgnoreCase)))
    {
        // 仓库内置示例密钥与 .env.example 的占位值都属公开已知值：
        // 沿用它们等于所有部署共享同一签名密钥，任何拿到源码的人都能伪造 Admin 令牌。
        throw new InvalidOperationException(
            "检测到使用仓库内置/示例占位的 Jwt:Secret，拒绝启动。请通过环境变量 JWT__SECRET "
            + "或配置文件覆盖为随机生成的 32 字节以上密钥（openssl rand -base64 48）。");
    }

    builder.Services.AddOptions<JwtSettings>()
        .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    // 登录保护策略（失败锁定次数/锁定时长）已迁至系统设置（数据库）单一事实源，
    // 由安全中心「登录保护」面板配置，不再读 appsettings 的 Auth 节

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
                // 文件预览、缩略图和下载使用 token 参数。
                // 只认明确的路由形状，不能用子串匹配（"含 /download" 会连带放行
                // /api/v1/downloads 等无关端点，把查询令牌的可用面扩大到任意路径）。
                else if (!string.IsNullOrEmpty(token) && IsTokenQueryAllowedPath(path.Value))
                {
                    context.Token = token;
                }
                // 从 httpOnly Cookie 读取 Access Token（仅当既无 Authorization 头、也无查询令牌时）。
                // 顺序很重要：Authorization 是显式凭据，必须优先于浏览器自动携带的 Cookie，
                // 否则同一 HttpClient/浏览器同时持有两者时会以 Cookie 用户身份执行。
                else if (string.IsNullOrEmpty(context.Token)
                    && !context.Request.Headers.ContainsKey("Authorization"))
                {
                    var cookieToken = context.Request.Cookies["nexus_access_token"];
                    if (!string.IsNullOrEmpty(cookieToken))
                    {
                        context.Token = cookieToken;
                    }
                }
                
                return Task.CompletedTask;
            },
            // 会话撤销：登出/踢下线/禁用/改角色会删除 ActiveSessions，
            // 这里逐请求校验 sid，避免 access token 在有效期内继续可用。
            // 无 sid 的旧令牌（升级前签发）跳过校验，最长在过期后自然失效。
            OnTokenValidated = async context =>
            {
                var sid = context.Principal?.FindFirst("sid")?.Value;
                if (string.IsNullOrEmpty(sid))
                {
                    return;
                }

                var userId = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    context.Fail("令牌缺少用户标识");
                    return;
                }

                var securityService = context.HttpContext.RequestServices
                    .GetRequiredService<Nexus.Core.Interfaces.ISecurityService>();

                if (!await securityService.IsSessionValidAsync(sid, userId, context.HttpContext.RequestAborted))
                {
                    context.Fail("会话已失效，请重新登录");
                }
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
    // 升级检测配置（GitHub Releases）
    // ========================================
    builder.Services.Configure<UpdateCheckOptions>(
        builder.Configuration.GetSection(UpdateCheckOptions.SectionName));
    // 后台自动检查更新：测试环境不注册，避免自动访问外部网络
    if (!builder.Environment.IsEnvironment("Testing"))
    {
        builder.Services.AddHostedService<Nexus.Infrastructure.Updates.UpdateCheckBackgroundService>();
    }

    // ========================================
    // 前端静态资源：单文件 exe 读取内嵌产物，或由 Frontend:StaticPath 指定物理目录
    // ========================================
    builder.Services.AddSingleton<Nexus.API.Frontend.FrontendAssets>(sp =>
        Nexus.API.Frontend.FrontendAssets.Create(
            builder.Configuration,
            sp.GetRequiredService<IWebHostEnvironment>()));

    // ========================================
    // 业务服务注册（详见 Extensions/ 目录）
    // ========================================
    builder.Services.AddNexusRepositories();
    builder.Services.AddNexusCoreServices();
    builder.Services.AddNexusInfraServices();

    // ========================================
    // Hangfire 后台任务配置
    // hangfire.db 为独立文件（不与 nexus.db 合并），连接经统一 PRAGMA 入口初始化
    // ========================================
    var hangfireConnectionString = builder.Configuration["Hangfire:Storage:ConnectionString"] 
        ?? "Data Source=hangfire.db";
    
    builder.Services.AddHangfire(configuration => configuration
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSQLiteStorage(HangfireStorageFactory.CreateConnectionFactory(
            hangfireConnectionString,
            databaseOptionsStore.GetEffectivePragmas())));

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
        options.MaximumReceiveMessageSize = 64 * 1024; // 64KB（终端 Base64 数据膨胀 33%）
    })
    // SignalR 使用独立的 JSON 协议配置，时间字段同样按 UTC/Z 输出
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(new Nexus.API.Json.UtcDateTimeJsonConverter());
        options.PayloadSerializerOptions.Converters.Add(new Nexus.API.Json.NullableUtcDateTimeJsonConverter());
    });

    var app = builder.Build();

    // 打印生效的存储/数据路径：容器部署时这两个目录必须落在挂载卷上，
    // 否则文件写进容器可写层，重建即丢（曾因配置键名写错而静默发生）。
    var effectiveStorageRoot = Nexus.Core.Helpers.PathHelper.StorageRoot;
    var effectiveDataRoot = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData");
    Log.Information("存储根目录: {StorageRoot}", effectiveStorageRoot);
    Log.Information("数据目录: {DataRoot}", effectiveDataRoot);

    // 历史配置键告警：这两个键曾被写进 Dockerfile/compose 但无人读取，
    // 保留它们会让运维误以为路径已经配置好。
    foreach (var legacyKey in new[] { "Storage:BasePath", "Storage:RootPath" })
    {
        if (!string.IsNullOrWhiteSpace(builder.Configuration[legacyKey]))
        {
            Log.Warning(
                "配置键 {LegacyKey} 没有任何代码读取，已忽略。请改用环境变量 NEXUS_STORAGE_PATH（用户文件根）或 NEXUS_DATA_PATH（媒体/快照/模型根）。",
                legacyKey);
        }
    }

    // 系统指标采样器预热：CPU 与网络速率依赖两次采样差值，
    // 不预热则重启后的头 5 秒首页 CPU 显示 0%（每请求实时采样的旧实现不会这样）。
    if (app.Services.GetService<Nexus.Core.Services.ISystemMetricsSampler>()
        is Nexus.Core.Services.SystemMetricsSampler sampler)
    {
        sampler.Warmup();
    }

    // ========================================
    // 数据库初始化（详见 DatabaseMigrationExtensions）
    // ========================================
    await app.InitializeDatabaseAsync(builder);

    // ========================================
    // 中间件管道配置（详见 MiddlewarePipelineExtensions）
    // ========================================
    app.UseNexusMiddlewarePipeline(builder);

    // ========================================
    // 端点映射（详见 EndpointMappingExtensions）
    // ========================================
    await app.MapNexusEndpoints();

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

// 限流分区键：按客户端 IP 分区（ForwardedHeaders 可信时已改写为真实来源 IP）
static string ClientIpKey(HttpContext context) =>
    context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

// 允许从查询串取令牌的路径：仅文件流式端点（preview/thumbnail/download）与分享下载。
// 其余端点必须用 Authorization 头或 Cookie，避免令牌被塞进任意 URL。
static bool IsTokenQueryAllowedPath(string? path)
{
    if (string.IsNullOrEmpty(path))
    {
        return false;
    }

    var fileStream = path.StartsWith("/api/v1/files/", StringComparison.OrdinalIgnoreCase)
        && (path.EndsWith("/preview", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/thumbnail", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/download", StringComparison.OrdinalIgnoreCase));

    // /api/v1/share/{token}/download[/{fileName}]
    var shareDownload = path.StartsWith("/api/v1/share/", StringComparison.OrdinalIgnoreCase)
        && path.Contains("/download", StringComparison.OrdinalIgnoreCase);

    return fileStream || shareDownload;
}

// 供 WebApplicationFactory<Program> 集成测试使用
public partial class Program { }
