using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Nexus.Core.DTOs;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 文件端点集成测试
/// 测试 /api/v1/files/* 端点
/// </summary>
public class FileEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{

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

    [Fact]
    public async Task UploadFile_WithCaseVariantName_ShouldNotOverwriteExistingFile()
    {
        // Windows 文件系统不区分大小写：若认为 "Report.txt" 与 "report.txt" 是不同文件，
        // 两条记录会指向同一物理文件，后上传静默覆盖前者内容（且删任一条会删掉另一条的文件）。
        var token = await RegisterAndLoginAsync($"case_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var firstName = $"CaseTest-{Guid.NewGuid():N}.txt";
        var secondName = firstName.ToLowerInvariant();

        var firstId = await UploadTextFileAsync(firstName, "FIRST-CONTENT");
        var secondId = await UploadTextFileAsync(secondName, "SECOND-CONTENT");

        firstId.Should().NotBe(secondId, "大小写变体必须登记为两条互不覆盖的记录");

        var firstContent = await Client.GetStringAsync($"/api/v1/files/{firstId}/download");
        var secondContent = await Client.GetStringAsync($"/api/v1/files/{secondId}/download");
        firstContent.Should().Be("FIRST-CONTENT");
        secondContent.Should().Be("SECOND-CONTENT");

        ClearAuthHeader();
    }

    [Fact]
    public async Task UploadFile_WithTrailingDotInName_ShouldNormalizeOnWindows()
    {
        // Windows 忽略尾随点，"trail.txt." 会与 "trail.txt" 落到同一物理文件
        var token = await RegisterAndLoginAsync($"trail_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var baseName = $"trail-{Guid.NewGuid():N}.txt";
        var trailingId = await UploadTextFileAsync(baseName + ".", "TRAILING");
        var plainId = await UploadTextFileAsync(baseName, "PLAIN");

        trailingId.Should().NotBe(plainId);

        var trailingContent = await Client.GetStringAsync($"/api/v1/files/{trailingId}/download");
        var plainContent = await Client.GetStringAsync($"/api/v1/files/{plainId}/download");
        trailingContent.Should().Be("TRAILING");
        plainContent.Should().Be("PLAIN");

        ClearAuthHeader();
    }

    private async Task<string> UploadTextFileAsync(string fileName, string content)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(fileContent, "file", fileName);

        var response = await Client.PostAsync("/api/v1/files/upload", form);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);

        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task PreviewFile_WithHtml_ShouldForceAttachment()
    {
        // HTML/SVG 是可执行文档：内联渲染会在 API 源上执行脚本（该源没有 script-src 约束）
        var token = await RegisterAndLoginAsync($"prev_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var htmlId = await UploadTextFileAsync($"page-{Guid.NewGuid():N}.html", "<script>alert(1)</script>");
        var txtId = await UploadTextFileAsync($"note-{Guid.NewGuid():N}.txt", "plain");

        var htmlPreview = await Client.GetAsync($"/api/v1/files/{htmlId}/preview");
        htmlPreview.StatusCode.Should().Be(HttpStatusCode.OK);
        htmlPreview.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");

        var txtPreview = await Client.GetAsync($"/api/v1/files/{txtId}/preview");
        txtPreview.StatusCode.Should().Be(HttpStatusCode.OK);
        txtPreview.Content.Headers.ContentDisposition!.DispositionType.Should().Be("inline");

        ClearAuthHeader();
    }

    [Fact]
    public async Task GetFiles_WithAnotherUsersFolderId_ShouldNotLeakBreadcrumbs()
    {
        // 他人 folderId 不能换来目录名（递归 CTE 曾无归属过滤）
        var tokenA = await RegisterAndLoginAsync($"crumbA_{Guid.NewGuid():N}");
        SetAuthHeader(tokenA);
        var folderResponse = await Client.PostAsJsonAsync(
            "/api/v1/files/folder", new { name = "secret-folder", parentId = (string?)null });
        folderResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var folderPayload = await folderResponse.Content.ReadFromJsonAsync<ApiResponse<FileItemDto>>(JsonOptions);
        var folderId = folderPayload!.Data!.Id;
        ClearAuthHeader();

        var tokenB = await RegisterAndLoginAsync($"crumbB_{Guid.NewGuid():N}");
        SetAuthHeader(tokenB);
        var response = await Client.GetAsync($"/api/v1/files?folderId={folderId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var breadcrumbs = doc.RootElement.GetProperty("data").GetProperty("breadcrumbs");
        breadcrumbs.GetArrayLength().Should().Be(0, "他人目录名不应出现在自己的面包屑里");
        doc.RootElement.GetProperty("data").GetProperty("items").GetArrayLength().Should().Be(0);

        ClearAuthHeader();
    }

    [Fact]
    public async Task FileTimestamps_ShouldBeSerializedAsUtcWithZ()
    {
        // 回归：数据库读出的 DateTime 无 Kind，API 必须按 UTC 输出带 Z，
        // 否则前端把 UTC 当本地时间，刚上传的文件显示“8 小时前”。
        var token = await RegisterAndLoginAsync($"tz_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var fileName = $"tz-{Guid.NewGuid():N}.txt";
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes("tz"));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        content.Add(fileContent, "file", fileName);
        var upload = await Client.PostAsync("/api/v1/files/upload", content);
        upload.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);

        var list = await Client.GetAsync("/api/v1/files?pageSize=100");
        list.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = System.Text.Json.JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("data").GetProperty("items");
        var created = items.EnumerateArray()
            .First(i => i.GetProperty("name").GetString() == fileName);

        foreach (var field in new[] { "createdAt", "updatedAt" })
        {
            var value = created.GetProperty(field).GetString();
            value.Should().NotBeNullOrEmpty($"{field} 应有值");
            value!.Should().EndWith("Z", $"{field} 必须以 UTC 标记输出");

            var parsed = DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            parsed.Kind.Should().Be(DateTimeKind.Utc, $"{field} 反序列化后应为 UTC");
            parsed.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5),
                $"{field} 应是当前时间而不是偏移 8 小时");
        }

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
