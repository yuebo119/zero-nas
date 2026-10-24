using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 存储清理端点的数据安全回归。
/// 背景（2026-10-24 审计 P2）：tempFilePaths 只校验“在用户根内”，不查文件记录、
/// 不入回收站，直接 File.Delete——用户可以把自己某个有记录的活跃文件永久删掉，
/// 留下悬空记录（列表可见、下载 404）。
/// </summary>
public class StorageCleanupTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private sealed record CleanupPayload(
        bool CleanTempFiles,
        bool CleanDuplicateFiles,
        string[] TempFilePaths);

    private async Task<string> GetUserIdAsync()
    {
        var me = await Client.GetAsync("/api/v1/users/me");
        using var doc = System.Text.Json.JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetString()!;
    }

    private async Task<(string Id, string PhysicalPath)> UploadAsync(string fileName, string content)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", fileName);

        var response = await Client.PostAsync("/api/v1/files/upload", form);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<FileItemDto>>(JsonOptions);

        var userId = await GetUserIdAsync();
        var physical = Path.Combine(PathHelper.ResolveUserRoot(null, userId), fileName);
        return (payload!.Data!.Id, physical);
    }

    [Fact]
    public async Task Cleanup_WithPathOfActiveFileRecord_ShouldSkipAndKeepFile()
    {
        var token = await RegisterAndLoginAsync($"clean_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var (fileId, physicalPath) = await UploadAsync($"keep-me-{Guid.NewGuid():N}.txt", "payload");
        File.Exists(physicalPath).Should().BeTrue("上传后物理文件应在用户根内");

        var response = await Client.PostAsJsonAsync("/api/v1/storage/cleanup", new CleanupPayload(
            CleanTempFiles: true,
            CleanDuplicateFiles: false,
            TempFilePaths: [physicalPath]
        ));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        File.Exists(physicalPath).Should().BeTrue("有活跃记录的路径不能被清理端点永久删除");
        (await Client.GetAsync($"/api/v1/files/{fileId}/download")).StatusCode.Should().Be(HttpStatusCode.OK);

        ClearAuthHeader();
    }

    [Fact]
    public async Task Cleanup_WithStrayFileInUserRoot_ShouldDelete()
    {
        var token = await RegisterAndLoginAsync($"stray_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var userId = await GetUserIdAsync();
        var strayPath = Path.Combine(PathHelper.ResolveUserRoot(null, userId), "stray.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(strayPath)!);
        await File.WriteAllTextAsync(strayPath, "leftover");

        var response = await Client.PostAsJsonAsync("/api/v1/storage/cleanup", new CleanupPayload(
            CleanTempFiles: true,
            CleanDuplicateFiles: false,
            TempFilePaths: [strayPath]
        ));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        File.Exists(strayPath).Should().BeFalse("无记录的残留文件仍应被清理");

        ClearAuthHeader();
    }
}