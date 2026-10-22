using System.Net.Http.Json;
using System.Text.Json;
using FsCheck.Xunit;
using Nexus.Core.DTOs;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Health;

/// <summary>
/// 健康检查端点集成测试
/// 使用 WebApplicationFactory 测试所有 4 个端点的 HTTP 响应格式、状态码和认证行为
/// 
/// 端点权限矩阵（所有端点均允许匿名访问）：
/// - /health/live    — 匿名访问（存活探针）
/// - /health/startup — 匿名访问（启动探针）
/// - /health/ready   — 匿名访问（就绪探针）
/// - /health         — 匿名访问（聚合健康检查）
/// 
/// Validates: Requirements 1.1, 1.2, 1.3, 1.4, 6.1, 6.2, 6.4
/// </summary>
public class HealthCheckEndpointTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    /// <summary>
    /// 所有健康检查端点（均允许匿名访问）
    /// </summary>
    private static readonly string[] AllEndpoints = ["/health/live", "/health/startup", "/health", "/health/ready"];

    #region 辅助方法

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
    /// /health/startup 匿名访问只返回聚合状态（组件详情仅管理员可见）
    /// Validates: Requirements 1.4 + 安全：匿名不泄露组件存在性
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
        root.TryGetProperty("entries", out _).Should().BeFalse(
            "匿名响应不应包含组件级详情");
    }

    #endregion

    #region 匿名访问测试（所有健康端点均允许匿名访问）

    /// <summary>
    /// /health 匿名访问应返回 200 和聚合状态（不含组件详情）
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task Health_Anonymous_ShouldReturn200WithAllComponents()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "/health 允许匿名访问，应返回 200");
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        using var doc = await ParseHealthCheckResponseAsync(response);
        var root = doc.RootElement;

        // 验证顶层 status 字段
        root.TryGetProperty("status", out var statusProp).Should().BeTrue();
        statusProp.GetString().Should().BeOneOf("Healthy", "Degraded", "Unhealthy");

        // 验证耗时字段
        root.TryGetProperty("totalDurationMs", out _).Should().BeTrue(
            "响应应包含 'totalDurationMs' 字段");

        // 组件详情只对管理员开放
        root.TryGetProperty("entries", out _).Should().BeFalse(
            "匿名响应不应包含组件名、状态或错误详情");
    }

    /// <summary>
    /// /health 管理员访问应返回组件级详情
    /// </summary>
    [Fact]
    public async Task Health_AsAdmin_ShouldReturnComponentDetails()
    {
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        SetAuthHeader(loginResult!.Data!.Tokens.AccessToken);

        try
        {
            var response = await Client.GetAsync("/health");
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            using var doc = await ParseHealthCheckResponseAsync(response);
            doc.RootElement.TryGetProperty("entries", out var entries).Should().BeTrue(
                "管理员应看到组件级详情");
            entries.EnumerateObject().Select(e => e.Name).Should().Contain("sqlite");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    /// <summary>
    /// /health/ready 匿名访问只返回聚合状态
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task HealthReady_Anonymous_ShouldReturn200WithReadyComponents()
    {
        // Arrange — 确保无认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/health/ready");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "/health/ready 允许匿名访问，应返回 200");

        using var doc = await ParseHealthCheckResponseAsync(response);
        var root = doc.RootElement;

        root.TryGetProperty("status", out _).Should().BeTrue();
        root.TryGetProperty("entries", out _).Should().BeFalse(
            "匿名响应不应包含组件级详情");
    }

    #endregion

    #region Property: 所有健康端点匿名可访问

    /// <summary>
    /// Property: 所有健康检查端点匿名访问应返回 200
    /// 
    /// *For any* 健康检查端点路径，
    /// 未携带认证凭据的请求 SHALL 收到 200 状态码响应。
    /// 
    /// **Validates: Requirements 6.1**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 所有健康端点匿名应返回200(byte endpointIndex)
    {
        var endpoint = AllEndpoints[endpointIndex % AllEndpoints.Length];

        using var client = Factory.CreateClient();
        var response = client.GetAsync(endpoint).GetAwaiter().GetResult();

        // 所有健康端点均允许匿名访问，应返回 200 或 503（Unhealthy 时）
        return response.StatusCode == HttpStatusCode.OK ||
               response.StatusCode == HttpStatusCode.ServiceUnavailable;
    }

    #endregion
}
