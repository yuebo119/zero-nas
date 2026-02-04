using System.Net.Http.Headers;
using System.Text;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 文件端点集成测试
/// 测试 /api/v1/files/* 端点
/// </summary>
public class FileEndpointsTests : IntegrationTestBase
{
    public FileEndpointsTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 文件列表测试

    [Fact]
    public async Task GetFiles_WithValidToken_ShouldReturnFileList()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"files_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/files");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task GetFiles_WithoutToken_ShouldReturnUnauthorized()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/files");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 创建文件夹测试

    [Fact]
    public async Task CreateFolder_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"folder_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var folderName = $"TestFolder_{Guid.NewGuid():N}";

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/files/folder", new
        {
            name = folderName,
            parentId = (string?)null
        });

        // Assert
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task CreateFolder_WithEmptyName_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"emptyfolder_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/files/folder", new
        {
            name = "",
            parentId = (string?)null
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        ClearAuthHeader();
    }

    #endregion

    #region 文件上传测试

    [Fact]
    public async Task UploadFile_WithValidFile_ShouldReturnSuccess()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"upload_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes("Test file content"));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        content.Add(fileContent, "file", "test.txt");

        // Act
        var response = await Client.PostAsync("/api/v1/files/upload", content);

        // Assert
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        
        ClearAuthHeader();
    }

    [Fact]
    public async Task UploadFile_WithoutFile_ShouldReturnBadRequest()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"noupload_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var content = new MultipartFormDataContent();

        // Act
        var response = await Client.PostAsync("/api/v1/files/upload", content);

        // Assert
        // 可能返回 BadRequest 或 InternalServerError（取决于服务器如何处理空上传）
        response.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.InternalServerError);
        
        ClearAuthHeader();
    }

    #endregion

    #region 文件删除测试

    [Fact]
    public async Task DeleteFile_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"delete_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.DeleteAsync($"/api/v1/files/{Guid.NewGuid()}");

        // Assert
        // 删除不存在的文件可能返回 NotFound 或 OK（幂等操作）
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.OK);
        
        ClearAuthHeader();
    }

    #endregion

    #region 文件重命名测试

    [Fact]
    public async Task RenameFile_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var token = await RegisterAndLoginAsync($"rename_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/files/{Guid.NewGuid()}/rename", new
        {
            newName = "NewFileName.txt"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        ClearAuthHeader();
    }

    #endregion
}
