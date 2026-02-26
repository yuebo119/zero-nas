using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 下载管理端点集成测试
/// 测试 /api/v1/downloads/* 端点
/// </summary>
public class DownloadEndpointsTests : IntegrationTestBase
{
    public DownloadEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 认证测试

    [Fact]
    public async Task GetTasks_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/downloads");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateTask_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.PostAsJsonAsync("/api/v1/downloads", new
        {
            url = "https://example.com/file.zip",
            name = "test"
        });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 下载任务列表

    [Fact]
    public async Task GetTasks_Authenticated_ShouldReturnEmptyList()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"dl_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/downloads");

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

    [Fact]
    public async Task GetTasks_WithStatusFilter_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"dl_filter_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/downloads?status=Completed");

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

    #region 下载任务 CRUD

    [Fact]
    public async Task CreateTask_WithValidUrl_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"dl_create_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.PostAsJsonAsync("/api/v1/downloads", new
            {
                url = "https://example.com/testfile.zip",
                name = "测试下载任务"
            });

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

    [Fact]
    public async Task GetTask_NonExistent_ShouldReturn404()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"dl_404_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync($"/api/v1/downloads/{Guid.NewGuid()}");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task DeleteTask_NonExistent_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"dl_del_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.DeleteAsync($"/api/v1/downloads/{Guid.NewGuid()}");

            // Assert — 端点对不存在的任务返回 400 BadRequest
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    #endregion
}
