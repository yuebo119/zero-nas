using System.Text.Json;
using FsCheck.Xunit;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Health;

/// <summary>
/// 健康检查端点集成测试
/// 使用 WebApplicationFactory 测试所有 4 个端点的 HTTP 响应格式、状态码和认证行为
/// 
/// 端点权限矩阵：
/// - /health/live    — 匿名访问（存活探针）
/// - /health/startup — 匿名访问（启动探针）
/// - /health/ready   — 管理员认证（就绪探针）
/// - /health         — 管理员认证（聚合健康检查）
/// 
/// Validates: Requirements 1.1, 1.2, 1.3, 1.4, 6.1, 6.2, 6.4
/// </summary>
public class HealthCheckEndpointTests : IntegrationTestBase
{
    /// <summary>
    /// 匿名端点列表（允许未认证访问）
    /// </summary>
    private static readonly string[] AnonymousEndpoints = ["/health/live", "/health/startup"];

    /// <summary>
    /// 受保护端点列表（需要管理员认证）
    /// </summary>
    private static readonly string[] ProtectedEndpoints = ["/health", "/health/ready"];

    public HealthCheckEndpointTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 辅助方法

    /// <summary>
    /// 使用种子管理员账号登录并返回 JWT Token
    /// Program.cs 中种子数据：admin / admin123，角色为 Admin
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

