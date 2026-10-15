using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 搜索端点集成测试
/// 测试 /api/v1/search/* 端点
/// </summary>
public class SearchEndpointsTests : IntegrationTestBase
{
    public SearchEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 认证测试

    [Fact]
    public async Task Search_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/search?q=test");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 搜索功能测试

    [Fact]
    public async Task Search_WithKeyword_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"search_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/search?q=test&page=1&pageSize=10&includeDeleted=false");

            // Assert — 带全参数应稳定返回 200（曾因 page/pageSize/includeDeleted 无可空默认值被判定必填而 400）
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Search_WithoutOptionalParams_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"search_min_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act — 只带 q，省略 page/pageSize/includeDeleted
            var response = await Client.GetAsync("/api/v1/search?q=test");

            // Assert — 可选参数缺省不应 400（handler 的 Math.Max/Clamp 防御代码本意就是默认值）
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Suggestions_WithoutOptionalParams_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"sugg_min_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act — 省略 limit
            var response = await Client.GetAsync("/api/v1/search/suggestions?q=file");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Search_EmptyKeyword_ShouldReturnBadRequestOrEmpty()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"search_empty_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/search?q=");

            // Assert — 空关键字可能返回 400 或空结果集
            response.StatusCode.Should().BeOneOf(
                HttpStatusCode.OK, HttpStatusCode.BadRequest);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion
}
