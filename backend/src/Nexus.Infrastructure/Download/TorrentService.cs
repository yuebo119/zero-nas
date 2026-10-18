using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MonoTorrent;
using MonoTorrent.Client;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Download;

/// <summary>
/// BT/PT 下载服务（MonoTorrent 引擎）
/// 引擎单例；任务表内存维护（引擎状态即真相源）
/// </summary>
public class TorrentService : ITorrentService, IDisposable
{
    private readonly ConcurrentDictionary<string, TorrentManager> _managers = new();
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

    public async Task<string> AddMagnetAsync(string magnetLink, CancellationToken ct = default)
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

        if (!_managers.TryAdd(taskId, manager))
        {
            await _engine.RemoveAsync(manager);
            throw new InvalidOperationException("任务 ID 冲突，请重试");
        }

        await manager.StartAsync();

        _logger.LogInformation("BT 任务已添加: {TaskId}, SavePath={SavePath}", taskId, savePath);
        return taskId;
    }

    public async Task<string> AddTorrentFileAsync(string torrentFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(torrentFilePath))
        {
            throw new FileNotFoundException("种子文件不存在", torrentFilePath);
        }

        Torrent torrent;
        try
        {
            torrent = await Torrent.LoadAsync(torrentFilePath);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidDataException)
        {
            throw new ArgumentException("无效的种子文件");
        }

        var savePath = Path.Combine(_downloadRoot, torrent.InfoHashes.V1OrV2.ToHex()[..40]);
        Directory.CreateDirectory(savePath);

        var manager = await _engine.AddAsync(torrent, savePath);
        var taskId = Guid.NewGuid().ToString();

        if (!_managers.TryAdd(taskId, manager))
        {
            await _engine.RemoveAsync(manager);
            throw new InvalidOperationException("任务 ID 冲突，请重试");
        }

        await manager.StartAsync();

        _logger.LogInformation("BT 任务已添加: {TaskId}", taskId);
        return taskId;
    }

    public List<TorrentTaskDto> ListTasks()
    {
        var tasks = new List<TorrentTaskDto>();

        foreach (var (taskId, manager) in _managers)
        {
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

    public async Task<bool> PauseAsync(string taskId, CancellationToken ct = default)
    {
        if (!_managers.TryGetValue(taskId, out var manager)) return false;

        try
        {
            await manager.PauseAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "暂停 BT 任务失败: {TaskId}", taskId);
            return false;
        }
    }

    public async Task<bool> ResumeAsync(string taskId, CancellationToken ct = default)
    {
        if (!_managers.TryGetValue(taskId, out var manager)) return false;

        try
        {
            await manager.StartAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "恢复 BT 任务失败: {TaskId}", taskId);
            return false;
        }
    }

    public async Task<bool> RemoveAsync(string taskId, bool deleteData, CancellationToken ct = default)
    {
        if (!_managers.TryRemove(taskId, out var manager)) return false;

        try
        {
            await _engine.RemoveAsync(manager, deleteData ? RemoveMode.CacheDataAndDownloadedData : RemoveMode.KeepAllData);
            _logger.LogInformation("BT 任务已移除: {TaskId}, DeleteData={DeleteData}", taskId, deleteData);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "移除 BT 任务失败: {TaskId}", taskId);
            return false;
        }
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
