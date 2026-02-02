// Nexus.Core/Services/DownloadService.cs
// 下载服务实现

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 下载服务实现
/// </summary>
public class DownloadService : IDownloadService
{
    private readonly ILogger<DownloadService> _logger;
    private readonly HttpClient _httpClient;
    
    // 内存中存储下载任务（生产环境应使用数据库）
    private static readonly ConcurrentDictionary<string, DownloadTaskState> _tasks = new();
    
    // 下载任务状态
    private class DownloadTaskState
    {
        public DownloadTask Task { get; set; } = null!;
        public CancellationTokenSource? CancellationTokenSource { get; set; }
        public long CurrentSpeed { get; set; }
        public DateTime LastSpeedUpdate { get; set; } = DateTime.UtcNow;
        public long LastDownloadedSize { get; set; }
    }

    public DownloadService(ILogger<DownloadService> logger, IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient("DownloadClient");
        _httpClient.Timeout = TimeSpan.FromHours(24); // 长时间下载
    }

    /// <inheritdoc />
    public Task<DownloadStatsDto> GetStatsAsync(string userId)
    {
        var userTasks = _tasks.Values
            .Where(t => t.Task.OwnerId == userId)
            .ToList();
        
        var stats = new DownloadStatsDto(
            ActiveDownloads: userTasks.Count(t => t.Task.Status == DownloadStatus.Downloading),
            CompletedDownloads: userTasks.Count(t => t.Task.Status == DownloadStatus.Completed),
            PausedDownloads: userTasks.Count(t => t.Task.Status == DownloadStatus.Paused),
            TotalDownloads: userTasks.Count,
            TotalDownloadedBytes: userTasks.Sum(t => t.Task.DownloadedSize),
            CurrentSpeed: userTasks.Where(t => t.Task.Status == DownloadStatus.Downloading).Sum(t => t.CurrentSpeed)
        );
        
        return Task.FromResult(stats);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<DownloadTaskDto>> GetTasksAsync(string userId, DownloadStatus? status = null)
    {
        var tasks = _tasks.Values
            .Where(t => t.Task.OwnerId == userId)
            .Where(t => status == null || t.Task.Status == status)
            .OrderByDescending(t => t.Task.CreatedAt)
            .Select(MapToDto)
            .ToList();
        
        return Task.FromResult<IReadOnlyList<DownloadTaskDto>>(tasks);
    }

    /// <inheritdoc />
    public Task<DownloadTaskDto?> GetTaskAsync(string taskId, string userId)
    {
        if (_tasks.TryGetValue(taskId, out var state) && state.Task.OwnerId == userId)
        {
            return Task.FromResult<DownloadTaskDto?>(MapToDto(state));
        }
        return Task.FromResult<DownloadTaskDto?>(null);
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> CreateTaskAsync(CreateDownloadRequest request, string userId)
    {
        try
        {
            // 解析下载类型
            var type = ParseDownloadType(request.Url);
            
            // 获取文件名
            var fileName = request.FileName ?? GetFileNameFromUrl(request.Url);
            
            // 确定保存路径
            var savePath = request.SavePath ?? Path.Combine(
                PathHelper.StorageRoot, "users", userId, "Downloads", fileName);
            
            // 确保目录存在
            var directory = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            
            // 创建任务
            var task = new DownloadTask
            {
                Name = fileName,
                Url = request.Url,
                Type = type,
                Status = DownloadStatus.Pending,
                SavePath = savePath,
                OwnerId = userId
            };
            
            var state = new DownloadTaskState { Task = task };
            _tasks[task.Id] = state;
            
            // 启动下载
            _ = StartDownloadAsync(state);
            
            _logger.LogInformation("创建下载任务: {TaskId}, URL: {Url}", task.Id, request.Url);
            
            return new DownloadOperationResult(true, "下载任务已创建", task.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建下载任务失败: {Url}", request.Url);
            return new DownloadOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public Task<DownloadOperationResult> PauseTaskAsync(string taskId, string userId)
    {
        if (!_tasks.TryGetValue(taskId, out var state) || state.Task.OwnerId != userId)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务不存在"));
        }
        
        if (state.Task.Status != DownloadStatus.Downloading)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务未在下载中"));
        }
        
        state.CancellationTokenSource?.Cancel();
        state.Task.Status = DownloadStatus.Paused;
        state.Task.UpdatedAt = DateTime.UtcNow;
        
        _logger.LogInformation("暂停下载任务: {TaskId}", taskId);
        
        return Task.FromResult(new DownloadOperationResult(true, "下载已暂停", taskId));
    }

    /// <inheritdoc />
    public Task<DownloadOperationResult> ResumeTaskAsync(string taskId, string userId)
    {
        if (!_tasks.TryGetValue(taskId, out var state) || state.Task.OwnerId != userId)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务不存在"));
        }
        
        if (state.Task.Status != DownloadStatus.Paused)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务未暂停"));
        }
        
        // 重新启动下载
        _ = StartDownloadAsync(state);
        
        _logger.LogInformation("恢复下载任务: {TaskId}", taskId);
        
        return Task.FromResult(new DownloadOperationResult(true, "下载已恢复", taskId));
    }

    /// <inheritdoc />
    public Task<DownloadOperationResult> CancelTaskAsync(string taskId, string userId)
    {
        if (!_tasks.TryGetValue(taskId, out var state) || state.Task.OwnerId != userId)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务不存在"));
        }
        
        state.CancellationTokenSource?.Cancel();
        state.Task.Status = DownloadStatus.Cancelled;
        state.Task.UpdatedAt = DateTime.UtcNow;
        
        _logger.LogInformation("取消下载任务: {TaskId}", taskId);
        
        return Task.FromResult(new DownloadOperationResult(true, "下载已取消", taskId));
    }

