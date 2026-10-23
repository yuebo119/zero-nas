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