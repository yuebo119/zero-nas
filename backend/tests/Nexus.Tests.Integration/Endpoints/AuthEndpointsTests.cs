using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 认证端点集成测试
/// 测试 /api/v1/auth/* 端点
/// </summary>
public class AuthEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{

    #region 注册测试

    [Fact]
    public async Task Register_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var request = new
        {
            username = $"user_{Guid.NewGuid():N}",
            email = $"user_{Guid.NewGuid():N}@example.com",
            password = "Test@123456"
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.User.Username.Should().Be(request.username);
        result.Data.Tokens.AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Register_WithRoleInBody_ShouldCreateNormalUser()
    {
        // 回归：注册请求体里塞 role=Admin 不得提权（DTO 已移除 Role，服务端固定 User）
        var username = $"roleesc_{Guid.NewGuid():N}";
        var response = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456",
            role = "Admin"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        result!.Data!.User.Role.Should().Be("user", "自助注册只能创建普通用户");

        // 用注册得到的令牌访问管理员接口应被拒绝
        SetAuthHeader(result.Data.Tokens.AccessToken);
        try
        {
            var adminResponse = await Client.GetAsync("/api/v1/users");
            adminResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Register_WithWeakPassword_ShouldReturnError()
    {
        // Arrange
        var request = new
        {
            username = "weakpwduser",
            email = "weakpwd@example.com",
            password = "123"  // 弱密码
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().NotBeNull();
    }

    [Fact]
    public async Task Register_WithDuplicateUsername_ShouldReturnError()
    {
        // Arrange - 先注册一个用户
        var username = $"dupuser_{Guid.NewGuid():N}";
        await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456"
        });

        // Act - 尝试用相同用户名再次注册
        var response = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = "another@example.com",
            password = "Test@123456"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    #endregion

    #region 登录测试

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnTokens()
    {
        // Arrange - 先注册用户
        var username = $"loginuser_{Guid.NewGuid():N}";
        var password = "Test@123456";
        
        await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password
        });

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password,
            rememberMe = false
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data!.Tokens.AccessToken.Should().NotBeNullOrEmpty();
        result.Data.Tokens.RefreshToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ShouldReturnUnauthorized()
    {
        // Arrange - 先注册用户
        var username = $"wrongpwd_{Guid.NewGuid():N}";
        
        await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456"
        });

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "WrongPassword123",
            rememberMe = false
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithNonExistentUser_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "nonexistent_user_12345",
            password = "Test@123456",
            rememberMe = false
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Token 刷新测试

    [Fact]
    public async Task RefreshToken_WithValidToken_ShouldReturnNewTokens()
    {
        // Arrange - 注册并获取 token
        var username = $"refresh_{Guid.NewGuid():N}";
        var registerResponse = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456"
        });
        
        var registerResult = await registerResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var refreshToken = registerResult!.Data!.Tokens.RefreshToken;

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new
        {
            refreshToken
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<TokenInfo>>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data!.AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task RefreshToken_WithInvalidToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new
        {
            refreshToken = "invalid-refresh-token"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 登出测试

    [Fact]
    public async Task Logout_WithValidToken_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"logout_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PostAsync("/api/v1/auth/logout", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task Logout_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.PostAsync("/api/v1/auth/logout", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion
}
