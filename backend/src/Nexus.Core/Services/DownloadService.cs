// Nexus.Core/Services/DownloadService.cs
// 下载服务实现 - 支持数据库持久化

using System.Buffers;
using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 下载服务实现
/// </summary>
public class DownloadService(
    ILogger<DownloadService> logger,
    IHttpClientFactory httpClientFactory,
    IServiceScopeFactory scopeFactory) : IDownloadService
{
    private readonly ILogger<DownloadService> _logger = logger;
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("DownloadClient");
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    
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
    public async Task<PagedResult<DownloadTaskDto>> GetTasksAsync(string userId, DownloadStatus? status = null, int page = 1, int pageSize = 20)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();

        var (tasks, total) = await repo.GetByOwnerPagedAsync(userId, status, page, pageSize);
        var items = tasks.Select(MapToDto);
        return new PagedResult<DownloadTaskDto>(items, PaginationDto.Create(page, pageSize, total));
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
            // SSRF 防护：验证 URL 安全性（含 DNS 解析，防域名指向内网）
            if (!await IsUrlSafeAsync(request.Url, CancellationToken.None))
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
            
            // 确定保存路径（路径遍历防护）。
            // 保存根是调用者自己的 users/{userId}（配置根优先），与文件管理同一物理布局。
            using var settingsScope = _scopeFactory.CreateScope();
            var settingsService = settingsScope.ServiceProvider
                .GetRequiredService<Nexus.Core.Interfaces.ISettingsService>();
            var rootConfig = await settingsService.GetRootDirectoryAsync();
            var userRoot = PathHelper.ResolveUserRoot(rootConfig.Path, userId);
            var basePath = string.IsNullOrWhiteSpace(request.SavePath) || request.SavePath == "/" || request.SavePath == "\\"
                ? Path.Combine(userRoot, "Downloads")
                : Path.Combine(userRoot, request.SavePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            
            var savePath = Path.GetFullPath(Path.Combine(basePath, fileName));
            
            // 按「根 + 分隔符」比较；绝对路径的 SavePath 会在 Path.Combine 时覆盖根，
            // 随后被这里拒绝。
            if (!PathHelper.IsWithinRoot(savePath, userRoot))
            {
                return new DownloadOperationResult(false, "保存路径不合法：超出用户存储目录范围");
            }
            
            // 确保目录存在
            var directory = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // 同名防覆盖：物理文件或活跃记录任一存在就追加序号。
            // 只看 DB 记录不够：上次失败留下的半截文件、WebDAV 放入但未同步的内容
            // 都没有记录，FileMode.Create 同样会静默截断。
            using (var nameScope = _scopeFactory.CreateScope())
            {
                var fileRepository = nameScope.ServiceProvider
                    .GetRequiredService<Nexus.Core.Interfaces.IFileRepository>();
                var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(
                    savePath,
                    (candidate, token) => fileRepository.ExistsByPhysicalPathAsync(candidate, userId, token),
                    CancellationToken.None);
                if (!string.Equals(resolved, savePath, StringComparison.Ordinal))
                {
                    _logger.LogInformation("下载目标已存在，改用: {Path}", resolved);
                    savePath = resolved;
                }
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
        
        // 取消后等待后台循环退出，再按实际文件长度持久化进度，避免恢复时重复追加。
        if (_runtimes.TryGetValue(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        await WaitForDownloadStopAsync(taskId);
        task.DownloadedSize = GetDownloadedLength(task);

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
        
        if (_runtimes.TryGetValue(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        await WaitForDownloadStopAsync(taskId);
        task.DownloadedSize = GetDownloadedLength(task);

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
        
        // 取消下载并等待写盘结束，随后才能安全删除文件。
        if (_runtimes.TryGetValue(taskId, out var runtime))
        {
            runtime.CancellationTokenSource?.Cancel();
        }
        await WaitForDownloadStopAsync(taskId);

        // 删除文件
        if (deleteFile)
        {
            foreach (var path in new[] { task.SavePath, task.SavePath + ".part" })
            {
                if (!File.Exists(path)) continue;
                try { File.Delete(path); }
                catch (Exception ex) { _logger.LogWarning(ex, "删除下载文件失败: {Path}", path); }
            }
        }
        
        // 删除关联的文件记录与物理文件，避免下载文件继续占用配额。
        using (var cleanupScope = _scopeFactory.CreateScope())
        {
            var files = cleanupScope.ServiceProvider.GetRequiredService<IFileRepository>();
            var quotas = cleanupScope.ServiceProvider.GetRequiredService<IQuotaService>();
            var record = await files.GetByPhysicalPathAsync(task.SavePath);
            if (record != null)
            {
                await files.DeleteCascadeByFileIdsAsync([record.Id]);
                await files.DeleteManyAsync([record.Id]);
                await quotas.RecalculateStorageUsedAsync(task.OwnerId);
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
                
                // 单次 SQL 更新 TotalSize
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IDownloadRepository>();
                await repo.UpdateProgressAsync(taskId, task.DownloadedSize, task.TotalSize);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "HEAD 请求失败，将在 GET 请求中获取文件大小");
        }
        
        // 支持断点续传
        var partPath = task.SavePath + ".part";
        // 以 part 文件实际长度为准：崩溃后数据库进度可能落后，直接用旧值会重复追加。
        if (File.Exists(partPath))
        {
            task.DownloadedSize = new FileInfo(partPath).Length;
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, task.Url);
        if (task.DownloadedSize > 0 && File.Exists(partPath))
        {
            request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(task.DownloadedSize, null);
            if (!string.IsNullOrWhiteSpace(task.ETag)
                && System.Net.Http.Headers.EntityTagHeaderValue.TryParse(task.ETag, out var etag))
            {
                request.Headers.IfRange = new System.Net.Http.Headers.RangeConditionHeaderValue(etag);
            }
            else if (task.LastModified.HasValue)
            {
                request.Headers.IfRange = new System.Net.Http.Headers.RangeConditionHeaderValue(task.LastModified.Value);
            }
        }
        
        using var response = await SendWithSafeRedirectsAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        // 服务器不支持续传或 If-Range 判定资源已变化：丢弃旧部分文件从头下载。
        if (response.StatusCode != System.Net.HttpStatusCode.PartialContent && task.DownloadedSize > 0)
        {
            if (File.Exists(partPath)) File.Delete(partPath);
            task.DownloadedSize = 0;
        }
        else if (response.StatusCode == System.Net.HttpStatusCode.PartialContent
            && response.Content.Headers.ContentRange?.From is long from
            && from != task.DownloadedSize)
        {
            throw new InvalidOperationException("服务器返回的续传起点与本地进度不一致");
        }

        task.ETag = response.Headers.ETag?.ToString();
        task.LastModified = response.Content.Headers.LastModified;
        using (var validatorScope = _scopeFactory.CreateScope())
        {
            var validatorRepo = validatorScope.ServiceProvider.GetRequiredService<IDownloadRepository>();
            var dbTask = await validatorRepo.GetByIdAsync(taskId);
            if (dbTask != null)
            {
                dbTask.ETag = task.ETag;
                dbTask.LastModified = task.LastModified;
                dbTask.UpdatedAt = DateTime.UtcNow;
                await validatorRepo.UpdateAsync(dbTask);
            }
        }
        
        // 更新总大小
        if (task.TotalSize == 0 && response.Content.Headers.ContentLength.HasValue)
        {
            task.TotalSize = response.Content.Headers.ContentLength.Value + task.DownloadedSize;
            _logger.LogInformation("GET 请求获取文件大小: {Size} bytes", task.TotalSize);
        }

        // 原子预留：已知长度预留总大小；未知长度预留当前全部可用空间并在写入时封顶。
        using var quotaScope = _scopeFactory.CreateScope();
        var quotaService = quotaScope.ServiceProvider.GetRequiredService<IQuotaService>();
        var quota = await quotaService.GetUserQuotaAsync(task.OwnerId);
        var unlimited = quota.UnlimitedStorage || quota.StorageLimit < 0;
        var reservedBytes = task.TotalSize > 0 ? task.TotalSize : quota.StorageAvailable;
        var reserved = !unlimited && await quotaService.TryReserveStorageAsync(task.OwnerId, reservedBytes);
        if (!unlimited && !reserved)
        {
            throw new QuotaExceededException("存储空间不足：下载已取消");
        }
        try
        {
        // 下载文件
        var fileMode = task.DownloadedSize > 0 ? FileMode.Append : FileMode.Create;
        await using var fileStream = new FileStream(partPath, fileMode, FileAccess.Write, FileShare.None, 81920, true);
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
                if (!unlimited && task.DownloadedSize > reservedBytes)
                {
                    throw new QuotaExceededException("存储空间不足：下载已取消");
                }
                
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
        
        if (task.TotalSize > 0 && task.DownloadedSize != task.TotalSize)
        {
            throw new InvalidOperationException($"下载长度不完整: 期望 {task.TotalSize}，实际 {task.DownloadedSize}");
        }
        File.Move(partPath, task.SavePath, overwrite: true);
        await RegisterDownloadedFileAsync(task, cancellationToken);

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
                dbTask.ETag = task.ETag;
                dbTask.LastModified = task.LastModified;
                dbTask.CompletedAt = DateTime.UtcNow;
                dbTask.UpdatedAt = DateTime.UtcNow;
                await repo.UpdateAsync(dbTask);
            }
        }
        
        runtime.CurrentSpeed = 0;
        
        _logger.LogInformation("下载完成: {TaskId}, 文件: {Path}, 大小: {Size}", 
            taskId, task.SavePath, FormatBytes(task.DownloadedSize));
        }
        finally
        {
            if (reserved)
            {
                await quotaService.ReleaseStorageReservationAsync(task.OwnerId, reservedBytes);
            }
        }
    }
    
    private static long GetDownloadedLength(DownloadTask task)
    {
        var partPath = task.SavePath + ".part";
        if (File.Exists(partPath)) return new FileInfo(partPath).Length;
        return File.Exists(task.SavePath) ? new FileInfo(task.SavePath).Length : 0;
    }

    private async Task RegisterDownloadedFileAsync(DownloadTask task, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileRepository>();
        var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
        var quotas = scope.ServiceProvider.GetRequiredService<IQuotaService>();
        var existing = await files.GetByPhysicalPathAsync(task.SavePath);
        if (existing != null)
        {
            return;
        }

        var root = await settings.GetRootDirectoryAsync();
        var userRoot = PathHelper.ResolveUserRoot(root.Path, task.OwnerId);
        var relative = Path.GetRelativePath(userRoot, task.SavePath).Replace('\\', '/');
        var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? parentId = null;
        var virtualPath = string.Empty;
        var physicalPath = userRoot;

        for (var i = 0; i < segments.Length - 1; i++)
        {
            virtualPath = string.IsNullOrEmpty(virtualPath) ? segments[i] : $"{virtualPath}/{segments[i]}";
            physicalPath = Path.Combine(physicalPath, segments[i]);
            var folder = await files.GetByPhysicalPathAsync(physicalPath);
            if (folder == null)
            {
                folder = await files.CreateAsync(new FileItem
                {
                    Name = segments[i], Path = virtualPath, PhysicalPath = physicalPath,
                    IsDirectory = true, ParentId = parentId, OwnerId = task.OwnerId
                });
            }
            parentId = folder.Id;
        }

        await files.CreateAsync(new FileItem
        {
            Name = Path.GetFileName(task.SavePath),
            Path = relative,
            PhysicalPath = task.SavePath,
            Size = task.DownloadedSize,
            IsDirectory = false,
            ParentId = parentId,
            OwnerId = task.OwnerId,
            Extension = Path.GetExtension(task.SavePath).ToLowerInvariant(),
            MimeType = "application/octet-stream"
        });
        await quotas.RecalculateStorageUsedAsync(task.OwnerId);
    }

    private static async Task WaitForDownloadStopAsync(string taskId)
    {
        for (var attempt = 0; attempt < 50 && _runtimes.ContainsKey(taskId); attempt++)
        {
            await Task.Delay(100);
        }

        if (_runtimes.ContainsKey(taskId))
        {
            throw new TimeoutException("下载任务尚未停止，无法安全变更进度或删除文件");
        }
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
    /// 发送请求并手动跟随重定向：每一跳都重新做 SSRF 校验。
    /// 关闭自动重定向后，30x 不再直接打到内网，而是回到这里逐跳检查。
    /// </summary>
    private async Task<HttpResponseMessage> SendWithSafeRedirectsAsync(
        HttpRequestMessage request, HttpCompletionOption completionOption, CancellationToken ct)
    {
        const int maxRedirects = 5;
        var current = request;

        for (var hop = 0; hop <= maxRedirects; hop++)
        {
            if (current.RequestUri == null || !await IsUrlSafeAsync(current.RequestUri.ToString(), ct))
            {
                current.Dispose();
                throw new InvalidOperationException("下载地址不安全：请检查 URL 或重定向目标");
            }

            var response = await _httpClient.SendAsync(current, completionOption, ct);
            var status = (int)response.StatusCode;
            if (status is not (301 or 302 or 303 or 307 or 308))
            {
                return response;
            }

            var location = response.Headers.Location;
            response.Dispose();

            if (location == null)
            {
                current.Dispose();
                throw new InvalidOperationException("下载地址重定向缺少 Location");
            }

            var nextUri = location.IsAbsoluteUri ? location : new Uri(current.RequestUri, location);
            var next = new HttpRequestMessage(HttpMethod.Get, nextUri);
            if (current.Headers.Range != null)
            {
                next.Headers.Range = current.Headers.Range;
            }

            current.Dispose();
            current = next;
        }

        current.Dispose();
        throw new InvalidOperationException("下载地址重定向次数过多");
    }

    /// <summary>
    /// URL 安全性（异步）：协议白名单 + 字面 IP 检查 + DNS 解析后检查所有地址。
    /// 仅做字面 IP 检查时，攻击者用指向 127.0.0.1 的域名即可绕过。
    /// </summary>
    private static async Task<bool> IsUrlSafeAsync(string url, CancellationToken ct)
    {
        if (!IsUrlSafe(url))
        {
            return false;
        }

        var uri = new Uri(url);
        if (System.Net.IPAddress.TryParse(uri.Host, out _))
        {
            // 字面 IP 已在 IsUrlSafe 中逐段校验
            return true;
        }

        try
        {
            var addresses = await System.Net.Dns.GetHostAddressesAsync(uri.Host, ct);
            return addresses.Length > 0 && addresses.All(IsPublicAddress);
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// 公网可路由地址判定：拒绝回环、私网、链路本地、ULA、组播、未指定。
    /// </summary>
    private static bool IsPublicAddress(System.Net.IPAddress ip)
    {
        if (System.Net.IPAddress.IsLoopback(ip)
            || ip.Equals(System.Net.IPAddress.Any)
            || ip.Equals(System.Net.IPAddress.IPv6Any)
            || ip.IsIPv6LinkLocal
            || ip.IsIPv6Multicast
            || ip.IsIPv6SiteLocal)
        {
            return false;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4)
        {
            if (bytes[0] == 10) return false;
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return false;
            if (bytes[0] == 192 && bytes[1] == 168) return false;
            if (bytes[0] == 169 && bytes[1] == 254) return false;
            if (bytes[0] == 127) return false;
            if (bytes[0] == 0) return false;
            if (bytes[0] >= 224) return false; // 组播/保留
            return true;
        }

        // IPv6 ULA fc00::/7
        if ((bytes[0] & 0xFE) == 0xFC) return false;
        return true;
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
