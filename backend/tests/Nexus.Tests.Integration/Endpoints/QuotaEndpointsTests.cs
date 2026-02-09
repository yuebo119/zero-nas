using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 配额端点集成测试
/// 测试 /api/v1/quota/* 端点
/// </summary>
public class QuotaEndpointsTests : IntegrationTestBase
{
    public QuotaEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 获取当前用户配额测试

    [Fact]
    public async Task GetCurrentUserQuota_WithValidToken_ShouldReturnQuota()
    {
        // Arrange
        var username = $"quota_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/quota/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("storageLimit");
        content.Should().Contain("storageUsed");
        content.Should().Contain("storageAvailable");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetCurrentUserQuota_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/quota/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 预检查上传配额测试

    [Fact]
    public async Task PreCheckUpload_WithValidFileSize_ShouldReturnAllowed()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"precheck_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act - 检查 1MB 文件
        var response = await Client.GetAsync("/api/v1/quota/check?fileSize=1048576");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("isAllowed");
        content.Should().Contain("true");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task PreCheckUpload_WithInvalidFileSize_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"invalidsize_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act - 检查无效文件大小
        var response = await Client.GetAsync("/api/v1/quota/check?fileSize=0");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task PreCheckUpload_WithNegativeFileSize_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"negsize_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/quota/check?fileSize=-100");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    #endregion

    #region 批量预检查上传配额测试

    [Fact]
    public async Task BatchPreCheckUpload_WithValidFiles_ShouldReturnResults()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"batchcheck_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/quota/check/batch", new
        {
            files = new[]
            {
                new { fileName = "test1.txt", fileSize = 1024 },
                new { fileName = "test2.txt", fileSize = 2048 }
            }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("isAllowed");
        content.Should().Contain("results");
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task BatchPreCheckUpload_WithEmptyFiles_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"emptyfiles_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/quota/check/batch", new
        {
            files = Array.Empty<object>()
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    #endregion

    #region 获取存储使用趋势测试

    [Fact]
    public async Task GetStorageUsageTrend_WithValidToken_ShouldReturnTrend()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"trend_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/quota/trend?days=30");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    #endregion

    #region 配额信息完整性测试 (Property 19)

    [Fact]
    public async Task GetCurrentUserQuota_ShouldContainAllRequiredFields()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"complete_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/quota/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        
        // 验证配额信息完整性 (Property 19)
        content.Should().Contain("storageLimit");      // 总配额
        content.Should().Contain("storageUsed");       // 已用空间
        content.Should().Contain("storageAvailable");  // 剩余空间
        content.Should().Contain("usagePercent");      // 使用百分比
        content.Should().Contain("singleFileLimit");   // 单文件大小限制
        
        ClearAuthHeader();
    }

    #endregion

    #region 登录响应权限完整性测试 (Property 21)

    [Fact]
    public async Task Login_ShouldReturnCompletePermissionInfo()
    {
        // Arrange
        var username = $"loginperm_{Guid.NewGuid():N}";
        var password = "Test@123456";
        
        // 先注册
        await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email = $"{username}@example.com",
            password
        });

        // Act - 登录
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password,
            rememberMe = false
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        
        // 验证登录响应包含权限信息 (Property 21)
        content.Should().Contain("role");
        content.Should().Contain("tokens");
    }

    #endregion
}
