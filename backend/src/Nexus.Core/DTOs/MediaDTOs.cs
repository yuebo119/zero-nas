namespace Nexus.Core.DTOs;

/// <summary>
/// 获取照片列表请求
/// </summary>
public record GetPhotosRequest(
    string? AlbumId = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? PersonId = null,
    int Page = 1,
    int PageSize = 50
);

/// <summary>
/// 获取视频列表请求
/// </summary>
public record GetVideosRequest(
    int Page = 1,
    int PageSize = 20
);

/// <summary>
/// 照片 DTO
/// </summary>
public record PhotoDto(
    string Id,
    string Name,
    string ThumbnailUrl,
    string FullUrl,
    int Width,
    int Height,
    DateTime? TakenAt,
    string? Location,
    string[] Tags
);

/// <summary>
/// 视频 DTO
/// </summary>
public record VideoDto(
    string Id,
    string Name,
    string ThumbnailUrl,
    string StreamUrl,
    int Width,
    int Height,
    int Duration,
    DateTime CreatedAt
);

/// <summary>
/// 相册 DTO
/// </summary>
public record AlbumDto(
    string Id,
    string Name,
    string? CoverUrl,
    int PhotoCount,
    DateTime CreatedAt,
    DateTime UpdatedAt
);


#region 媒体目录配置 DTOs

/// <summary>
/// 媒体目录 DTO
/// </summary>
public record MediaDirectoryDto(
    string Id,
    string Path,
    string Type,  // photos, videos, all
    DateTime? LastScannedAt,
    DateTime CreatedAt
);

/// <summary>
/// 媒体目录列表响应
/// </summary>
public record MediaDirectoriesResponse(
    bool IsConfigured,
    List<MediaDirectoryDto> Directories
);

/// <summary>
/// 添加媒体目录请求
/// </summary>
public record AddMediaDirectoryRequest(
    string Path,
    string Type  // photos, videos, all
);

/// <summary>
/// 更新媒体目录请求
/// </summary>
public record UpdateMediaDirectoryRequest(
    string? Path = null,
    string? Type = null
);

#endregion

#region 媒体扫描 DTOs

/// <summary>
/// 媒体扫描请求
/// </summary>
public record MediaScanRequest(
    string? DirectoryId = null
);

/// <summary>
/// 媒体扫描状态响应
/// </summary>
public record MediaScanStatusResponse(
    string TaskId,
    string Status,  // pending, running, completed, failed
    int TotalFiles,
    int ProcessedFiles,
    int PhotosFound,
    int VideosFound,
    List<string> Errors,
    DateTime? StartedAt = null,
    DateTime? CompletedAt = null
);

/// <summary>
/// 媒体扫描启动响应
/// </summary>
public record MediaScanStartResponse(
    string TaskId,
    string Message
);

/// <summary>
/// 媒体分组
/// </summary>
public record MediaGroupDto(
    string Key,
    string Label,
    List<PhotoDto> Photos,
    List<VideoDto> Videos
);

/// <summary>
/// 分组媒体列表响应
/// </summary>
public record GroupedMediaResponse(
    string GroupBy,  // date, folder
    List<MediaGroupDto> Groups
);

#endregion
