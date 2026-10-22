using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using MonoTorrent;
using MonoTorrent.Client;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Download;

/// <summary>
/// BT/PT 下载服务（MonoTorrent 引擎）
/// 引擎单例；任务表内存维护（引擎状态即真相源）。
/// 任务带 OwnerId：任何登录用户此前都能列出/暂停/删除他人的任务（含删数据）。
/// </summary>
public class TorrentService : ITorrentService, IDisposable
{
    private sealed record TorrentEntry(TorrentManager Manager, string OwnerId, string SavePath);

    private readonly ConcurrentDictionary<string, TorrentEntry> _tasks = new();
    private readonly ILogger<TorrentService> _logger;
    private readonly string _downloadRoot;
    private readonly ClientEngine _engine;
    private bool _disposed;

    public TorrentService(ILogger<TorrentService> logger)
    {
        _logger = logger;
        _downloadRoot = Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "downloads", "torrents");
        Directory.CreateDirectory(_downloadRoot);

        // 默认设置：监听端点在 StartAllAsync 时才真正绑定，未启动的引擎不占端口
        var settings = new EngineSettings();

        _engine = new ClientEngine(settings);
    }

    public async Task<string> AddMagnetAsync(string magnetLink, string ownerId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(magnetLink))
        {
            throw new ArgumentException("磁力链接不能为空");
        }

        MagnetLink magnet;
        try
        {
            magnet = MagnetLink.Parse(magnetLink);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new ArgumentException("无效的磁力链接");
        }

        var savePath = Path.Combine(_downloadRoot, magnet.InfoHashes.V1OrV2.ToHex()[..40]);
        Directory.CreateDirectory(savePath);

        var manager = await _engine.AddAsync(magnet, savePath);
        var taskId = Guid.NewGuid().ToString();

        if (!_tasks.TryAdd(taskId, new TorrentEntry(manager, ownerId, savePath)))
        {
            await _engine.RemoveAsync(manager);
            throw new InvalidOperationException("任务 ID 冲突，请重试");
        }

        await manager.StartAsync();

        _logger.LogInformation("BT 任务已添加: {TaskId}, Owner={OwnerId}, SavePath={SavePath}",
            taskId, ownerId, savePath);
        return taskId;
    }

    public async Task<string> AddTorrentFileAsync(
        string torrentFilePath, string ownerId, bool isAdmin = false, CancellationToken ct = default)
    {
        var fullPath = Path.GetFullPath(torrentFilePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("种子文件不存在", fullPath);
        }

        // 非管理员只能加载存储根内的种子文件，避免把服务器任意路径当种子探测/读取。
        if (!isAdmin && !PathHelper.IsWithinRoot(fullPath, PathHelper.StorageRoot))
        {
            throw new UnauthorizedAccessException("种子文件必须位于存储根内");
        }

        Torrent torrent;
        try
        {
            torrent = await Torrent.LoadAsync(fullPath);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidDataException)
        {
            throw new ArgumentException("无效的种子文件");
        }

        var savePath = Path.Combine(_downloadRoot, torrent.InfoHashes.V1OrV2.ToHex()[..40]);
        Directory.CreateDirectory(savePath);

        var manager = await _engine.AddAsync(torrent, savePath);
        var taskId = Guid.NewGuid().ToString();

        if (!_tasks.TryAdd(taskId, new TorrentEntry(manager, ownerId, savePath)))
        {
            await _engine.RemoveAsync(manager);
            throw new InvalidOperationException("任务 ID 冲突，请重试");
        }

        await manager.StartAsync();

        _logger.LogInformation("BT 任务已添加: {TaskId}, Owner={OwnerId}", taskId, ownerId);
        return taskId;
    }

    public List<TorrentTaskDto> ListTasks(string ownerId, bool isAdmin = false)
    {
        var tasks = new List<TorrentTaskDto>();

        foreach (var (taskId, entry) in _tasks)
        {
            // 非管理员只能看到自己的任务（连任务名/SavePath 都不泄露）
            if (!isAdmin && !string.Equals(entry.OwnerId, ownerId, StringComparison.Ordinal))
            {
                continue;
            }

            var manager = entry.Manager;
            var torrent = manager.Torrent;
            var name = torrent?.Name ?? manager.InfoHashes.V1OrV2.ToHex()[..40];
            var totalSize = torrent?.Size ?? 0;
            var downloaded = (long)(totalSize * manager.Progress);

            tasks.Add(new TorrentTaskDto(
                taskId,
                name,
                manager.State.ToString(),
                manager.Progress,
                0,
                0,
                totalSize,
                downloaded,
                manager.ContainingDirectory));
        }

        return tasks;
    }

    public async Task<bool> PauseAsync(string taskId, string ownerId, bool isAdmin = false, CancellationToken ct = default)
    {
        if (!TryGetOwned(taskId, ownerId, isAdmin, out var entry)) return false;

        try
        {
            await entry.Manager.PauseAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "暂停 BT 任务失败: {TaskId}", taskId);
            return false;
        }
    }

    public async Task<bool> ResumeAsync(string taskId, string ownerId, bool isAdmin = false, CancellationToken ct = default)
    {
        if (!TryGetOwned(taskId, ownerId, isAdmin, out var entry)) return false;

        try
        {
            await entry.Manager.StartAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "恢复 BT 任务失败: {TaskId}", taskId);
            return false;
        }
    }

    public async Task<bool> RemoveAsync(
        string taskId, bool deleteData, string ownerId, bool isAdmin = false, CancellationToken ct = default)
    {
        // 先校验归属再移除：TryRemove 会把任务从表里拿掉，不能先删后判。
        if (!TryGetOwned(taskId, ownerId, isAdmin, out _)) return false;
        if (!_tasks.TryRemove(taskId, out var entry)) return false;

        try
        {
            await _engine.RemoveAsync(entry.Manager,
                deleteData ? RemoveMode.CacheDataAndDownloadedData : RemoveMode.KeepAllData);
            _logger.LogInformation("BT 任务已移除: {TaskId}, DeleteData={DeleteData}", taskId, deleteData);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "移除 BT 任务失败: {TaskId}", taskId);
            return false;
        }
    }

    /// <summary>
    /// 取自己的任务（管理员可取任意任务）。他人的任务返回 false，
    /// 与"任务不存在"同样返回 404，避免通过错误码区分任务是否存在。
    /// </summary>
    private bool TryGetOwned(string taskId, string ownerId, bool isAdmin, out TorrentEntry entry)
    {
        if (_tasks.TryGetValue(taskId, out var found)
            && (isAdmin || string.Equals(found.OwnerId, ownerId, StringComparison.Ordinal)))
        {
            entry = found;
            return true;
        }

        entry = null!;
        return false;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            try
            {
                _engine.StopAllAsync().GetAwaiter().GetResult();
                _engine.Dispose();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BT 引擎停止失败");
            }
        }
        GC.SuppressFinalize(this);
    }
}