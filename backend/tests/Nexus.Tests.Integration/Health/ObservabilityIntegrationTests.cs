using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Nexus.Core.Configuration;
using Nexus.Core.Interfaces;
using Nexus.Tests.Integration.Fixtures;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.InMemory;

namespace Nexus.Tests.Integration.Health;

/// <summary>
/// 可观测性集成测试
/// 测试 Prometheus 指标端点、OpenTelemetry 追踪 Span 创建、Serilog TraceId 关联
/// 以及端点认证授权的完整流程
///
/// Validates: Requirements 1.1, 2.1, 3.1, 3.3, 6.1, 6.2, 6.3
/// </summary>
public class ObservabilityIntegrationTests : IntegrationTestBase
{
    public ObservabilityIntegrationTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 辅助方法

    /// <summary>
    /// 使用种子管理员账号登录并返回 JWT Token
    /// </summary>
    private async Task<string> LoginAsAdminAsync()
    {
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });

        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK,
            "管理员登录应成功（种子数据：admin / admin123）");

        var result = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Data.Should().NotBeNull();
        result.Data!.Tokens.AccessToken.Should().NotBeNullOrEmpty();

        return result.Data.Tokens.AccessToken;
    }

    #endregion

    #region 1. Metrics 端点 Prometheus 格式验证

    /// <summary>
    /// /metrics 端点未认证应返回 401
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_Unauthenticated_ShouldReturn401()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/metrics");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "/metrics 端点需要管理员认证或 API Key，未认证应返回 401");
    }

    /// <summary>
    /// /metrics 端点使用管理员 JWT 认证后应返回 200 和 Prometheus 格式数据
    /// Validates: Requirements 2.1, 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_AuthenticatedAdmin_ShouldReturnPrometheusFormat()
    {
        // Arrange
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/metrics");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK,
                "/metrics 管理员认证后应返回 200");

            // Prometheus 格式的 Content-Type 应为 text/plain 或 application/openmetrics-text
            var contentType = response.Content.Headers.ContentType?.MediaType;
            contentType.Should().BeOneOf(
                "text/plain",
                "application/openmetrics-text",
                "/metrics 端点应返回 Prometheus 文本格式");

            var content = await response.Content.ReadAsStringAsync();
            content.Should().NotBeNullOrEmpty("Prometheus 指标输出不应为空");

            // Prometheus 格式特征：包含 # HELP 或 # TYPE 注释行
            // OpenTelemetry Prometheus exporter 会输出标准的 Prometheus 文本格式
            var hasMetricsFormat = content.Contains("# HELP") || content.Contains("# TYPE")
                || content.Contains("# EOF");
            hasMetricsFormat.Should().BeTrue(
                "Prometheus 输出应包含 # HELP、# TYPE 或 # EOF 标记");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// /metrics 端点应包含自定义业务指标名称
    /// 验证 MetricsService 注册的自定义 Meter 指标能通过 Prometheus 端点导出
    /// 注意：使用独立工厂避免与其他测试的 OpenTelemetry 状态干扰
    /// Validates: Requirements 2.1, 2.2
    /// </summary>
    [Fact]
    public async Task Metrics_ShouldContainCustomMetricNames()
    {
        // Arrange — 创建独立的工厂实例
        using var isolatedFactory = Factory.WithWebHostBuilder(_ => { });
        using var client = isolatedFactory.CreateClient();

        // 管理员登录
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var token = result!.Data!.Tokens.AccessToken;
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // 发送几个请求以触发 MetricsMiddleware 记录指标
        await client.GetAsync("/api/v1");
        await client.GetAsync("/health/live");

        // Act
        var response = await client.GetAsync("/metrics");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();

        // 验证自定义指标名称存在于 Prometheus 输出中
        // MetricsService 中定义的指标使用 nexus_ 前缀
        content.Should().Contain("nexus_http_request",
            "Prometheus 输出应包含 HTTP 请求相关的自定义指标");
    }

    /// <summary>
    /// /metrics 端点应包含 ASP.NET Core 运行时指标
    /// OpenTelemetry Runtime Instrumentation 自动提供的 .NET 运行时指标
    /// Validates: Requirements 2.3
    /// </summary>
    [Fact]
    public async Task Metrics_ShouldContainRuntimeMetrics()
    {
        // Arrange — 创建独立的工厂实例
        using var isolatedFactory = Factory.WithWebHostBuilder(_ => { });
        using var client = isolatedFactory.CreateClient();

        // 管理员登录
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var token = result!.Data!.Tokens.AccessToken;
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await client.GetAsync("/metrics");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();

        // OpenTelemetry Runtime Instrumentation 提供的指标
        var hasRuntimeMetrics =
            content.Contains("process_") ||
            content.Contains("dotnet_") ||
            content.Contains("http_server_") ||
            content.Contains("kestrel_");

        hasRuntimeMetrics.Should().BeTrue(
            "Prometheus 输出应包含运行时或 ASP.NET Core 自动 instrumentation 指标");
    }

    /// <summary>
    /// 非管理员用户访问 /metrics 应返回 401
    /// MetricsApiKeyMiddleware 在 JWT 认证中间件之后执行，
    /// 它自行验证 JWT 中的 Admin 角色，非管理员返回 401
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_NonAdminUser_ShouldReturn401()
    {
        // Arrange — 注册普通用户
        var token = await RegisterAndLoginAsync($"metrics_user_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/metrics");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
                "非管理员用户访问 /metrics 应返回 401");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion

    #region 2. Metrics 端点 API Key 认证

    /// <summary>
    /// /metrics 端点使用配置的 API Key（Bearer 方式）应返回 200
    /// 需要在 WebApplicationFactory 中配置 MetricsApiKey
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_WithApiKeyBearer_ShouldReturn200()
    {
        // Arrange — 创建配置了 API Key 的测试工厂
        const string testApiKey = "test-metrics-api-key-12345";

        using var customFactory = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Observability:MetricsApiKey"] = testApiKey
                });
            });
        });

        using var client = customFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", testApiKey);

        // Act
        var response = await client.GetAsync("/metrics");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "使用正确的 API Key（Bearer）应能访问 /metrics 端点");
    }

    /// <summary>
    /// /metrics 端点使用查询参数 API Key 应返回 200
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_WithApiKeyQueryParam_ShouldReturn200()
    {
        // Arrange
        const string testApiKey = "test-metrics-api-key-67890";

        using var customFactory = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Observability:MetricsApiKey"] = testApiKey
                });
            });
        });

        using var client = customFactory.CreateClient();

        // Act — 通过查询参数传递 API Key
        var response = await client.GetAsync($"/metrics?api_key={testApiKey}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "使用正确的 API Key（查询参数）应能访问 /metrics 端点");
    }

    /// <summary>
    /// /metrics 端点使用错误的 API Key 应返回 401
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public async Task Metrics_WithWrongApiKey_ShouldReturn401()
    {
        // Arrange
        const string testApiKey = "correct-api-key";

        using var customFactory = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Observability:MetricsApiKey"] = testApiKey
                });
            });
        });

        using var client = customFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "wrong-api-key");

        // Act
        var response = await client.GetAsync("/metrics");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "使用错误的 API Key 应返回 401");
    }

    #endregion

    #region 3. OpenTelemetry 追踪 Span 创建验证

    /// <summary>
    /// OpenTelemetry 追踪应为 HTTP 请求自动创建 Activity（Span）
    /// 使用 ActivitySource 和 ActivityListener 验证追踪行为
    /// Validates: Requirements 3.1
    /// </summary>
    [Fact]
    public async Task OpenTelemetry_ShouldCreateActivityForHttpRequests()
    {
        // Arrange — 使用 ActivityListener 捕获所有 Activity
        var capturedActivities = new List<Activity>();

        using var listener = new ActivityListener
        {
            ShouldListenTo = source => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                // 捕获 HTTP 请求相关的 Activity
                if (activity.OperationName.Contains("HTTP") ||
                    activity.DisplayName.Contains("GET") ||
                    activity.DisplayName.Contains("POST") ||
                    activity.Kind == ActivityKind.Server)
                {
                    capturedActivities.Add(activity);
                }
            }
        };

        ActivitySource.AddActivityListener(listener);

        try
        {
            // Act — 发送一个 HTTP 请求
            var response = await Client.GetAsync("/api/v1");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            // 应至少捕获到一个 Server 类型的 Activity
            // OpenTelemetry ASP.NET Core Instrumentation 会为每个请求创建 Activity
            capturedActivities.Should().NotBeEmpty(
                "OpenTelemetry 应为 HTTP 请求创建 Activity（Span）");

            // 验证 Activity 包含基本属性
            var serverActivity = capturedActivities
                .FirstOrDefault(a => a.Kind == ActivityKind.Server);

            if (serverActivity is not null)
            {
                serverActivity.TraceId.Should().NotBe(default(ActivityTraceId),
                    "Activity 应包含有效的 TraceId");
                serverActivity.SpanId.Should().NotBe(default(ActivitySpanId),
                    "Activity 应包含有效的 SpanId");
            }
        }
        finally
        {
            listener.Dispose();
        }
    }

    /// <summary>
    /// OpenTelemetry 追踪应过滤掉健康检查端点的 Span
    /// 设计文档中指定：过滤掉 /health 和 /metrics 端点的追踪，避免噪音
    /// Validates: Requirements 3.1
    /// </summary>
    [Fact]
    public async Task OpenTelemetry_ShouldFilterHealthCheckEndpoints()
    {
        // Arrange
        var capturedActivities = new List<Activity>();

        using var listener = new ActivityListener
        {
            ShouldListenTo = source =>
                source.Name.Contains("AspNetCore") || source.Name.Contains("Microsoft"),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.Kind == ActivityKind.Server)
                {
                    capturedActivities.Add(activity);
                }
            }
        };

        ActivitySource.AddActivityListener(listener);

        try
        {
            // Act — 发送健康检查请求
            capturedActivities.Clear();
            await Client.GetAsync("/health/live");

            // Assert — 健康检查端点不应产生 Server Activity
            // 注意：OpenTelemetry Filter 配置在 OpenTelemetryExtensions.cs 中
            // opts.Filter 过滤掉 /health 和 /metrics 路径
            var healthActivities = capturedActivities
                .Where(a => a.DisplayName.Contains("/health") ||
                           a.Tags.Any(t => t.Key == "http.route" &&
                                          t.Value?.Contains("/health") == true))
                .ToList();

            // 由于 Filter 配置，健康检查端点不应产生追踪 Span
            // 但 ActivityListener 可能在 Filter 之前捕获，所以这里验证的是
            // 如果有 Activity，它不应该被 OpenTelemetry 采样
            // 实际上 Filter 是在 ASP.NET Core Instrumentation 层面过滤的
            healthActivities.Should().BeEmpty(
                "健康检查端点应被 OpenTelemetry Filter 过滤，不产生追踪 Span");
        }
        finally
        {
            listener.Dispose();
        }
    }

    #endregion

    #region 4. Serilog TraceId 关联验证

    /// <summary>
    /// Serilog 日志配置应包含 ActivityEnricher
    /// 验证 Program.cs 中配置了 TraceId/SpanId 关联
    /// 通过检查 Serilog 日志输出模板中包含 TraceId 占位符来间接验证
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public async Task Serilog_LogOutputTemplate_ShouldContainTraceIdPlaceholder()
    {
        // Arrange — 读取 appsettings.json 配置
        using var scope = Factory.Services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        // Act — 获取 Serilog Console 输出模板配置
        var consoleTemplate = configuration["Serilog:WriteTo:0:Args:outputTemplate"];
        var fileTemplate = configuration["Serilog:WriteTo:1:Args:outputTemplate"];

        // Assert — 验证输出模板包含 TraceId 占位符
        // appsettings.json 中配置了 [{TraceId}] 占位符
        if (consoleTemplate is not null)
        {
            consoleTemplate.Should().Contain("TraceId",
                "Serilog Console 输出模板应包含 TraceId 占位符");
        }

        if (fileTemplate is not null)
        {
            fileTemplate.Should().Contain("TraceId",
                "Serilog File 输出模板应包含 TraceId 占位符");
        }

        // 至少一个输出模板应包含 TraceId
        var hasTraceId = (consoleTemplate?.Contains("TraceId") ?? false) ||
                         (fileTemplate?.Contains("TraceId") ?? false);
        hasTraceId.Should().BeTrue(
            "至少一个 Serilog 输出模板应包含 TraceId 占位符，实现日志与追踪关联");

        await Task.CompletedTask; // 保持异步签名一致
    }

    /// <summary>
    /// ActivityEnricher 应在有活跃 Activity 时注入 TraceId 到日志
    /// 直接测试 ActivityEnricher 的行为
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public void ActivityEnricher_ShouldInjectTraceIdWhenActivityExists()
    {
        // Arrange — 创建一个 Activity 并启动
        using var activitySource = new ActivitySource("test-source");
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(listener);

        using var activity = activitySource.StartActivity("test-operation");
        activity.Should().NotBeNull("测试 Activity 应成功创建");

        // 使用 Serilog InMemory Sink 捕获日志
        var inMemorySink = new InMemorySink();
        using var logger = new LoggerConfiguration()
            .Enrich.With(new Nexus.API.Observability.ActivityEnricher())
            .WriteTo.Sink(inMemorySink)
            .CreateLogger();

        // Act — 写入一条日志
        logger.Information("测试日志消息");

        // Assert — 验证日志事件包含 TraceId 属性
        inMemorySink.LogEvents.Should().HaveCount(1);
        var logEvent = inMemorySink.LogEvents.First();

        logEvent.Properties.Should().ContainKey("TraceId",
            "日志事件应包含 TraceId 属性");
        logEvent.Properties.Should().ContainKey("SpanId",
            "日志事件应包含 SpanId 属性");

        // TraceId 应为非空字符串（因为有活跃的 Activity）
        var traceIdValue = logEvent.Properties["TraceId"].ToString().Trim('"');
        traceIdValue.Should().NotBeNullOrEmpty(
            "有活跃 Activity 时，TraceId 应为非空字符串");

        var spanIdValue = logEvent.Properties["SpanId"].ToString().Trim('"');
        spanIdValue.Should().NotBeNullOrEmpty(
            "有活跃 Activity 时，SpanId 应为非空字符串");
    }

    /// <summary>
    /// ActivityEnricher 在无活跃 Activity 时应注入空字符串
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public void ActivityEnricher_ShouldInjectEmptyStringWhenNoActivity()
    {
        // Arrange — 确保没有活跃的 Activity
        Activity.Current = null;

        var inMemorySink = new InMemorySink();
        using var logger = new LoggerConfiguration()
            .Enrich.With(new Nexus.API.Observability.ActivityEnricher())
            .WriteTo.Sink(inMemorySink)
            .CreateLogger();

        // Act
        logger.Information("无 Activity 的日志消息");

        // Assert
        inMemorySink.LogEvents.Should().HaveCount(1);
        var logEvent = inMemorySink.LogEvents.First();

        logEvent.Properties.Should().ContainKey("TraceId");
        logEvent.Properties.Should().ContainKey("SpanId");

        // 无活跃 Activity 时应为空字符串
        var traceIdValue = logEvent.Properties["TraceId"].ToString().Trim('"');
        traceIdValue.Should().BeEmpty(
            "无活跃 Activity 时，TraceId 应为空字符串");
    }

    #endregion

    #region 5. 端点认证授权完整流程

    /// <summary>
    /// 完整认证流程：匿名 → 登录 → 访问受保护端点 → 登出
    /// 验证健康检查和指标端点的完整认证生命周期
    /// Validates: Requirements 6.1, 6.2, 6.3
    /// </summary>
    [Fact]
    public async Task FullAuthFlow_HealthAndMetricsEndpoints()
    {
        // Step 1: 匿名访问 — 公开端点应返回 200
        ClearAuthHeader();
        var liveResponse = await Client.GetAsync("/health/live");
        liveResponse.StatusCode.Should().Be(HttpStatusCode.OK,
            "Step 1: /health/live 匿名访问应返回 200");

        var startupResponse = await Client.GetAsync("/health/startup");
        startupResponse.StatusCode.Should().Be(HttpStatusCode.OK,
            "Step 1: /health/startup 匿名访问应返回 200");

        // Step 2: 匿名访问 — /health 和 /health/ready 允许匿名，/metrics 需认证
        var healthResponse = await Client.GetAsync("/health");
        healthResponse.StatusCode.Should().Be(HttpStatusCode.OK,
            "Step 2: /health 允许匿名访问，应返回 200");

        var readyResponse = await Client.GetAsync("/health/ready");
        readyResponse.StatusCode.Should().Be(HttpStatusCode.OK,
            "Step 2: /health/ready 允许匿名访问，应返回 200");

        var metricsResponse = await Client.GetAsync("/metrics");
        metricsResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "Step 2: /metrics 匿名访问应返回 401");

        // Step 3: 管理员登录
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        try
        {
            // Step 4: 认证后访问 — 所有端点应返回 200
            healthResponse = await Client.GetAsync("/health");
            healthResponse.StatusCode.Should().Be(HttpStatusCode.OK,
                "Step 4: /health 管理员认证后应返回 200");

            readyResponse = await Client.GetAsync("/health/ready");
            readyResponse.StatusCode.Should().Be(HttpStatusCode.OK,
                "Step 4: /health/ready 管理员认证后应返回 200");

            metricsResponse = await Client.GetAsync("/metrics");
            metricsResponse.StatusCode.Should().Be(HttpStatusCode.OK,
                "Step 4: /metrics 管理员认证后应返回 200");

            // Step 5: 验证 /health 返回完整组件信息
            var healthContent = await healthResponse.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(healthContent);
            var root = doc.RootElement;

            root.TryGetProperty("status", out _).Should().BeTrue(
                "Step 5: /health 响应应包含 status 字段");
            root.TryGetProperty("entries", out var entries).Should().BeTrue(
                "Step 5: /health 响应应包含 entries 字段");

            // 验证所有 5 个组件 + liveness 都存在
            var entryNames = new List<string>();
            foreach (var entry in entries.EnumerateObject())
            {
                entryNames.Add(entry.Name);
            }

            entryNames.Should().HaveCountGreaterThanOrEqualTo(5,
                "Step 5: /health 应包含至少 5 个组件的健康检查结果");

            // Step 6: 验证 /metrics 返回 Prometheus 格式
            var metricsContent = await metricsResponse.Content.ReadAsStringAsync();
            metricsContent.Should().NotBeNullOrEmpty(
                "Step 6: /metrics 应返回非空的 Prometheus 指标数据");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// 使用过期或无效的 JWT Token 访问受保护端点应返回 401
    /// Validates: Requirements 6.2, 6.4
    /// </summary>
    [Fact]
    public async Task ProtectedEndpoints_WithInvalidToken_ShouldReturn401()
    {
        // Arrange — 使用一个伪造的 JWT Token
        var invalidToken = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c";
        SetAuthHeader(invalidToken);

        try
        {
            // Act & Assert — /health 和 /health/ready 允许匿名，/metrics 需认证
            var healthResponse = await Client.GetAsync("/health");
            healthResponse.StatusCode.Should().Be(HttpStatusCode.OK,
                "/health 允许匿名访问，无效 JWT 也应返回 200");

            var readyResponse = await Client.GetAsync("/health/ready");
            readyResponse.StatusCode.Should().Be(HttpStatusCode.OK,
                "/health/ready 允许匿名访问，无效 JWT 也应返回 200");

            var metricsResponse = await Client.GetAsync("/metrics");
            metricsResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
                "无效 JWT 访问 /metrics 应返回 401");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// 健康检查端点响应格式应符合 HealthChecks.UI.Client 标准
    /// 验证所有端点返回的 JSON 结构一致性
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task HealthEndpoints_ShouldReturnConsistentJsonFormat()
    {
        // Arrange
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        // 需要测试的端点列表（包含匿名和认证端点）
        var endpoints = new[] { "/health", "/health/ready", "/health/live", "/health/startup" };

        try
        {
            foreach (var endpoint in endpoints)
            {
                // Act
                var response = await Client.GetAsync(endpoint);

                // Assert — 所有端点应返回 200（管理员已认证）
                response.StatusCode.Should().Be(HttpStatusCode.OK,
                    $"{endpoint} 管理员认证后应返回 200");

                response.Content.Headers.ContentType?.MediaType.Should().Be("application/json",
                    $"{endpoint} 应返回 JSON 格式");

                var content = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(content);
                var root = doc.RootElement;

                // HealthChecks.UI.Client 标准格式验证
                root.TryGetProperty("status", out var statusProp).Should().BeTrue(
                    $"{endpoint} 响应应包含 'status' 字段");
                statusProp.GetString().Should().BeOneOf("Healthy", "Degraded", "Unhealthy",
                    $"{endpoint} 的 status 值应合法");

                root.TryGetProperty("totalDuration", out _).Should().BeTrue(
                    $"{endpoint} 响应应包含 'totalDuration' 字段");

                root.TryGetProperty("entries", out var entriesProp).Should().BeTrue(
                    $"{endpoint} 响应应包含 'entries' 字段");

                // entries 应为对象类型
                entriesProp.ValueKind.Should().Be(JsonValueKind.Object,
                    $"{endpoint} 的 entries 应为 JSON 对象");
            }
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion

    #region 6. MetricsService 集成验证

    /// <summary>
    /// MetricsService 应作为 Singleton 注册在 DI 容器中
    /// Validates: Requirements 2.1
    /// </summary>
    [Fact]
    public void MetricsService_ShouldBeRegisteredAsSingleton()
    {
        // Arrange & Act
        using var scope1 = Factory.Services.CreateScope();
        using var scope2 = Factory.Services.CreateScope();

        var service1 = scope1.ServiceProvider.GetService<IMetricsService>();
        var service2 = scope2.ServiceProvider.GetService<IMetricsService>();

        // Assert
        service1.Should().NotBeNull("IMetricsService 应在 DI 容器中注册");
        service2.Should().NotBeNull("IMetricsService 应在 DI 容器中注册");

        // Singleton 验证：两个 scope 获取的应是同一实例
        service1.Should().BeSameAs(service2,
            "IMetricsService 应注册为 Singleton，确保全局唯一");
    }

    /// <summary>
    /// 发送 HTTP 请求后，Prometheus 端点应包含请求相关指标
    /// 通过 /metrics 端点验证 ASP.NET Core 自动 instrumentation 指标
    /// 注意：此测试使用独立的 WebApplicationFactory 避免与 API Key 测试的状态干扰
    /// Validates: Requirements 2.2, 2.6
    /// </summary>
    [Fact]
    public async Task MetricsService_ShouldRecordHttpRequestMetrics()
    {
        // Arrange — 创建独立的工厂实例，避免与其他测试的 OpenTelemetry 状态干扰
        // WithWebHostBuilder 创建的工厂会注册新的 MeterProvider，
        // 可能导致共享工厂的 Prometheus exporter 状态异常
        using var isolatedFactory = Factory.WithWebHostBuilder(_ => { });
        using var client = isolatedFactory.CreateClient();

        // 管理员登录
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var token = result!.Data!.Tokens.AccessToken;
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act — 发送多个请求以产生指标
        for (var i = 0; i < 3; i++)
        {
            await client.GetAsync("/api/v1");
        }

        // 等待指标收集完成
        await Task.Delay(200);

        // 获取 Prometheus 指标输出
        var response = await client.GetAsync("/metrics");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();

        // Assert — 验证 HTTP 请求指标存在
        // ASP.NET Core 自动 instrumentation 会记录 http_server_request_duration_seconds
        content.Should().Contain("http_server_request_duration_seconds",
            "Prometheus 输出应包含 ASP.NET Core HTTP 请求持续时间指标");

        // 验证 http_server_active_requests gauge 指标存在
        content.Should().Contain("http_server_active_requests",
            "Prometheus 输出应包含 HTTP 活跃请求数指标");
    }

    #endregion
}
