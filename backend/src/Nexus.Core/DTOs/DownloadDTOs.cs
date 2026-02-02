// Nexus.Core/DTOs/DownloadDTOs.cs
// 下载中心相关数据传输对象

namespace Nexus.Core.DTOs;

/// <summary>
/// 下载统计概览
/// </summary>
public record DownloadStatsDto(
    int ActiveDownloads,
    int CompletedDownloads,
    int PausedDownloads,
    int TotalDownloads,
    long TotalDownloadedBytes,
    long CurrentSpeed
);

/// <summary>
/// 下载任务信息
/// </summary>
public record DownloadTaskDto(
    string Id,
    string Name,
    string Url,
    DownloadType Type,
    DownloadStatus Status,
    long TotalSize,
    long DownloadedSize,
    double Progress,
    long Speed,
    TimeSpan? RemainingTime,
    string SavePath,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    string? ErrorMessage,
    // BT 特有属性
    int? Seeds,
    int? Peers,
    double? Ratio
);

/// <summary>
/// 下载类型
/// </summary>
public enum DownloadType
{
    Http = 0,
    Https = 1,
    Torrent = 2,
    Magnet = 3
}

/// <summary>
/// 下载状态
/// </summary>
public enum DownloadStatus
{
    Pending = 0,
    Downloading = 1,
    Paused = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5
}

/// <summary>
/// 创建下载任务请求
/// </summary>
public record CreateDownloadRequest(
    string Url,
    string? SavePath = null,
    string? FileName = null
);

/// <summary>
/// 下载操作结果
/// </summary>
public record DownloadOperationResult(
    bool Success,
    string? Message = null,
    string? TaskId = null
);
