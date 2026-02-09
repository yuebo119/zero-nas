using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 权限端点集成测试
/// 测试 /api/v1/permissions/* 端点
/// </summary>
public class PermissionEndpointsTests : IntegrationTestBase
{
    public PermissionEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 获取当前用户权限测试

    [Fact]
    public async Task GetCurrentUserPermissions_WithValidToken_ShouldReturnPermissions()
    {
        // Arrange
        var username = $"perm_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/permissions/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("featurePermissions");
        content.Should().Contain("role");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetCurrentUserPermissions_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/permissions/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 检查功能权限测试

    [Fact]
    public async Task CheckFeaturePermission_WithValidPermission_ShouldReturnResult()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"checkperm_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/permissions/check/feature?permission=FileRead");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("hasPermission");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task CheckFeaturePermission_WithInvalidPermission_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"invalidperm_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/permissions/check/feature?permission=InvalidPermission");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    #endregion

    #region 获取所有角色测试

    [Fact]
    public async Task GetAllRoles_WithValidToken_ShouldReturnRoles()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"roles_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/permissions/roles");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Admin");
        content.Should().Contain("Power");
        content.Should().Contain("User");
        content.Should().Contain("Guest");
        
        ClearAuthHeader();
    }

    #endregion

    #region 获取角色默认配置测试

    [Theory]
    [InlineData("Admin")]
    [InlineData("Power")]
    [InlineData("User")]
    [InlineData("Guest")]
    public async Task GetRoleDefaults_WithValidRole_ShouldReturnDefaults(string role)
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"roledef_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync($"/api/v1/permissions/roles/{role}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("defaultStorageLimit");
        content.Should().Contain("defaultSingleFileLimit");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetRoleDefaults_WithInvalidRole_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"invalidrole_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/permissions/roles/InvalidRole");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    #endregion

    #region 权限拒绝测试 (Property 6)

    [Fact]
    public async Task AccessAdminEndpoint_WithNonAdminUser_ShouldReturnForbidden()
    {
        // Arrange - 普通用户
        var token = await RegisterAndLoginAsync($"nonadmin_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act - 尝试访问管理员端点（系统配额统计需要管理员权限）
        var response = await Client.GetAsync("/api/v1/quota/stats");

        // Assert - 应该返回 403 Forbidden
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        
        ClearAuthHeader();
    }

    #endregion
}
