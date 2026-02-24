// Nexus.Core/Services/DownloadService.cs
// 下载服务实现 - 支持数据库持久化

using System.Buffers;
using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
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
    private readonly IServiceScopeFactory _scopeFactory;
    
    // 内存中存储活跃下载任务的运行时状态（速度、取消令牌等）
    private static readonly ConcurrentDictionary<string, DownloadTaskRuntime> _runtimes = new();
    
    // 下载任务运行时状态（不持久化）
    private class DownloadTaskRuntime
    {
        public CancellationTokenSource? CancellationTokenSource { get; set; }
        public long CurrentSpeed { get; set; }
        public DateTime LastSpeedUpdate { get; set; } = DateTime.UtcNow;
        public long LastDownloadedSize { get; set; }
    }

    public DownloadService(
        ILogger<DownloadService> logger, 
        IHttpClientFactory httpClientFactory,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient("DownloadClient");
        _scopeFactory = scopeFactory;
    }

    /// <inheritdoc />
    public async Task<DownloadStatsDto> GetStatsAsync(string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var tasks = await repo.GetByOwnerAsync(userId);
        
        var stats = new DownloadStatsDto(
            ActiveDownloads: tasks.Count(t => t.Status == DownloadStatus.Downloading),
            CompletedDownloads: tasks.Count(t => t.Status == DownloadStatus.Completed),
            PausedDownloads: tasks.Count(t => t.Status == DownloadStatus.Paused),
            TotalDownloads: tasks.Count,
            TotalDownloadedBytes: tasks.Sum(t => t.DownloadedSize),
            CurrentSpeed: tasks
                .Where(t => t.Status == DownloadStatus.Downloading)
                .Sum(t => _runtimes.TryGetValue(t.Id, out var rt) ? rt.CurrentSpeed : 0)
        );
        
        return stats;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DownloadTaskDto>> GetTasksAsync(string userId, DownloadStatus? status = null)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var tasks = await repo.GetByOwnerAsync(userId, status);
        
        return tasks.Select(MapToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<DownloadTaskDto?> GetTaskAsync(string taskId, string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        return task != null ? MapToDto(task) : null;
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> CreateTaskAsync(CreateDownloadRequest request, string userId)
    {
        try
        {
            // SSRF 防护：验证 URL 安全性
            if (!IsUrlSafe(request.Url))
            {
                return new DownloadOperationResult(false, "不支持的 URL：仅允许 HTTP/HTTPS 外部地址");
            }

            // 解析下载类型
            var type = ParseDownloadType(request.Url);
            
            // 获取文件名（清理非法字符）
            var fileName = PathHelper.SanitizeFileName(request.FileName ?? GetFileNameFromUrl(request.Url));
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = $"download_{DateTime.UtcNow:yyyyMMddHHmmss}";
            }
            
            // 确定保存路径（路径遍历防护）
            var basePath = string.IsNullOrWhiteSpace(request.SavePath) || request.SavePath == "/" || request.SavePath == "\\"
                ? Path.Combine(PathHelper.StorageRoot, "users", userId, "Downloads")
                : Path.Combine(PathHelper.StorageRoot, request.SavePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            
            var savePath = Path.GetFullPath(Path.Combine(basePath, fileName));
            
            // 路径遍历防护：确保保存路径在 StorageRoot 内
            var normalizedRoot = Path.GetFullPath(PathHelper.StorageRoot);
            if (!savePath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return new DownloadOperationResult(false, "保存路径不合法：超出存储根目录范围");
            }
            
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
            
            // 保存到数据库
            using (var scope = _scopeFactory.CreateScope())
            {
                var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                await repo.AddAsync(task);
            }
            
            // 启动下载
            SafeFireAndForget.Observe(StartDownloadAsync(task.Id), _logger, $"StartDownload:{task.Id}");
            
            _logger.LogInformation("创建下载任务: {TaskId}, URL: {Url}, 保存路径: {SavePath}", task.Id, request.Url, savePath);
            
            return new DownloadOperationResult(true, "下载任务已创建", task.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建下载任务失败: {Url}", request.Url);
            return new DownloadOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> PauseTaskAsync(string taskId, string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        if (task == null)
        {
            return new DownloadOperationResult(false, "任务不存在");
        }
        
        if (task.Status != DownloadStatus.Downloading)
        {
            return new DownloadOperationResult(false, "任务未在下载中");
        }
        
        // 取消下载
        if (_runtimes.TryGetValue(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        
        task.Status = DownloadStatus.Paused;
        task.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateAsync(task);
        
        _logger.LogInformation("暂停下载任务: {TaskId}", taskId);
        
        return new DownloadOperationResult(true, "下载已暂停", taskId);
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> ResumeTaskAsync(string taskId, string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        if (task == null)
        {
            return new DownloadOperationResult(false, "任务不存在");
        }
        
        if (task.Status != DownloadStatus.Paused)
        {
            return new DownloadOperationResult(false, "任务未暂停");
        }
        
        // 重新启动下载
        SafeFireAndForget.Observe(StartDownloadAsync(taskId), _logger, $"ResumeDownload:{taskId}");
        
        _logger.LogInformation("恢复下载任务: {TaskId}", taskId);
        
        return new DownloadOperationResult(true, "下载已恢复", taskId);
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> CancelTaskAsync(string taskId, string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        if (task == null)
        {
            return new DownloadOperationResult(false, "任务不存在");
        }
        
        // 取消下载
        if (_runtimes.TryGetValue(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        
        task.Status = DownloadStatus.Cancelled;
        task.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateAsync(task);
        
        _logger.LogInformation("取消下载任务: {TaskId}", taskId);
        
        return new DownloadOperationResult(true, "下载已取消", taskId);
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> DeleteTaskAsync(string taskId, string userId, bool deleteFile = false)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        if (task == null)
        {
            return new DownloadOperationResult(false, "任务不存在");
        }
        
        // 取消下载
        if (_runtimes.TryRemove(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        
        // 删除文件
        if (deleteFile && File.Exists(task.SavePath))
        {
            try
            {
                File.Delete(task.SavePath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除下载文件失败: {Path}", task.SavePath);
            }
        }
        
        // 从数据库删除
        await repo.DeleteAsync(task);
        
        _logger.LogInformation("删除下载任务: {TaskId}", taskId);
        
        return new DownloadOperationResult(true, "任务已删除", taskId);
    }

    /// <inheritdoc />
    public async Task<DownloadOperationResult> RetryTaskAsync(string taskId, string userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
        
        var task = await repo.GetByIdAndOwnerAsync(taskId, userId);
        
        if (task == null)
        {
            return new DownloadOperationResult(false, "任务不存在");
        }
        
        if (task.Status != DownloadStatus.Failed)
        {
            return new DownloadOperationResult(false, "只能重试失败的任务");
        }
        
        task.ErrorMessage = null;
        await repo.UpdateAsync(task);
        
        // 重新启动下载
        SafeFireAndForget.Observe(StartDownloadAsync(taskId), _logger, $"RetryDownload:{taskId}");
        
        _logger.LogInformation("重试下载任务: {TaskId}", taskId);
        
        return new DownloadOperationResult(true, "正在重试下载", taskId);
    }


    /// <summary>
    /// 启动下载任务
    /// </summary>
    private async Task StartDownloadAsync(string taskId)
    {
        var runtime = new DownloadTaskRuntime
        {
            CancellationTokenSource = new CancellationTokenSource()
        };
        _runtimes[taskId] = runtime;
        var cancellationToken = runtime.CancellationTokenSource.Token;
        
        try
        {
            // 获取任务信息
            DownloadTask task;
            using (var scope = _scopeFactory.CreateScope())
            {
                var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                var fetchedTask = await repo.GetByIdAsync(taskId);
                
                if (fetchedTask == null)
                {
                    _logger.LogWarning("下载任务不存在: {TaskId}", taskId);
                    return;
                }
                
                task = fetchedTask;
                task.Status = DownloadStatus.Downloading;
                task.UpdatedAt = DateTime.UtcNow;
                await repo.UpdateAsync(task);
            }
            
            // 只支持 HTTP/HTTPS 下载
            if (task.Type == DownloadType.Http || task.Type == DownloadType.Https)
            {
                await DownloadHttpAsync(taskId, runtime, cancellationToken);
            }
            else
            {
                // BT/磁力链接需要额外的库支持
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                var btTask = await repo.GetByIdAsync(taskId);
                if (btTask != null)
                {
                    btTask.Status = DownloadStatus.Failed;
                    btTask.ErrorMessage = "暂不支持 BT/磁力链接下载";
                    await repo.UpdateAsync(btTask);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 用户取消，状态已在 Pause/Cancel 方法中设置
            _logger.LogInformation("下载任务被取消: {TaskId}", taskId);
        }
        catch (Exception ex)
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
            var task = await repo.GetByIdAsync(taskId);
            if (task != null)
            {
                task.Status = DownloadStatus.Failed;
                task.ErrorMessage = ex.Message;
                task.UpdatedAt = DateTime.UtcNow;
                await repo.UpdateAsync(task);
            }
            _logger.LogError(ex, "下载任务失败: {TaskId}", taskId);
        }
        finally
        {
            if (_runtimes.TryRemove(taskId, out var removed))
            {
                removed.CancellationTokenSource?.Dispose();
            }
        }
    }

    /// <summary>
    /// HTTP/HTTPS 下载
    /// </summary>
    private async Task DownloadHttpAsync(string taskId, DownloadTaskRuntime runtime, CancellationToken cancellationToken)
    {
        // 获取任务信息
        DownloadTask task;
        using (var scope = _scopeFactory.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
            task = await repo.GetByIdAsync(taskId) 
                ?? throw new InvalidOperationException("任务不存在");
        }
        
        // 尝试发送 HEAD 请求获取文件大小
        try
        {
            using var headRequest = new HttpRequestMessage(HttpMethod.Head, task.Url);
            using var headResponse = await _httpClient.SendAsync(headRequest, cancellationToken);
            
            if (headResponse.IsSuccessStatusCode && headResponse.Content.Headers.ContentLength.HasValue)
            {
                task.TotalSize = headResponse.Content.Headers.ContentLength.Value;
                _logger.LogInformation("HEAD 请求获取文件大小: {Size} bytes", task.TotalSize);
                
                // 更新数据库
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                var dbTask = await repo.GetByIdAsync(taskId);
                if (dbTask != null)
                {
                    dbTask.TotalSize = task.TotalSize;
                    await repo.UpdateAsync(dbTask);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "HEAD 请求失败，将在 GET 请求中获取文件大小");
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
            _logger.LogInformation("GET 请求获取文件大小: {Size} bytes", task.TotalSize);
        }
        
        // 下载文件
        var fileMode = task.DownloadedSize > 0 ? FileMode.Append : FileMode.Create;
        await using var fileStream = new FileStream(task.SavePath, fileMode, FileAccess.Write, FileShare.None, 81920, true);
        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        
        var buffer = ArrayPool<byte>.Shared.Rent(81920); // 80KB 缓冲区
        try
        {
            int bytesRead;
            var lastUpdate = DateTime.UtcNow;
            var lastBytes = task.DownloadedSize;
            var lastDbUpdate = DateTime.UtcNow;
            
            while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                task.DownloadedSize += bytesRead;
                
                // 每 500ms 更新一次速度
                var now = DateTime.UtcNow;
                var elapsed = (now - lastUpdate).TotalMilliseconds;
                if (elapsed >= 500)
                {
                    runtime.CurrentSpeed = (long)((task.DownloadedSize - lastBytes) / (elapsed / 1000.0));
                    lastUpdate = now;
                    lastBytes = task.DownloadedSize;
                }
                
                // 每 2 秒更新一次数据库（减少数据库压力）
                if ((now - lastDbUpdate).TotalSeconds >= 2)
                {
                    using var scope = _scopeFactory.CreateScope();
                    var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                    await repo.UpdateProgressAsync(taskId, task.DownloadedSize, task.TotalSize);
                    lastDbUpdate = now;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        
        // 下载完成
        using (var scope = _scopeFactory.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
            var dbTask = await repo.GetByIdAsync(taskId);
            if (dbTask != null)
            {
                dbTask.Status = DownloadStatus.Completed;
                dbTask.DownloadedSize = task.DownloadedSize;
                dbTask.TotalSize = task.TotalSize > 0 ? task.TotalSize : task.DownloadedSize;
                dbTask.CompletedAt = DateTime.UtcNow;
                dbTask.UpdatedAt = DateTime.UtcNow;
                await repo.UpdateAsync(dbTask);
            }
        }
        
        runtime.CurrentSpeed = 0;
        
        _logger.LogInformation("下载完成: {TaskId}, 文件: {Path}, 大小: {Size}", 
            taskId, task.SavePath, FormatBytes(task.DownloadedSize));
    }
    
    /// <summary>
    /// 格式化字节大小
    /// </summary>
    private static string FormatBytes(long bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    /// <summary>
    /// 验证 URL 是否安全（SSRF 防护）
    /// 仅允许 HTTP/HTTPS 协议，禁止内网/回环/链路本地地址
    /// </summary>
    private static bool IsUrlSafe(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        // 仅允许 HTTP/HTTPS 协议
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        // 禁止 IP 地址直接访问内网
        if (System.Net.IPAddress.TryParse(uri.Host, out var ip))
        {
            // 禁止回环地址 (127.x.x.x, ::1)
            if (System.Net.IPAddress.IsLoopback(ip))
                return false;

            var bytes = ip.GetAddressBytes();
            if (bytes.Length == 4)
            {
                // 禁止私有地址: 10.x.x.x, 172.16-31.x.x, 192.168.x.x
                if (bytes[0] == 10) return false;
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return false;
                if (bytes[0] == 192 && bytes[1] == 168) return false;
                // 禁止链路本地: 169.254.x.x（AWS/云元数据端点）
                if (bytes[0] == 169 && bytes[1] == 254) return false;
            }
        }

        // 禁止 localhost 变体
        var host = uri.Host.ToLowerInvariant();
        if (host == "localhost" || host.EndsWith(".local") || host.EndsWith(".internal"))
            return false;

        return true;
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
    private DownloadTaskDto MapToDto(DownloadTask task)
    {
        _runtimes.TryGetValue(task.Id, out var runtime);
        var currentSpeed = runtime?.CurrentSpeed ?? 0;
        
        TimeSpan? remainingTime = null;
        if (currentSpeed > 0 && task.TotalSize > task.DownloadedSize)
        {
            var remainingBytes = task.TotalSize - task.DownloadedSize;
            remainingTime = TimeSpan.FromSeconds(remainingBytes / currentSpeed);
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
            Speed: currentSpeed,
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
