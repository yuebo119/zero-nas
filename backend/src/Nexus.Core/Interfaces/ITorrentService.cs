using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// BT/PT 下载服务接口（MonoTorrent）
/// 任务表在内存中（引擎状态即真相）；重启后需重新添加，持久化列为后续项
/// </summary>
public interface ITorrentService
{
    /// <summary>添加磁力链接任务（返回任务 ID）</summary>
    Task<string> AddMagnetAsync(string magnetLink, CancellationToken ct = default);

    /// <summary>添加种子文件任务（返回任务 ID）</summary>
    Task<string> AddTorrentFileAsync(string torrentFilePath, CancellationToken ct = default);

    /// <summary>任务列表（含进度/速度/状态）</summary>
    List<TorrentTaskDto> ListTasks();

    /// <summary>暂停</summary>
    Task<bool> PauseAsync(string taskId, CancellationToken ct = default);

    /// <summary>恢复</summary>
    Task<bool> ResumeAsync(string taskId, CancellationToken ct = default);

    /// <summary>移除（deleteData 决定是否删已下载文件）</summary>
    Task<bool> RemoveAsync(string taskId, bool deleteData, CancellationToken ct = default);
}

/// <summary>
/// BT 任务 DTO
/// </summary>
public record TorrentTaskDto(
    string TaskId,
    string Name,
    string State,
    double Progress,
    long DownloadSpeed,
    long UploadSpeed,
    long TotalSize,
    long DownloadedSize,
    string SavePath);
