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

    #region 会话撤销（sid 校验）

    [Fact]
    public async Task Logout_ShouldInvalidateAccessTokenImmediately()
    {
        var token = await RegisterAndLoginAsync($"revoke_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Client.PostAsync("/api/v1/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 使用同一个 access token 再请求：会话行已删除，必须 401
        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        ClearAuthHeader();
    }

    [Fact]
    public async Task RefreshedAccessToken_ShouldCarrySessionAndBeRevocable()
    {
        var username = $"revoke_refresh_{Guid.NewGuid():N}";
        var register = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456"
        });
        var registered = await register.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);

        var refresh = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new
        {
            refreshToken = registered!.Data!.Tokens.RefreshToken
        });
        using var refreshDoc = System.Text.Json.JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        var newAccess = refreshDoc.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;

        SetAuthHeader(newAccess);
        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.OK,
            "刷新后的 access token 必须携带 sid 并通过会话校验");

        (await Client.PostAsync("/api/v1/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "登出后刷新得到的 access token 也应立即失效");

        ClearAuthHeader();
    }

    [Fact]
    public async Task DisabledUser_AccessToken_ShouldBeInvalidated()
    {
        var victimName = $"revoke_disable_{Guid.NewGuid():N}";
        var victimRegister = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username = victimName,
            email = $"{victimName}@example.com",
            password = "Test@123456"
        });
        var victim = await victimRegister.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var victimToken = victim!.Data!.Tokens.AccessToken;
        var victimId = victim.Data.User.Id;

        var adminToken = await GetAdminTokenAsync();
        SetAuthHeader(adminToken);
        var disable = await Client.PutAsJsonAsync($"/api/v1/users/{victimId}/status", new { isActive = false });
        disable.StatusCode.Should().Be(HttpStatusCode.OK);

        SetAuthHeader(victimToken);
        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "禁用账号后旧 access token 必须立即失效");

        ClearAuthHeader();
    }

    [Fact]
    public async Task RoleChange_ShouldInvalidateOldAccessToken()
    {
        var userName = $"revoke_role_{Guid.NewGuid():N}";
        var register = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username = userName,
            email = $"{userName}@example.com",
            password = "Test@123456"
        });
        var registered = await register.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var oldToken = registered!.Data!.Tokens.AccessToken;
        var userId = registered.Data.User.Id;

        var adminToken = await GetAdminTokenAsync();
        SetAuthHeader(adminToken);
        var promote = await Client.PutAsJsonAsync($"/api/v1/users/{userId}/role", new { role = "Admin" });
        promote.StatusCode.Should().Be(HttpStatusCode.OK);

        // 旧令牌角色是 user，会话已被踢，必须 401
        SetAuthHeader(oldToken);
        (await Client.GetAsync("/api/v1/users/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "改角色后旧 access token 必须失效，避免降权/提权后继续使用旧 claim");

        // 重新登录应拿到新角色
        var relogin = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = userName,
            password = "Test@123456",
            rememberMe = false
        });
        var reloginResult = await relogin.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        reloginResult!.Data!.User.Role.Should().Be("admin");

        ClearAuthHeader();
    }

    [Fact]
    public async Task ConcurrentRefresh_ShouldAllowOnlyOneWinner_AndRevokeFamily()
    {
        var username = $"refresh_race_{Guid.NewGuid():N}";
        var register = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password = "Test@123456"
        });
        var registered = await register.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var refreshToken = registered!.Data!.Tokens.RefreshToken;

        // 用不共享 Cookie 容器的独立客户端：否则先完成的响应会更新 Cookie，
        // 后一个请求会优先读取新 Cookie 而不是请求体里的旧 token，竞争同一枚令牌的场景就失效了
        using var refreshClientA = Factory.CreateClient(
            new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var refreshClientB = Factory.CreateClient(
            new WebApplicationFactoryClientOptions { HandleCookies = false });

        // 同一 refresh token 并发刷新：条件 UPDATE 只允许一个成功
        var responses = await Task.WhenAll(
            refreshClientA.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken }),
            refreshClientB.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken }));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1,
            "并发刷新只能有一个赢家");
        responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).Should().Be(1,
            "输家应按重放/令牌失效被拒绝");

        // 输家触发家族撤销后，赢家拿到的新 refresh token 也应失效
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()));
        var winnerBody = bodies.First(b => b.Contains("\"accessToken\""));
        using var doc = System.Text.Json.JsonDocument.Parse(winnerBody);
        var newRefresh = doc.RootElement.GetProperty("data").GetProperty("refreshToken").GetString();

        using var reuseClient = Factory.CreateClient(
            new WebApplicationFactoryClientOptions { HandleCookies = false });
        var reuse = await reuseClient.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = newRefresh });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "检测到并发重放后整个令牌家族必须被撤销");
    }

    private async Task<string> GetAdminTokenAsync()
    {
        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        var result = await login.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        return result!.Data!.Tokens.AccessToken;
    }

    #endregion
}
