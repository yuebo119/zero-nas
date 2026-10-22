using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 媒体服务接口
/// </summary>
public interface IMediaService
{
    #region 媒体查询

    /// <summary>
    /// 获取照片列表
    /// </summary>
    Task<PagedResult<PhotoDto>> GetPhotosAsync(GetPhotosRequest request);

    /// <summary>
    /// 获取视频列表
    /// </summary>
    Task<PagedResult<VideoDto>> GetVideosAsync(GetVideosRequest request);

    /// <summary>
    /// 获取相册列表
    /// </summary>
    Task<IEnumerable<AlbumDto>> GetAlbumsAsync();

    /// <summary>
    /// 创建相册
    /// </summary>
    Task<AlbumDto> CreateAlbumAsync(string name, string[] photoIds);

    /// <summary>
    /// 删除相册（仅删相册记录与关联，不删照片文件）
    /// </summary>
    Task DeleteAlbumAsync(string albumId, CancellationToken ct = default);

    /// <summary>
    /// 获取缩略图
    /// </summary>
    Task<Stream> GetThumbnailAsync(string fileId, ThumbnailSize size);

    /// <summary>
    /// 获取视频流
    /// </summary>
    Task<Stream> GetVideoStreamAsync(string fileId, long? rangeStart, long? rangeEnd, CancellationToken ct = default);

    /// <summary>
    /// 语义搜索照片
    /// </summary>
    Task<IEnumerable<PhotoDto>> SemanticSearchAsync(string query, int limit = 20, CancellationToken ct = default);

    #endregion

    #region 媒体目录管理

    /// <summary>
    /// 获取媒体目录列表
    /// </summary>
    Task<MediaDirectoriesResponse> GetMediaDirectoriesAsync();

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    Task<MediaDirectoryDto> AddMediaDirectoryAsync(AddMediaDirectoryRequest request);

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    Task<MediaDirectoryDto> UpdateMediaDirectoryAsync(string id, UpdateMediaDirectoryRequest request);

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    Task DeleteMediaDirectoryAsync(string id);

    /// <summary>
    /// 验证目录路径
    /// </summary>
    Task<(bool IsValid, string? ErrorMessage)> ValidateDirectoryPathAsync(string path);

    #endregion

    #region 媒体扫描

    /// <summary>
    /// 启动媒体扫描
    /// </summary>
    Task<MediaScanStartResponse> StartScanAsync(MediaScanRequest request);

    /// <summary>
    /// 获取扫描状态
    /// </summary>
    Task<MediaScanStatusResponse> GetScanStatusAsync(string taskId);

    #endregion

    #region 媒体分组

    /// <summary>
    /// 获取分组媒体列表
    /// </summary>
    Task<GroupedMediaResponse> GetGroupedMediaAsync(string groupBy, int page = 1, int pageSize = 50);

    #endregion
}

/// <summary>
/// 缩略图尺寸枚举
/// </summary>
public enum ThumbnailSize
{
    Small = 64,
    Medium = 128,
    Large = 256,
    XLarge = 512
}
