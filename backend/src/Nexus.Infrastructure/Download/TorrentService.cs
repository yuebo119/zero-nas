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
        var dataRoot = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData");
        _downloadRoot = Path.Combine(dataRoot, "downloads", "torrents");
        Directory.CreateDirectory(_downloadRoot);

        // 默认设置：监听端点在 StartAllAsync 时才真正绑定，未启动的引擎不占端口。
        // CacheDirectory 显式指向数据目录：默认值取进程当前目录，会在仓库根/容器 /app
        // 下生成 cache/，容器重建即丢且污染工作目录。
        var settings = new EngineSettingsBuilder
        {
            CacheDirectory = Path.Combine(_downloadRoot, ".cache"),
        }.ToSettings();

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

        // 磁力链接的元数据由对端提供，与 .torrent 文件同样不可信：
        // 元数据到达后再校验一次文件路径，越界则丢弃任务（保留数据，不删除任何文件）。
        void GuardMetadata(object? sender, TorrentStateChangedEventArgs args)
        {
            if (!manager.HasMetadata)
            {
                return;
            }

            manager.TorrentStateChanged -= GuardMetadata;
            try
            {
                ValidateDownloadPaths(manager, savePath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "拒绝路径越界的 BT 元数据: {TaskId}", taskId);
                _tasks.TryRemove(taskId, out TorrentEntry? _);
                _ = RemoveUnsafeManagerAsync(manager);
            }
        }

        manager.TorrentStateChanged += GuardMetadata;

        await manager.StartAsync();

        _logger.LogInformation("BT 任务已添加: {TaskId}, Owner={OwnerId}, SavePath={SavePath}",
            taskId, ownerId, savePath);
        return taskId;
    }

    public async Task<string> AddTorrentFileAsync(
        string torrentFilePath, string ownerId, string allowedSeedRoot, CancellationToken ct = default)
    {
        var fullPath = Path.GetFullPath(torrentFilePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("种子文件不存在", fullPath);
        }

        // 种子文件本身必须位于调用者允许的根内，避免把服务器任意路径当种子探测/读取。
        if (!PathHelper.IsWithinRoot(fullPath, allowedSeedRoot))
        {
            throw new UnauthorizedAccessException("种子文件必须位于允许的存储范围内");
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

        // 种子内容不可信：单文件 v1 种子的路径直接取自 name，MonoTorrent 不做校验。
        // 先校验再登记任务，越界时移除引擎实例并拒绝（KeepAllData 确保不删任何文件）。
        try
        {
            ValidateDownloadPaths(manager, savePath);
        }
        catch
        {
            await _engine.RemoveAsync(manager, RemoveMode.KeepAllData);
            throw;
        }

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

    /// <summary>
    /// 校验种子内每个文件的最终落点都在下载根内。
    /// 单文件种子的 Path 等于 name，多文件种子虽有 PathValidator，
    /// 仍在本地做一次根包含校验作为第二道防线。
    /// 路径按跨平台语义检查（统一 '/' 分隔并识别 Windows 盘符），
    /// 避免在 Linux 上放行 Windows 风格的越界种子路径。
    /// </summary>
    private static void ValidateDownloadPaths(TorrentManager manager, string savePath)
    {
        foreach (var file in manager.Files)
        {
            var relativePath = file.Path ?? string.Empty;
            var portablePath = relativePath.Replace('\\', '/');
            var hasEscapingSegment = portablePath
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Any(segment => segment == "..");
            var escapesRoot = portablePath.StartsWith('/')
                || HasWindowsDrivePrefix(portablePath)
                || hasEscapingSegment;

            var fullPath = Path.GetFullPath(file.FullPath);
            if (escapesRoot || !PathHelper.IsWithinRoot(fullPath, savePath))
            {
                throw new UnauthorizedAccessException(
                    $"种子内文件路径越出下载目录: {file.Path}");
            }
        }
    }

    private static bool HasWindowsDrivePrefix(string path)
        => path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':';

    private async Task RemoveUnsafeManagerAsync(TorrentManager manager)
    {
        try
        {
            // 不能用 CacheDataAndDownloadedData：越界路径可能指向真实文件，删除会造成破坏。
            await _engine.RemoveAsync(manager, RemoveMode.KeepAllData);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "移除越界 BT 任务失败");
        }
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