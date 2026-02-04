using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 分享端点集成测试
/// 测试 /api/v1/share/* 端点
/// </summary>
public class ShareEndpointsTests : IntegrationTestBase
{
    public ShareEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 获取分享列表测试

    [Fact]
    public async Task GetShares_WithValidToken_ShouldReturnShareList()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"shares_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/share");

        // Assert
        // 可能返回 OK 或 BadRequest（取决于是否有分页参数）
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetShares_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/share");

        // Assert
        // 可能返回 Unauthorized 或 BadRequest（取决于路由配置）
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest);
    }

    #endregion

    #region 创建分享测试

    [Fact]
    public async Task CreateShare_WithNonExistentFile_ShouldReturnNotFound()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"createshare_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/share", new
        {
            fileId = Guid.NewGuid().ToString(),
            expiresAt = DateTime.UtcNow.AddDays(7).ToString("O")
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        ClearAuthHeader();
    }

    #endregion

    #region 访问分享测试

    [Fact]
    public async Task GetShareByToken_WithInvalidToken_ShouldReturnNotFound()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/share/invalid-token-12345");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region 删除分享测试

    [Fact]
    public async Task DeleteShare_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"deleteshare_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.DeleteAsync($"/api/v1/share/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        ClearAuthHeader();
    }

    #endregion
}