    /// <summary>
    /// 反序列化健康检查 UI 响应（HealthChecks.UI.Client 格式）
    /// </summary>
    private static async Task<JsonDocument> ParseHealthCheckResponseAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        content.Should().NotBeNullOrEmpty("健康检查响应体不应为空");
        return JsonDocument.Parse(content);
    }

    #endregion

    #region 匿名端点测试

    /// <summary>
    /// /health/live 匿名访问应返回 200
    /// Validates: Requirements 1.3, 6.1
    /// </summary>
    [Fact]
    public async Task HealthLive_Anonymous_ShouldReturn200()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health/live");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "/health/live 应允许匿名访问，用于容器编排存活探测");
    }

    /// <summary>
    /// /health/live 应返回有效的 JSON 健康检查响应
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public async Task HealthLive_ShouldReturnValidJsonResponse()
    {
        // Act
        var response = await Client.GetAsync("/health/live");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json",
            "健康检查响应应为 JSON 格式");

        using var doc = await ParseHealthCheckResponseAsync(response);
        var root = doc.RootElement;

        // HealthChecks.UI.Client 格式包含 status 字段
        root.TryGetProperty("status", out var statusProp).Should().BeTrue(
            "响应应包含 'status' 字段");
        var status = statusProp.GetString();
        status.Should().BeOneOf("Healthy", "Degraded", "Unhealthy",
            "状态值应为 Healthy、Degraded 或 Unhealthy 之一");
    }

    /// <summary>
    /// /health/startup 匿名访问应返回 200
    /// Validates: Requirements 1.4, 6.1
    /// </summary>
    [Fact]
    public async Task HealthStartup_Anonymous_ShouldReturn200()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health/startup");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "/health/startup 应允许匿名访问，用于容器编排启动探测");
    }

    /// <summary>
    /// /health/startup 应返回有效的 JSON 健康检查响应，包含 startup 标签的组件
    /// Validates: Requirements 1.4
    /// </summary>
    [Fact]
    public async Task HealthStartup_ShouldReturnValidJsonWithStartupComponents()
    {
        // Act
        var response = await Client.GetAsync("/health/startup");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = await ParseHealthCheckResponseAsync(response);
        var root = doc.RootElement;

        root.TryGetProperty("status", out _).Should().BeTrue("响应应包含 'status' 字段");
        root.TryGetProperty("entries", out var entries).Should().BeTrue("响应应包含 'entries' 字段");

        // startup 标签的组件：sqlite、ai-model
        var entryNames = new List<string>();
        foreach (var entry in entries.EnumerateObject())
        {
            entryNames.Add(entry.Name);
        }

        entryNames.Should().Contain("sqlite", "启动探针应包含 SQLite 检查");
        entryNames.Should().Contain("ai-model", "启动探针应包含 AI 模型检查");
    }

    #endregion

    #region 受保护端点 — 未认证测试

    /// <summary>
    /// /health 未认证访问应返回 401
    /// Validates: Requirements 6.2, 6.4
    /// </summary>
    [Fact]
    public async Task Health_Unauthenticated_ShouldReturn401()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "/health 需要管理员认证，未认证应返回 401");
    }

    /// <summary>
    /// /health/ready 未认证访问应返回 401
    /// Validates: Requirements 6.2, 6.4
    /// </summary>
    [Fact]
    public async Task HealthReady_Unauthenticated_ShouldReturn401()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health/ready");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "/health/ready 需要管理员认证，未认证应返回 401");
    }

    #endregion

    #region 受保护端点 — 认证后测试

    /// <summary>
    /// /health 管理员认证后应返回 200 和完整组件状态
    /// Validates: Requirements 1.1, 6.2
    /// </summary>
    [Fact]
    public async Task Health_Authenticated_ShouldReturn200WithAllComponents()
    {
        // Arrange — 使用管理员 Token
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/health");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK,
                "/health 管理员认证后应返回 200");
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

            using var doc = await ParseHealthCheckResponseAsync(response);
            var root = doc.RootElement;

            // 验证顶层 status 字段
            root.TryGetProperty("status", out var statusProp).Should().BeTrue();
            statusProp.GetString().Should().BeOneOf("Healthy", "Degraded", "Unhealthy");

            // 验证 totalDuration 字段
            root.TryGetProperty("totalDuration", out _).Should().BeTrue(
                "响应应包含 'totalDuration' 字段");

            // 验证 entries 包含所有 5 个组件 + liveness
            root.TryGetProperty("entries", out var entries).Should().BeTrue();
            var entryNames = new List<string>();
            foreach (var entry in entries.EnumerateObject())
            {
                entryNames.Add(entry.Name);

                // 每个条目应包含 status 字段
                entry.Value.TryGetProperty("status", out var entryStatus).Should().BeTrue(
                    $"组件 '{entry.Name}' 应包含 'status' 字段");
                entryStatus.GetString().Should().BeOneOf("Healthy", "Degraded", "Unhealthy",
                    $"组件 '{entry.Name}' 的状态值应合法");

                // 每个条目应包含 duration 字段
                entry.Value.TryGetProperty("duration", out _).Should().BeTrue(
                    $"组件 '{entry.Name}' 应包含 'duration' 字段");
            }

            // 验证所有已注册的健康检查组件都存在
            entryNames.Should().Contain("sqlite", "应包含 SQLite 健康检查");
            entryNames.Should().Contain("hangfire", "应包含 Hangfire 健康检查");
            entryNames.Should().Contain("signalr", "应包含 SignalR 健康检查");
            entryNames.Should().Contain("disk-space", "应包含磁盘空间健康检查");
            entryNames.Should().Contain("ai-model", "应包含 AI 模型健康检查");
            entryNames.Should().Contain("liveness", "应包含存活检查");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// /health/ready 管理员认证后应返回 200 和就绪组件状态
    /// Validates: Requirements 1.2, 6.2
    /// </summary>
    [Fact]
    public async Task HealthReady_Authenticated_ShouldReturn200WithReadyComponents()
    {
        // Arrange
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/health/ready");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK,
                "/health/ready 管理员认证后应返回 200");

            using var doc = await ParseHealthCheckResponseAsync(response);
            var root = doc.RootElement;

            root.TryGetProperty("status", out _).Should().BeTrue();
            root.TryGetProperty("entries", out var entries).Should().BeTrue();

            // ready 标签的组件：sqlite、hangfire、disk-space
            var entryNames = new List<string>();
            foreach (var entry in entries.EnumerateObject())
            {
                entryNames.Add(entry.Name);
            }

            entryNames.Should().Contain("sqlite", "就绪探针应包含 SQLite 检查");
            entryNames.Should().Contain("hangfire", "就绪探针应包含 Hangfire 检查");
            entryNames.Should().Contain("disk-space", "就绪探针应包含磁盘空间检查");

            // 不应包含非 ready 标签的组件
            entryNames.Should().NotContain("signalr", "就绪探针不应包含 SignalR 检查");
            entryNames.Should().NotContain("liveness", "就绪探针不应包含存活检查");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion

    #region 非管理员用户访问受保护端点

    /// <summary>
    /// 非管理员用户访问 /health 应返回 403（已认证但无权限）
    /// Validates: Requirements 6.2
    /// </summary>
    [Fact]
    public async Task Health_NonAdminUser_ShouldReturnForbidden()
    {
        // Arrange — 注册普通用户（默认角色为 User，非 Admin）
        var token = await RegisterAndLoginAsync($"regular_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/health");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
                "非管理员用户访问 /health 应返回 403 Forbidden");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// 非管理员用户访问 /health/ready 应返回 403
    /// Validates: Requirements 6.2
    /// </summary>
    [Fact]
    public async Task HealthReady_NonAdminUser_ShouldReturnForbidden()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"regular2_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/health/ready");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
                "非管理员用户访问 /health/ready 应返回 403 Forbidden");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion

    #region Property 9: 受保护端点认证强制

    /// <summary>
    /// Property 9: 受保护端点认证强制
    /// 
    /// *For any* 受保护的健康检查端点路径（/health、/health/ready），
    /// 未携带有效认证凭据的请求 SHALL 收到 401 状态码响应。
    /// 
    /// 使用 FsCheck 生成受保护端点路径的随机索引，验证未认证请求返回 401。
    /// 
    /// **Validates: Requirements 6.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 受保护端点未认证应返回401(byte endpointIndex)
    {
        // 使用随机 byte 映射到受保护端点列表
        var endpoint = ProtectedEndpoints[endpointIndex % ProtectedEndpoints.Length];

        // 为每次测试创建独立的 HttpClient，确保无认证头
        using var client = Factory.CreateClient();

        // 发送未认证请求
        var response = client.GetAsync(endpoint).GetAwaiter().GetResult();

        // 验证：未认证请求应返回 401
        return response.StatusCode == HttpStatusCode.Unauthorized;
    }

    /// <summary>
    /// Property 9 补充：匿名端点不受认证限制
    /// 
    /// *For any* 匿名健康检查端点路径（/health/live、/health/startup），
    /// 未携带认证凭据的请求 SHALL 收到 200 状态码响应。
    /// 
    /// **Validates: Requirements 6.1**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 匿名端点未认证应返回200(byte endpointIndex)
    {
        // 使用随机 byte 映射到匿名端点列表
        var endpoint = AnonymousEndpoints[endpointIndex % AnonymousEndpoints.Length];

        // 为每次测试创建独立的 HttpClient，确保无认证头
        using var client = Factory.CreateClient();

        // 发送未认证请求
        var response = client.GetAsync(endpoint).GetAwaiter().GetResult();

        // 验证：匿名端点应返回 200
        return response.StatusCode == HttpStatusCode.OK;
    }

    #endregion
}
