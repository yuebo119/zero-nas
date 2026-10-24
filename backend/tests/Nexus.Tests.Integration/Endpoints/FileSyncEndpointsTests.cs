using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Nexus.Core.DTOs;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 文件同步差量语义回归：
/// 未变化/范围外记录必须保留原 ID（分享、相册、权限不断），
/// 非递归同步不得把子目录里的记录当作“物理缺失”删掉。
/// </summary>
public class FileSyncEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private async Task<FileItemDto> UploadAsync(string fileName, string content, string? folderId = null)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", fileName);
        if (folderId != null)
        {
            form.Add(new StringContent(folderId), "folderId");
        }

        var response = await Client.PostAsync("/api/v1/files/upload", form);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<FileItemDto>>(JsonOptions);
        return payload!.Data!;
    }

    private async Task<Dictionary<string, FileItemDto>> ListAsync(string? folderId = null)
    {
        var url = "/api/v1/files?pageSize=100" + (folderId != null ? $"&folderId={Uri.EscapeDataString(folderId)}" : "");
        var response = await Client.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<FileListResponse>>(JsonOptions);
        return payload!.Data!.Items.ToDictionary(f => f.Name, StringComparer.Ordinal);
    }

    private async Task<SyncStatusResponse> RunSyncAsync(object request)
    {
        var start = await Client.PostAsJsonAsync("/api/v1/files/sync", request);
        start.StatusCode.Should().Be(HttpStatusCode.OK);
        var started = await start.Content.ReadFromJsonAsync<ApiResponse<SyncStartResponse>>(JsonOptions);
        var taskId = started!.Data!.TaskId;

        for (var i = 0; i < 50; i++)
        {
            var statusResponse = await Client.GetAsync($"/api/v1/files/sync/status/{taskId}");
            statusResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var status = await statusResponse.Content.ReadFromJsonAsync<ApiResponse<SyncStatusResponse>>(JsonOptions);
            var data = status!.Data!;
            if (data.Status == "completed")
            {
                return data;
            }

            data.Status.Should().NotBe("failed", $"同步失败: {string.Join("; ", data.Errors ?? [])}");
            await Task.Delay(100);
        }

        throw new TimeoutException("同步任务未在 5 秒内完成");
    }

    [Fact]
    public async Task Sync_ShouldNotDeleteRecycledRecords()
    {
        // 回收站行的物理文件已被移走，同步若把它当“物理缺失”会级联删除
        // 记录与分享/相册/AI 关联，用户在应用内再也无法恢复。
        var token = await RegisterAndLoginAsync($"sync-recycle_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var file = await UploadAsync("recycle-me.txt", "will-be-deleted");

        var delete = await Client.DeleteAsync($"/api/v1/files/{file.Id}");
        delete.StatusCode.Should().Be(HttpStatusCode.OK, "默认删除应入回收站");

        await RunSyncAsync(new { directoryPath = "", recursive = true });

        var recycledResponse = await Client.GetAsync("/api/v1/files/recycled?pageSize=100");
        recycledResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = System.Text.Json.JsonDocument.Parse(await recycledResponse.Content.ReadAsStringAsync());
        var recycledIds = doc.RootElement.GetProperty("data").GetProperty("items")
            .EnumerateArray()
            .Select(i => i.GetProperty("id").GetString())
            .ToList();

        recycledIds.Should().Contain(file.Id, "同步不能删除回收站里的记录");

        ClearAuthHeader();
    }

    [Fact]
    public async Task Sync_ShouldKeepRecordsOfHiddenDirectories()
    {
        if (!OperatingSystem.IsWindows())
        {
            return; // 隐藏属性语义仅在 Windows 上可稳定构造
        }

        var token = await RegisterAndLoginAsync($"sync-hidden_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var me = await Client.GetAsync("/api/v1/users/me");
        using var meDoc = System.Text.Json.JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        var userId = meDoc.RootElement.GetProperty("data").GetProperty("id").GetString()!;

        var createFolder = await Client.PostAsJsonAsync(
            "/api/v1/files/folder", new { name = "hidden-dir", parentId = (string?)null });
        createFolder.StatusCode.Should().Be(HttpStatusCode.OK);
        var folderPayload = await createFolder.Content.ReadFromJsonAsync<ApiResponse<FileItemDto>>(JsonOptions);
        var folderId = folderPayload!.Data!.Id;

        var inner = await UploadAsync("inside.txt", "inner", folderId);

        var physicalDir = Path.Combine(
            Nexus.Core.Helpers.PathHelper.ResolveUserRoot(null, userId), "hidden-dir");
        Directory.Exists(physicalDir).Should().BeTrue();
        File.SetAttributes(physicalDir, File.GetAttributes(physicalDir) | FileAttributes.Hidden);

        try
        {
            await RunSyncAsync(new { directoryPath = "", recursive = true });

            var rootAfter = await ListAsync();
            rootAfter.Should().ContainKey("hidden-dir", "隐藏目录的记录不能被同步删除");

            var innerAfter = await ListAsync(folderId);
            innerAfter.Should().ContainKey("inside.txt");
            innerAfter["inside.txt"].Id.Should().Be(inner.Id, "隐藏目录下的记录同样要保留");
        }
        finally
        {
            File.SetAttributes(physicalDir, File.GetAttributes(physicalDir) & ~FileAttributes.Hidden);
        }

        ClearAuthHeader();
    }

    [Fact]
    public async Task Sync_ShouldPreserveExistingIds_AndNotTouchNestedRecordsOnNonRecursive()
    {
        var token = await RegisterAndLoginAsync($"sync_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var rootFile = await UploadAsync("keep-root.txt", "root");
        var folder = await UploadAsync("folder-sub", "ignored"); // 占位，随后用作文件夹名
        _ = folder;

        var createFolder = await Client.PostAsJsonAsync("/api/v1/files/folder", new { name = "sub", parentId = (string?)null });
        createFolder.StatusCode.Should().Be(HttpStatusCode.OK);
        var folderResult = await createFolder.Content.ReadFromJsonAsync<ApiResponse<FileItemDto>>(JsonOptions);
        var subId = folderResult!.Data!.Id;

        var nestedFile = await UploadAsync("nested.txt", "nested", subId);

        // 非递归同步根目录：只扫描根层（keep-root.txt、sub 目录），不得删除 sub 里的 nested.txt
        var rootSync = await RunSyncAsync(new { directoryPath = "", recursive = false });

        var rootAfter = await ListAsync();
        rootAfter.Should().ContainKey("keep-root.txt");
        rootAfter["keep-root.txt"].Id.Should().Be(rootFile.Id, "未变化记录必须保留原 ID");
        rootAfter.Should().ContainKey("sub");

        var nestedAfter = await ListAsync(subId);
        nestedAfter.Should().ContainKey("nested.txt",
            $"非递归同步不能把子目录记录当物理缺失删除（added={rootSync.AddedFiles}, removed={rootSync.RemovedFiles}, updated={rootSync.UpdatedFiles}, errors={string.Join(";", rootSync.Errors ?? [])}）");
        nestedAfter["nested.txt"].Id.Should().Be(nestedFile.Id,
            "非递归同步不能把子目录记录当物理缺失删除");

        // 递归同步子目录：仍应保留 ID
        await RunSyncAsync(new { directoryPath = "sub", recursive = true });
        var nestedAfterRecursive = await ListAsync(subId);
        nestedAfterRecursive["nested.txt"].Id.Should().Be(nestedFile.Id, "差量同步应保留文件 ID");

        ClearAuthHeader();
    }
}