using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 用户端点集成测试
/// 测试 /api/v1/users/* 端点
/// </summary>
public class UserEndpointsTests : IntegrationTestBase
{
    public UserEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 获取当前用户测试

    [Fact]
    public async Task GetCurrentUser_WithValidToken_ShouldReturnUserInfo()
    {
        // Arrange
        var username = $"me_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/users/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain(username);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetCurrentUser_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/users/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 更新用户信息测试

    [Fact]
    public async Task UpdateCurrentUser_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"update_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/users/me", new
        {
            email = $"updated_{Guid.NewGuid():N}@example.com"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    #endregion

    #region 修改密码测试

    [Fact]
    public async Task ChangePassword_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var username = $"changepwd_{Guid.NewGuid():N}";
        var oldPassword = "Test@123456";
        var newPassword = "NewTest@123456";
        
        var token = await RegisterAndLoginAsync(username, null, oldPassword);
        SetAuthHeader(token);

        // Act - 使用 PUT 方法
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/password", new
        {
            currentPassword = oldPassword,
            newPassword = newPassword,
            confirmPassword = newPassword
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"wrongpwd_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act - 使用 PUT 方法
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/password", new
        {
            currentPassword = "WrongPassword123",
            newPassword = "NewTest@123456",
            confirmPassword = "NewTest@123456"
        });

        // Assert
        response.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized);
        
        ClearAuthHeader();
    }

    #endregion
}
