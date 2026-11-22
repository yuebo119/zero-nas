using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 媒体仓储接口
/// </summary>
public partial interface IMediaRepository
{
    /// <summary>
    /// 根据文件 ID 获取媒体元数据
    /// </summary>
    Task<MediaMetadata?> GetByFileIdAsync(string fileId, CancellationToken ct = default);

    /// <summary>
    /// 根据文件 ID 获取媒体元数据，并校验文件归属。
    /// 跨用户写操作（刮削、相册写入等）必须用这个重载，不能用无归属过滤的 GetByFileIdAsync。
    /// </summary>
    Task<MediaMetadata?> GetByFileIdAndOwnerAsync(string fileId, string ownerId, CancellationToken ct = default);

    /// <summary>
    /// 获取照片列表（分页）
    /// </summary>
    Task<(IEnumerable<MediaMetadata> Items, int Total)> GetPhotosAsync(
        string ownerId,
        string? albumId,
        DateTime? startDate,
        DateTime? endDate,
        string? personId,
        int page,
        int pageSize);

    /// <summary>
    /// 获取视频列表（分页）。ownerId 为 null 表示全库（管理员批量刮削）。
    /// </summary>
    Task<(IEnumerable<MediaMetadata> Items, int Total)> GetVideosAsync(
        string? ownerId,
        int page,
        int pageSize);

    /// <summary>
    /// 获取按日期分组的照片
    /// </summary>
    Task<IEnumerable<(DateTime Date, IEnumerable<MediaMetadata> Photos)>> GetPhotosByDateAsync(
        string ownerId,
        DateTime? startDate,
        DateTime? endDate);

    /// <summary>
    /// 创建媒体元数据
    /// </summary>
    Task<MediaMetadata> CreateAsync(MediaMetadata metadata, CancellationToken ct = default);
    /// <summary>
    /// 更新媒体元数据
    /// </summary>
    Task UpdateAsync(MediaMetadata metadata, CancellationToken ct = default);
    /// <summary>
    /// 删除媒体元数据
    /// </summary>
    Task DeleteAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 根据文件 ID 删除媒体元数据
    /// </summary>
    Task DeleteByFileIdAsync(string fileId, CancellationToken ct = default);
    /// <summary>
    /// 获取未处理的媒体文件
    /// </summary>
    Task<IEnumerable<MediaMetadata>> GetUnprocessedAsync(int limit = 100, CancellationToken ct = default);
    /// <summary>
    /// 标记为已处理
    /// </summary>
    Task MarkAsProcessedAsync(string id, CancellationToken ct = default);
    // ============ 相册 ============

    /// <summary>
    /// 获取用户的相册列表
    /// </summary>
    Task<List<Album>> GetAlbumsByOwnerAsync(string ownerId, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取相册
    /// </summary>
    Task<Album?> GetAlbumByIdAsync(string albumId, CancellationToken ct = default);
    /// <summary>
    /// 创建相册
    /// </summary>
    Task<Album> CreateAlbumAsync(Album album, CancellationToken ct = default);

    /// <summary>
    /// 删除相册
    /// </summary>
    Task DeleteAlbumAsync(string albumId, CancellationToken ct = default);
    /// <summary>
    /// 添加照片到相册
    /// </summary>
    Task AddPhotosToAlbumAsync(string albumId, IEnumerable<AlbumPhoto> photos, CancellationToken ct = default);
    /// <summary>
    /// 获取相册照片数量
    /// </summary>
    Task<int> GetAlbumPhotoCountAsync(string albumId, CancellationToken ct = default);
    // ============ 语义搜索 ============

    /// <summary>
    /// 根据标签关键词搜索照片
    /// </summary>
    Task<List<MediaMetadata>> GetPhotosWithTagAsync(string ownerId, string keyword, int limit, CancellationToken ct = default);

    /// <summary>
    /// 按文件 ID 批量获取照片元数据（含 File 导航，语义搜索结果回填详情用）
    /// </summary>
    Task<List<MediaMetadata>> GetPhotosByIdsAsync(List<string> fileIds, CancellationToken ct = default);
}


#region 媒体目录管理

/// <summary>
/// 媒体目录仓储接口扩展
/// </summary>
public partial interface IMediaRepository
{
    /// <summary>
    /// 获取用户的媒体目录列表
    /// </summary>
    Task<List<MediaDirectory>> GetMediaDirectoriesAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取媒体目录
    /// </summary>
    Task<MediaDirectory?> GetMediaDirectoryByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 添加媒体目录
    /// </summary>
    Task AddMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default);
    /// <summary>
    /// 更新媒体目录
    /// </summary>
    Task UpdateMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default);
    /// <summary>
    /// 删除媒体目录
    /// </summary>
    Task DeleteMediaDirectoryAsync(string id, CancellationToken ct = default);
}

#endregion