    /// <inheritdoc />
    public Task<DownloadOperationResult> DeleteTaskAsync(string taskId, string userId, bool deleteFile = false)
    {
        if (!_tasks.TryRemove(taskId, out var state) || state.Task.OwnerId != userId)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务不存在"));
        }
        
        state.CancellationTokenSource?.Cancel();
        
        if (deleteFile && File.Exists(state.Task.SavePath))
        {
            try
            {
                File.Delete(state.Task.SavePath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除下载文件失败: {Path}", state.Task.SavePath);
            }
        }
        
        _logger.LogInformation("删除下载任务: {TaskId}", taskId);
        
        return Task.FromResult(new DownloadOperationResult(true, "任务已删除", taskId));
    }

    /// <inheritdoc />
    public Task<DownloadOperationResult> RetryTaskAsync(string taskId, string userId)
    {
        if (!_tasks.TryGetValue(taskId, out var state) || state.Task.OwnerId != userId)
        {
            return Task.FromResult(new DownloadOperationResult(false, "任务不存在"));
        }
        
        if (state.Task.Status != DownloadStatus.Failed)
        {
            return Task.FromResult(new DownloadOperationResult(false, "只能重试失败的任务"));
        }
        
        state.Task.ErrorMessage = null;
        _ = StartDownloadAsync(state);
        
        _logger.LogInformation("重试下载任务: {TaskId}", taskId);
        
        return Task.FromResult(new DownloadOperationResult(true, "正在重试下载", taskId));
    }


    /// <summary>
    /// 启动下载任务
    /// </summary>
    private async Task StartDownloadAsync(DownloadTaskState state)
    {
        var task = state.Task;
        state.CancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = state.CancellationTokenSource.Token;
        
        try
        {
            task.Status = DownloadStatus.Downloading;
            task.UpdatedAt = DateTime.UtcNow;
            
            // 只支持 HTTP/HTTPS 下载
            if (task.Type == DownloadType.Http || task.Type == DownloadType.Https)
            {
                await DownloadHttpAsync(state, cancellationToken);
            }
            else
            {
                // BT/磁力链接需要额外的库支持
                task.Status = DownloadStatus.Failed;
                task.ErrorMessage = "暂不支持 BT/磁力链接下载";
            }
        }
        catch (OperationCanceledException)
        {
            // 用户取消，状态已在 Pause/Cancel 方法中设置
            _logger.LogInformation("下载任务被取消: {TaskId}", task.Id);
        }
        catch (Exception ex)
        {
            task.Status = DownloadStatus.Failed;
            task.ErrorMessage = ex.Message;
            task.UpdatedAt = DateTime.UtcNow;
            _logger.LogError(ex, "下载任务失败: {TaskId}", task.Id);
        }
    }

