using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 系统设置端点集成测试
/// 测试 /api/v1/system/settings/* 和 /api/v1/public/settings/* 端点
/// </summary>
public class SettingsEndpointsTests : IntegrationTestBase
{
    public SettingsEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 公开设置端点

    [Fact]
    public async Task GetPublicSettings_Anonymous_ShouldReturnSuccess()
    {
        // Arrange
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/api/v1/public/settings/site");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
    }

    [Fact]
    public async Task GetMaintenanceStatus_Anonymous_ShouldReturnSuccess()
    {
        // Arrange
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/api/v1/public/settings/maintenance");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
    }

    #endregion

    #region 系统设置端点 — 认证

    [Fact]
    public async Task GetSystemSettings_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/system/settings");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetSystemSettings_AsAdmin_ShouldReturnSuccess()
    {
        // Arrange — 系统设置需要管理员权限，使用种子管理员账号
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var token = loginResult!.Data!.Tokens.AccessToken;
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/system/settings");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion

    #region 根目录配置端点

    [Fact]
    public async Task GetRootDir_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/settings/root-directory");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetRootDir_Authenticated_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"rootdir_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/settings/root-directory");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion
}
