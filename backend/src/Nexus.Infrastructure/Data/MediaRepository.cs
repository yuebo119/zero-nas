using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 媒体仓储实现
/// </summary>
public partial class MediaRepository : IMediaRepository
{
    private readonly AppDbContext _context;

    public MediaRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// 根据文件 ID 获取媒体元数据
    /// </summary>
    public async Task<MediaMetadata?> GetByFileIdAsync(string fileId)
    {
        return await _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .FirstOrDefaultAsync(m => m.FileId == fileId);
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
        var query = _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .Where(m => m.Type == MediaType.Photo)
            .Where(m => m.File.OwnerId == ownerId)
            .Where(m => !m.File.IsDeleted);

        // 日期范围筛选
        if (startDate.HasValue)
        {
            query = query.Where(m => m.TakenAt >= startDate.Value || 
                (m.TakenAt == null && m.File.CreatedAt >= startDate.Value));
        }

        if (endDate.HasValue)
        {
            query = query.Where(m => m.TakenAt <= endDate.Value || 
                (m.TakenAt == null && m.File.CreatedAt <= endDate.Value));
        }

        // 人物筛选（通过 Faces JSON 字段）
        if (!string.IsNullOrEmpty(personId))
        {
            query = query.Where(m => m.Faces != null && m.Faces.Contains(personId));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(m => m.TakenAt ?? m.File.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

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
        var query = _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .Where(m => m.Type == MediaType.Video)
            .Where(m => m.File.OwnerId == ownerId)
            .Where(m => !m.File.IsDeleted);

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(m => m.File.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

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
        var query = _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .Where(m => m.Type == MediaType.Photo)
            .Where(m => m.File.OwnerId == ownerId)
            .Where(m => !m.File.IsDeleted);

        if (startDate.HasValue)
        {
            query = query.Where(m => m.TakenAt >= startDate.Value || 
                (m.TakenAt == null && m.File.CreatedAt >= startDate.Value));
        }

        if (endDate.HasValue)
        {
            query = query.Where(m => m.TakenAt <= endDate.Value || 
                (m.TakenAt == null && m.File.CreatedAt <= endDate.Value));
        }

        var photos = await query
            .OrderByDescending(m => m.TakenAt ?? m.File.CreatedAt)
            .ToListAsync();

        // 按日期分组
        var grouped = photos
            .GroupBy(m => (m.TakenAt ?? m.File.CreatedAt).Date)
            .Select(g => (Date: g.Key, Photos: g.AsEnumerable()))
            .OrderByDescending(g => g.Date);

        return grouped;
    }

    /// <summary>
    /// 创建媒体元数据
    /// </summary>
    public async Task<MediaMetadata> CreateAsync(MediaMetadata metadata)
    {
        _context.MediaMetadata.Add(metadata);
        await _context.SaveChangesAsync();
        return metadata;
    }

    /// <summary>
    /// 更新媒体元数据
    /// </summary>
    public async Task UpdateAsync(MediaMetadata metadata)
    {
        _context.MediaMetadata.Update(metadata);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 删除媒体元数据
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        var metadata = await _context.MediaMetadata.FindAsync(id);
        if (metadata != null)
        {
            _context.MediaMetadata.Remove(metadata);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 根据文件 ID 删除媒体元数据
    /// </summary>
    public async Task DeleteByFileIdAsync(string fileId)
    {
        var metadata = await _context.MediaMetadata
            .FirstOrDefaultAsync(m => m.FileId == fileId);
        
        if (metadata != null)
        {
            _context.MediaMetadata.Remove(metadata);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 获取未处理的媒体文件
    /// </summary>
    public async Task<IEnumerable<MediaMetadata>> GetUnprocessedAsync(int limit = 100)
    {
        return await _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .Where(m => !m.IsProcessed)
            .Take(limit)
            .ToListAsync();
    }

    /// <summary>
    /// 标记为已处理
    /// </summary>
    public async Task MarkAsProcessedAsync(string id)
    {
        var metadata = await _context.MediaMetadata.FindAsync(id);
        if (metadata != null)
        {
            metadata.IsProcessed = true;
            await _context.SaveChangesAsync();
        }
    }

    // ============ 相册 ============

    public async Task<List<Album>> GetAlbumsByOwnerAsync(string ownerId)
    {
        return await _context.Albums
            .AsNoTracking()
            .Include(a => a.Photos)
            .Where(a => a.OwnerId == ownerId)
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync();
    }

    public async Task<Album?> GetAlbumByIdAsync(string albumId)
    {
        return await _context.Albums
            .Include(a => a.Photos)
            .FirstOrDefaultAsync(a => a.Id == albumId);
    }

    public async Task<Album> CreateAlbumAsync(Album album)
    {
        _context.Albums.Add(album);
        await _context.SaveChangesAsync();
        return album;
    }

    public async Task AddPhotosToAlbumAsync(string albumId, IEnumerable<AlbumPhoto> photos)
    {
        _context.AlbumPhotos.AddRange(photos);
        await _context.SaveChangesAsync();
    }

    public async Task<int> GetAlbumPhotoCountAsync(string albumId)
    {
        return await _context.AlbumPhotos
            .CountAsync(ap => ap.AlbumId == albumId);
    }

    // ============ 语义搜索 ============

    public async Task<List<MediaMetadata>> GetPhotosWithTagAsync(string ownerId, string keyword, int limit)
    {
        return await _context.MediaMetadata
            .AsNoTracking()
            .Include(m => m.File)
            .Where(m => m.Type == MediaType.Photo &&
                        m.File.OwnerId == ownerId &&
                        !m.File.IsDeleted &&
                        m.Tags != null &&
                        m.Tags.Contains(keyword))
            .OrderByDescending(m => m.TakenAt ?? m.File.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }
}


#region 媒体目录管理

public partial class MediaRepository
{
    /// <summary>
    /// 获取用户的媒体目录列表
    /// </summary>
    public async Task<List<MediaDirectory>> GetMediaDirectoriesAsync(string userId)
    {
        return await _context.MediaDirectories
            .AsNoTracking()
            .Where(d => d.OwnerId == userId && d.IsEnabled)
            .OrderBy(d => d.CreatedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 根据 ID 获取媒体目录
    /// </summary>
    public async Task<MediaDirectory?> GetMediaDirectoryByIdAsync(string id)
    {
        return await _context.MediaDirectories.FindAsync(id);
    }

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    public async Task AddMediaDirectoryAsync(MediaDirectory directory)
    {
        _context.MediaDirectories.Add(directory);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    public async Task UpdateMediaDirectoryAsync(MediaDirectory directory)
    {
        _context.MediaDirectories.Update(directory);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    public async Task DeleteMediaDirectoryAsync(string id)
    {
        var directory = await _context.MediaDirectories.FindAsync(id);
        if (directory != null)
        {
            _context.MediaDirectories.Remove(directory);
            await _context.SaveChangesAsync();
        }
    }
}

#endregion
