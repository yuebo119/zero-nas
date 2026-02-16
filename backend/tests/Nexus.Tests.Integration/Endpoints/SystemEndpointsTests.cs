using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 系统端点集成测试
/// 测试健康检查和系统信息端点
/// </summary>
public class SystemEndpointsTests : IntegrationTestBase
{
    public SystemEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 健康检查测试

    [Fact]
    public async Task HealthCheck_Live_ShouldReturnOk()
    {
        // Act - /health/live 端点允许匿名访问
        var response = await Client.GetAsync("/health/live");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task HealthCheck_Startup_ShouldReturnOk()
    {
        // Act - /health/startup 端点允许匿名访问，包含 SQLite 和 AI 模型检查
        var response = await Client.GetAsync("/health/startup");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    #endregion

    #region API 版本测试

    [Fact]
    public async Task ApiVersion_ShouldReturnVersionInfo()
    {
        // Act
        var response = await Client.GetAsync("/api/v1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    #endregion

    #region 系统状态测试

    [Fact]
    public async Task GetSystemStatus_WithValidToken_ShouldReturnStatus()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"status_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/system/status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetSystemStatus_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/system/status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetSystemStats_WithValidToken_ShouldReturnStats()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"stats_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/system/stats");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    #endregion
}
