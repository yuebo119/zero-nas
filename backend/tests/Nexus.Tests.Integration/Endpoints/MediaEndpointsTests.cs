using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 媒体端点集成测试
/// 测试 /api/v1/media/* 端点
/// </summary>
public class MediaEndpointsTests : IntegrationTestBase
{
    public MediaEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 认证测试

    [Fact]
    public async Task GetPhotos_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/media/photos");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetVideos_WithoutAuth_ShouldReturn401()
    {
        ClearAuthHeader();
        var response = await Client.GetAsync("/api/v1/media/videos");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 照片列表测试

    [Fact]
    public async Task GetPhotos_Authenticated_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"media_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/media/photos?page=1&pageSize=10");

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

    #region 视频列表测试

    [Fact]
    public async Task GetVideos_Authenticated_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"media_vid_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/media/videos?page=1&pageSize=10");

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

    #region 相册测试

    [Fact]
    public async Task GetAlbums_Authenticated_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"album_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/media/albums");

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
    public async Task CreateAlbum_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"album_create_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.PostAsJsonAsync("/api/v1/media/albums", new
            {
                name = "测试相册",
                photoIds = Array.Empty<string>()
            });

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Created);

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

    #region 媒体目录测试

    [Fact]
    public async Task GetMediaDirectories_Authenticated_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"mediadir_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        try
        {
            // Act
            var response = await Client.GetAsync("/api/v1/media/directories");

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
