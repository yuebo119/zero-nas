using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// BT/PT 下载服务接口（MonoTorrent）
/// 任务表在内存中（引擎状态即真相）；重启后需重新添加，持久化列为后续项
/// </summary>
public interface ITorrentService
{
    /// <summary>添加磁力链接任务（返回任务 ID）</summary>
    Task<string> AddMagnetAsync(string magnetLink, string ownerId, CancellationToken ct = default);

    /// <summary>添加种子文件任务（种子文件必须位于 allowedSeedRoot 内，且种子内部路径不得越出下载根）</summary>
    Task<string> AddTorrentFileAsync(
        string torrentFilePath, string ownerId, string allowedSeedRoot, CancellationToken ct = default);

    /// <summary>任务列表（非管理员仅自己的任务）</summary>
    List<TorrentTaskDto> ListTasks(string ownerId, bool isAdmin = false);

    /// <summary>暂停（仅任务所有者或管理员）</summary>
    Task<bool> PauseAsync(string taskId, string ownerId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>恢复（仅任务所有者或管理员）</summary>
    Task<bool> ResumeAsync(string taskId, string ownerId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>移除（deleteData 决定是否删已下载文件；仅任务所有者或管理员）</summary>
    Task<bool> RemoveAsync(string taskId, bool deleteData, string ownerId, bool isAdmin = false, CancellationToken ct = default);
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
