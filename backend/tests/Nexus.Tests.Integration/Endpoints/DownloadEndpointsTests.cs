using Nexus.Core.Helpers;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 下载管理端点集成测试
/// 测试 /api/v1/downloads/* 端点
/// </summary>
public class DownloadEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{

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

    /// <summary>
    /// 保存路径必须落在存储根目录内。
    /// 缺陷背景：原校验用 StartsWith(根) 比较，没有带分隔符，
    /// savePath="../NexusStorageEvil" 会归一化成与根同前缀的兄弟目录并通过校验，
    /// 文件被写到存储根目录之外（实测 savePath=C:\Users\&lt;user&gt;\NexusStorageEvil\x.txt）。
    /// </summary>
    [Fact]
    public async Task CreateTask_WithSiblingPrefixSavePath_ShouldBeRejected()
    {
        var token = await RegisterAndLoginAsync($"dl_trav_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            var rootName = Path.GetFileName(
                PathHelper.StorageRoot.TrimEnd(Path.DirectorySeparatorChar));
            var escapeTo = $"../{rootName}Evil";

            var response = await Client.PostAsJsonAsync("/api/v1/downloads", new
            {
                url = "https://example.com/testfile.zip",
                fileName = "escape.txt",
                savePath = escapeTo
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOptions);
            result!.Success.Should().BeFalse();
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
