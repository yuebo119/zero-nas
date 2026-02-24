using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 媒体仓储实现
/// </summary>
public partial class MediaRepository : IMediaRepository
{
    private readonly ISqlSugarClient _db;

    public MediaRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 根据文件 ID 获取媒体元数据
    /// </summary>
    public async Task<MediaMetadata?> GetByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        return await _db.Queryable<MediaMetadata>()
            .Mapper(m => m.File, m => m.FileId, m => m.File.Id)
            .FirstAsync(m => m.FileId == fileId);
    }

    /// <summary>
    /// 获取照片列表（分页）
    /// </summary>
    public async Task<(IEnumerable<MediaMetadata> Items, int Total)> GetPhotosAsync(
        string ownerId,
        string? albumId,
        DateTime? startDate,
        DateTime? endDate,
        string? personId,
        int page,
        int pageSize)
    {
        // 先获取用户的照片文件 ID
        var photoFileIds = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        var query = _db.Queryable<MediaMetadata>()
            .Where(m => m.Type == MediaType.Photo)
            .Where(m => photoFileIds.Contains(m.FileId));

        if (startDate.HasValue)
        {
            query = query.Where(m => m.TakenAt >= startDate.Value || m.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(m => m.TakenAt <= endDate.Value || m.CreatedAt <= endDate.Value);
        }

        if (!string.IsNullOrEmpty(personId))
        {
            query = query.Where(m => m.Faces != null && m.Faces.Contains(personId));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(m => m.TakenAt ?? m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // 加载 File 导航属性
        await LoadFilesForMetadata(items);

        return (items, total);
    }

    /// <summary>
    /// 获取视频列表（分页）
    /// </summary>
    public async Task<(IEnumerable<MediaMetadata> Items, int Total)> GetVideosAsync(
        string ownerId,
        int page,
        int pageSize)
    {
        var videoFileIds = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        var query = _db.Queryable<MediaMetadata>()
            .Where(m => m.Type == MediaType.Video)
            .Where(m => videoFileIds.Contains(m.FileId));

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        await LoadFilesForMetadata(items);

        return (items, total);
    }

    /// <summary>
    /// 获取按日期分组的照片
    /// </summary>
    public async Task<IEnumerable<(DateTime Date, IEnumerable<MediaMetadata> Photos)>> GetPhotosByDateAsync(
        string ownerId,
        DateTime? startDate,
        DateTime? endDate)
    {
        var photoFileIds = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        var query = _db.Queryable<MediaMetadata>()
            .Where(m => m.Type == MediaType.Photo)
            .Where(m => photoFileIds.Contains(m.FileId));

        if (startDate.HasValue)
        {
            query = query.Where(m => m.TakenAt >= startDate.Value || m.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(m => m.TakenAt <= endDate.Value || m.CreatedAt <= endDate.Value);
        }

        var photos = await query
            .OrderByDescending(m => m.TakenAt ?? m.CreatedAt)
            .ToListAsync();

        await LoadFilesForMetadata(photos);

        var grouped = photos
            .GroupBy(m => (m.TakenAt ?? m.File.CreatedAt).Date)
            .Select(g => (Date: g.Key, Photos: g.AsEnumerable()))
            .OrderByDescending(g => g.Date);

        return grouped;
    }

    /// <summary>
    /// 创建媒体元数据
    /// </summary>
    public async Task<MediaMetadata> CreateAsync(MediaMetadata metadata, CancellationToken ct = default)
    {
        await _db.Insertable(metadata).ExecuteCommandAsync();
        return metadata;
    }

    /// <summary>
    /// 更新媒体元数据
    /// </summary>
    public async Task UpdateAsync(MediaMetadata metadata, CancellationToken ct = default)
    {
        await _db.Updateable(metadata).ExecuteCommandAsync();
    }

    /// <summary>
    /// 删除媒体元数据
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await _db.Deleteable<MediaMetadata>().In(id).ExecuteCommandAsync();
    }

    /// <summary>
    /// 根据文件 ID 删除媒体元数据
    /// </summary>
    public async Task DeleteByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        await _db.Deleteable<MediaMetadata>()
            .Where(m => m.FileId == fileId)
            .ExecuteCommandAsync();
    }

    /// <summary>
    /// 获取未处理的媒体文件
    /// </summary>
    public async Task<IEnumerable<MediaMetadata>> GetUnprocessedAsync(int limit = 100, CancellationToken ct = default)
    {
        var items = await _db.Queryable<MediaMetadata>()
            .Where(m => !m.IsProcessed)
            .Take(limit)
            .ToListAsync();

        await LoadFilesForMetadata(items);
        return items;
    }

    /// <summary>
    /// 标记为已处理
    /// </summary>
    public async Task MarkAsProcessedAsync(string id, CancellationToken ct = default)
    {
        await _db.Updateable<MediaMetadata>()
            .SetColumns(m => m.IsProcessed == true)
            .Where(m => m.Id == id)
            .ExecuteCommandAsync();
    }

    // ============ 相册 ============

    public async Task<List<Album>> GetAlbumsByOwnerAsync(string ownerId, CancellationToken ct = default)
    {
        var albums = await _db.Queryable<Album>()
            .Where(a => a.OwnerId == ownerId)
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync();

        // 加载 Photos 导航属性
        if (albums.Count > 0)
        {
            var albumIds = albums.Select(a => a.Id).ToList();
            var allPhotos = await _db.Queryable<AlbumPhoto>()
                .Where(ap => albumIds.Contains(ap.AlbumId))
                .ToListAsync();

            var photosByAlbum = allPhotos.GroupBy(ap => ap.AlbumId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var album in albums)
            {
                if (photosByAlbum.TryGetValue(album.Id, out var photos))
                    album.Photos = photos;
            }
        }

        return albums;
    }

    public async Task<Album?> GetAlbumByIdAsync(string albumId, CancellationToken ct = default)
    {
        var album = await _db.Queryable<Album>().FirstAsync(a => a.Id == albumId);
        if (album != null)
        {
            album.Photos = await _db.Queryable<AlbumPhoto>()
                .Where(ap => ap.AlbumId == albumId)
                .ToListAsync();
        }
        return album;
    }

    public async Task<Album> CreateAlbumAsync(Album album, CancellationToken ct = default)
    {
        await _db.Insertable(album).ExecuteCommandAsync();
        return album;
    }

    public async Task AddPhotosToAlbumAsync(string albumId, IEnumerable<AlbumPhoto> photos, CancellationToken ct = default)
    {
        var photoList = photos.ToList();
        if (photoList.Count > 0)
        {
            await _db.Insertable(photoList).ExecuteCommandAsync();
        }
    }

    public async Task<int> GetAlbumPhotoCountAsync(string albumId, CancellationToken ct = default)
    {
        return await _db.Queryable<AlbumPhoto>()
            .Where(ap => ap.AlbumId == albumId)
            .CountAsync();
    }

    // ============ 语义搜索 ============

    public async Task<List<MediaMetadata>> GetPhotosWithTagAsync(string ownerId, string keyword, int limit, CancellationToken ct = default)
    {
        var photoFileIds = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        var items = await _db.Queryable<MediaMetadata>()
            .Where(m => m.Type == MediaType.Photo &&
                        photoFileIds.Contains(m.FileId) &&
                        m.Tags != null &&
                        m.Tags.Contains(keyword))
            .OrderByDescending(m => m.TakenAt ?? m.CreatedAt)
            .Take(limit)
            .ToListAsync();

        await LoadFilesForMetadata(items);
        return items;
    }

    #region 辅助方法

    private async Task LoadFilesForMetadata(List<MediaMetadata> items)
    {
        if (items.Count == 0) return;

        var fileIds = items.Select(m => m.FileId).Distinct().ToList();
        var files = await _db.Queryable<FileItem>()
            .Where(f => fileIds.Contains(f.Id))
            .ToListAsync();
        var fileDict = files.ToDictionary(f => f.Id);

        foreach (var item in items)
        {
            if (fileDict.TryGetValue(item.FileId, out var file))
                item.File = file;
        }
    }

    #endregion
}


#region 媒体目录管理

public partial class MediaRepository
{
    /// <summary>
    /// 获取用户的媒体目录列表
    /// </summary>
    public async Task<List<MediaDirectory>> GetMediaDirectoriesAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<MediaDirectory>()
            .Where(d => d.OwnerId == userId && d.IsEnabled)
            .OrderBy(d => d.CreatedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 根据 ID 获取媒体目录
    /// </summary>
    public async Task<MediaDirectory?> GetMediaDirectoryByIdAsync(string id, CancellationToken ct = default)
    {
        return await _db.Queryable<MediaDirectory>().InSingleAsync(id);
    }

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    public async Task AddMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default)
    {
        await _db.Insertable(directory).ExecuteCommandAsync();
    }

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    public async Task UpdateMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default)
    {
        await _db.Updateable(directory).ExecuteCommandAsync();
    }

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    public async Task DeleteMediaDirectoryAsync(string id, CancellationToken ct = default)
    {
        await _db.Deleteable<MediaDirectory>().In(id).ExecuteCommandAsync();
    }
}

#endregion