    /// <summary>
    /// HTTP/HTTPS 下载
    /// </summary>
    private async Task DownloadHttpAsync(DownloadTaskState state, CancellationToken cancellationToken)
    {
        var task = state.Task;
        
        // 发送 HEAD 请求获取文件大小
        using var headRequest = new HttpRequestMessage(HttpMethod.Head, task.Url);
        using var headResponse = await _httpClient.SendAsync(headRequest, cancellationToken);
        
        if (headResponse.Content.Headers.ContentLength.HasValue)
        {
            task.TotalSize = headResponse.Content.Headers.ContentLength.Value;
        }
        
        // 支持断点续传
        using var request = new HttpRequestMessage(HttpMethod.Get, task.Url);
        if (task.DownloadedSize > 0 && File.Exists(task.SavePath))
        {
            request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(task.DownloadedSize, null);
        }
        
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        // 如果服务器不支持断点续传，重新开始
        if (response.StatusCode != System.Net.HttpStatusCode.PartialContent && task.DownloadedSize > 0)
        {
            task.DownloadedSize = 0;
        }
        
        // 更新总大小
        if (task.TotalSize == 0 && response.Content.Headers.ContentLength.HasValue)
        {
            task.TotalSize = response.Content.Headers.ContentLength.Value + task.DownloadedSize;
        }
        
        // 下载文件
        var fileMode = task.DownloadedSize > 0 ? FileMode.Append : FileMode.Create;
        await using var fileStream = new FileStream(task.SavePath, fileMode, FileAccess.Write, FileShare.None, 81920, true);
        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        
        var buffer = new byte[81920]; // 80KB 缓冲区
        int bytesRead;
        var lastUpdate = DateTime.UtcNow;
        var lastBytes = task.DownloadedSize;
        
        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            task.DownloadedSize += bytesRead;
            
            // 每秒更新一次速度
            var now = DateTime.UtcNow;
            if ((now - lastUpdate).TotalSeconds >= 1)
            {
                state.CurrentSpeed = (long)((task.DownloadedSize - lastBytes) / (now - lastUpdate).TotalSeconds);
                lastUpdate = now;
                lastBytes = task.DownloadedSize;
                task.UpdatedAt = now;
            }
        }
        
        // 下载完成
        task.Status = DownloadStatus.Completed;
        task.CompletedAt = DateTime.UtcNow;
        task.UpdatedAt = DateTime.UtcNow;
        state.CurrentSpeed = 0;
        
        _logger.LogInformation("下载完成: {TaskId}, 文件: {Path}", task.Id, task.SavePath);
    }

    /// <summary>
    /// 解析下载类型
    /// </summary>
    private static DownloadType ParseDownloadType(string url)
    {
        if (url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            return DownloadType.Magnet;
        
        if (url.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
            return DownloadType.Torrent;
        
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return DownloadType.Https;
        
        return DownloadType.Http;
    }

    /// <summary>
    /// 从 URL 获取文件名
    /// </summary>
    private static string GetFileNameFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            var fileName = Path.GetFileName(uri.LocalPath);
            
            if (string.IsNullOrEmpty(fileName))
            {
                fileName = $"download_{DateTime.Now:yyyyMMddHHmmss}";
            }
            
            return fileName;
        }
        catch
        {
            return $"download_{DateTime.Now:yyyyMMddHHmmss}";
        }
    }

    /// <summary>
    /// 映射到 DTO
    /// </summary>
    private static DownloadTaskDto MapToDto(DownloadTaskState state)
    {
        var task = state.Task;
        
        TimeSpan? remainingTime = null;
        if (state.CurrentSpeed > 0 && task.TotalSize > task.DownloadedSize)
        {
            var remainingBytes = task.TotalSize - task.DownloadedSize;
            remainingTime = TimeSpan.FromSeconds(remainingBytes / state.CurrentSpeed);
        }
        
        return new DownloadTaskDto(
            Id: task.Id,
            Name: task.Name,
            Url: task.Url,
            Type: task.Type,
            Status: task.Status,
            TotalSize: task.TotalSize,
            DownloadedSize: task.DownloadedSize,
            Progress: task.Progress,
            Speed: state.CurrentSpeed,
            RemainingTime: remainingTime,
            SavePath: task.SavePath,
            CreatedAt: task.CreatedAt,
            CompletedAt: task.CompletedAt,
            ErrorMessage: task.ErrorMessage,
            Seeds: task.Seeds,
            Peers: task.Peers,
            Ratio: task.Ratio
        );
    }
}
