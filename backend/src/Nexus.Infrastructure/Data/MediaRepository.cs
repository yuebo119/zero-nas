using System.Runtime.CompilerServices;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 媒体仓储实现（PalORM）
/// 注意：AlbumPhoto 是 (AlbumId, PhotoId) 复合主键，PalORM 只支持单列主键
/// （PALORM019，探针五实证），该表的访问走原生 SQL + [Projection] DTO，
/// 不做实体映射、不改 schema。
/// InnerJoin 统计与分组查询走原生 SQL；Mapper 导航保留批量装配。
/// </summary>
public partial class MediaRepository(DataSessionPool<SqliteProvider> pool) : IMediaRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    /// <summary>
    /// 根据文件 ID 获取媒体元数据
    /// </summary>
    public async Task<MediaMetadata?> GetByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<MediaMetadata>().Where($"FileId = {fileId}").ToListAsync(ct);
        var metadata = rows.FirstOrDefault();
        if (metadata != null) await LoadFilesForMetadata(db, [metadata]);
        return metadata;
    }

    /// <summary>
    /// 根据文件 ID 获取媒体元数据，并校验文件归属
    /// </summary>
    public async Task<MediaMetadata?> GetByFileIdAndOwnerAsync(
        string fileId, string ownerId, CancellationToken ct = default)
    {
        var metadata = await GetByFileIdAsync(fileId, ct);
        if (metadata?.File == null)
        {
            return null;
        }

        // 归属不符或已删除一律返回 null，与“不存在”不可区分，避免文件 ID 探测
        return metadata.File.OwnerId == ownerId && !metadata.File.IsDeleted ? metadata : null;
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
        await using var db = await _pool.RentAsync(ct: default);
        var (where, args) = BuildMediaFilter(ownerId, (int)MediaType.Photo, startDate, endDate, personId, albumId);

        var total = await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.IsDeleted = 0 AND " + where, args),
            false);

        var items = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") + " FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.IsDeleted = 0 AND " + where +
                $" ORDER BY COALESCE(m.TakenAt, m.CreatedAt) DESC LIMIT {{{args.Length}}}, {{{args.Length + 1}}}",
                [.. args, (page - 1) * pageSize, pageSize]));

        await LoadFilesForMetadata(db, items);

        return (items, total);
    }

    /// <summary>
    /// 获取视频列表（分页）
    /// </summary>
    public async Task<(IEnumerable<MediaMetadata> Items, int Total)> GetVideosAsync(
        string? ownerId,
        int page,
        int pageSize)
    {
        await using var db = await _pool.RentAsync();

        // ownerId == null 表示全库（管理员批量刮削）；此前调用方传空串，
        // 生成 OwnerId = '' 的条件导致批量刮削永远 0 命中。
        var args = new List<object?>();
        var conditions = new List<string> { "f.IsDeleted = 0" };
        if (ownerId != null)
        {
            conditions.Add($"f.OwnerId = {{{args.Count}}}");
            args.Add(ownerId);
        }
        conditions.Add($"m.Type = {{{args.Count}}}");
        args.Add((int)MediaType.Video);
        var where = string.Join(" AND ", conditions);

        var total = await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE " + where, args.ToArray()),
            false);

        var pageArgs = new List<object?>(args) { (page - 1) * pageSize, pageSize };
        var items = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") + " FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE " + where +
                $" ORDER BY m.CreatedAt DESC LIMIT {{{args.Count}}}, {{{args.Count + 1}}}",
                pageArgs.ToArray()));

        await LoadFilesForMetadata(db, items);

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
        await using var db = await _pool.RentAsync();
        var (where, args) = BuildMediaFilter(ownerId, (int)MediaType.Photo, startDate, endDate, null);

        var photos = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") + " FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.IsDeleted = 0 AND " + where +
                " ORDER BY COALESCE(m.TakenAt, m.CreatedAt) DESC LIMIT 1000", args));

        await LoadFilesForMetadata(db, photos);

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
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(metadata, ct);
        return metadata;
    }

    /// <summary>
    /// 更新媒体元数据
    /// </summary>
    public async Task UpdateAsync(MediaMetadata metadata, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(metadata, ct);
    }

    /// <summary>
    /// 删除媒体元数据
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<MediaMetadata>(id, ct);
    }

    /// <summary>
    /// 根据文件 ID 删除媒体元数据
    /// </summary>
    public async Task DeleteByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM MediaMetadata WHERE FileId = {fileId}", ct);
    }

    /// <summary>
    /// 获取未处理的媒体文件
    /// </summary>
    public async Task<IEnumerable<MediaMetadata>> GetUnprocessedAsync(int limit = 100, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var items = await db.From<MediaMetadata>()
            .Where($"IsProcessed = {false}")
            .Take(limit)
            .ToListAsync(ct);

        await LoadFilesForMetadata(db, items);
        return items;
    }

    /// <summary>
    /// 标记为已处理
    /// </summary>
    public async Task MarkAsProcessedAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"UPDATE MediaMetadata SET IsProcessed = {true} WHERE Id = {id}", ct);
    }

    // ============ 相册 ============

    public async Task<List<Album>> GetAlbumsByOwnerAsync(string ownerId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var albums = await db.From<Album>()
            .Where($"OwnerId = {ownerId}")
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync(ct);

        // 加载 Photos 导航（AlbumPhoto 复合主键，走原生 SQL + DTO）
        if (albums.Count > 0)
        {
            var albumIds = albums.Select(a => a.Id).ToList();
            var placeholders = new List<string>();
            var args = new List<object?>();
            foreach (var id in albumIds)
            {
                placeholders.Add($"{{{args.Count}}}");
                args.Add(id);
            }

            var photoRows = await db.QueryAsync<AlbumPhotoProjection>(
                FormattableStringFactory.Create(
                    $"SELECT AlbumId, PhotoId, SortOrder, AddedAt FROM AlbumPhotos WHERE AlbumId IN ({string.Join(",", placeholders)})",
                    [.. args]));

            var photosByAlbum = photoRows
                .GroupBy(p => p.AlbumId)
                .ToDictionary(g => g.Key, g => g.Select(ToEntity).ToList());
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
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<Album>().Where($"Id = {albumId}").ToListAsync(ct);
        var album = rows.FirstOrDefault();
        if (album != null)
        {
            var photoRows = await db.QueryAsync<AlbumPhotoProjection>(
                FormattableStringFactory.Create(
                    "SELECT AlbumId, PhotoId, SortOrder, AddedAt FROM AlbumPhotos WHERE AlbumId = {0}", albumId));
            album.Photos = [.. photoRows.Select(ToEntity)];
        }
        return album;
    }

    public async Task<Album> CreateAlbumAsync(Album album, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(album, ct);
        return album;
    }

    /// <summary>
    /// 删除相册（连带删除相册照片关联；SQLite 无外键，必须显式清）
    /// </summary>
    public async Task DeleteAlbumAsync(string albumId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "DELETE FROM AlbumPhotos WHERE AlbumId = {0}", albumId), ct);
        await db.DeleteAsync<Album>(albumId, ct);
    }

    public async Task AddPhotosToAlbumAsync(string albumId, IEnumerable<AlbumPhoto> photos, CancellationToken ct = default)
    {
        var photoList = photos.ToList();
        if (photoList.Count == 0) return;

        await using var db = await _pool.RentAsync(ct);
        // 复合主键表无实体映射，参数化多行 INSERT
        var placeholders = new List<string>();
        var args = new List<object?>();
        foreach (var photo in photoList)
        {
            placeholders.Add($"({args.Count},{args.Count + 1},{args.Count + 2},{args.Count + 3})");
            args.Add(photo.AlbumId);
            args.Add(photo.PhotoId);
            args.Add(photo.SortOrder);
            args.Add(photo.AddedAt);
        }
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES {string.Join(",", placeholders)}",
                [.. args]),
            ct);
    }

    public async Task<int> GetAlbumPhotoCountAsync(string albumId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM AlbumPhotos WHERE AlbumId = {0}", albumId),
            false, ct);
    }

    // ============ 语义搜索 ============

    public async Task<List<MediaMetadata>> GetPhotosWithTagAsync(string ownerId, string keyword, int limit, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var items = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") + " FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.OwnerId = {0} AND f.IsDeleted = 0 AND m.Type = {1} AND m.Tags LIKE {2} " +
                "ORDER BY COALESCE(m.TakenAt, m.CreatedAt) DESC LIMIT {3}",
                ownerId, (int)MediaType.Photo, $"%{keyword}%", limit));

        await LoadFilesForMetadata(db, items);
        return items;
    }

    /// <inheritdoc />
    public async Task<List<MediaMetadata>> GetPhotosByIdsAsync(List<string> fileIds, CancellationToken ct = default)
    {
        if (fileIds.Count == 0) return [];

        await using var db = await _pool.RentAsync(ct);

        // IN 占位符按 ID 数量动态生成（与相册照片批量查询同模式）
        var placeholders = string.Join(",", fileIds.Select((_, i) => $"{{{i}}}"));
        var items = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") + " FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                $"WHERE f.IsDeleted = 0 AND m.Type = {(int)MediaType.Photo} AND f.Id IN ({placeholders}) " +
                "ORDER BY COALESCE(m.TakenAt, m.CreatedAt) DESC",
                [.. fileIds.Cast<object?>()]));

        await LoadFilesForMetadata(db, items);
        return items;
    }

    #region 辅助方法

    /// <summary>
    /// 构造媒体查询的 WHERE 条件（不含 Type，由调用方传入；返回 {N} 占位符 + args）
    /// </summary>
    private static (string Where, object?[] Args) BuildMediaFilter(
        string ownerId, int mediaType, DateTime? startDate, DateTime? endDate, string? personId, string? albumId = null)
    {
        var conditions = new List<string>();
        var args = new List<object?>();

        conditions.Add($"f.OwnerId = {{{args.Count}}}");
        args.Add(ownerId);
        conditions.Add($"m.Type = {{{args.Count}}}");
        args.Add(mediaType);

        if (startDate.HasValue)
        {
            conditions.Add($"(m.TakenAt >= {{{args.Count}}} OR m.CreatedAt >= {{{args.Count}}})");
            args.Add(startDate.Value);
        }
        if (endDate.HasValue)
        {
            conditions.Add($"(m.TakenAt <= {{{args.Count}}} OR m.CreatedAt <= {{{args.Count}}})");
            args.Add(endDate.Value);
        }
        if (!string.IsNullOrEmpty(albumId))
        {
            // 相册筛选此前被调用方丢弃（静默返回全部照片）：按 AlbumPhotos 关联过滤
            conditions.Add($"m.FileId IN (SELECT PhotoId FROM AlbumPhotos WHERE AlbumId = {{{args.Count}}})");
            args.Add(albumId);
        }

        if (!string.IsNullOrEmpty(personId))
        {
            // 之前用 m.Faces LIKE %personId%，而 Faces 列存的是框/置信度 JSON，不含 PersonId，
            // 该条件恒不命中（筛选静默失效）。正确做法是按 Faces 表反查照片 ID。
            conditions.Add($"m.FileId IN (SELECT PhotoId FROM Faces WHERE PersonId = {{{args.Count}}})");
            args.Add(personId);
        }

        return (string.Join(" AND ", conditions), args.ToArray());
    }

    private static AlbumPhoto ToEntity(AlbumPhotoProjection p) => new()
    {
        AlbumId = p.AlbumId,
        PhotoId = p.PhotoId,
        SortOrder = p.SortOrder,
        AddedAt = p.AddedAt
    };

    /// <summary>
    /// 批量加载 File 导航属性（与原实现一致）
    /// </summary>
    private static async Task LoadFilesForMetadata(DataSession<SqliteProvider> db, List<MediaMetadata> items)
    {
        if (items.Count == 0) return;

        var fileIds = items.Select(m => m.FileId).Distinct().ToList();
        var files = await db.From<FileItem>()
            .WhereIn(f => f.Id, fileIds)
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

/// <summary>
/// AlbumPhoto 投影（复合主键表不做实体映射，PALORM019）
/// </summary>
[Projection]
public partial class AlbumPhotoProjection
{
    public string AlbumId { get; set; } = "";

    public string PhotoId { get; set; } = "";

    public int SortOrder { get; set; }

    public DateTime AddedAt { get; set; }
}

#region 媒体目录管理

public partial class MediaRepository
{
    /// <summary>
    /// 获取用户的媒体目录列表
    /// </summary>
    public async Task<List<MediaDirectory>> GetMediaDirectoriesAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<MediaDirectory>()
            .Where($"OwnerId = {userId} AND IsEnabled = {true}")
            .OrderBy(d => d.CreatedAt)
            .ToListAsync(ct);
    }

    /// <summary>
    /// 根据 ID 获取媒体目录
    /// </summary>
    public async Task<MediaDirectory?> GetMediaDirectoryByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.GetAsync<MediaDirectory>(id, ct);
    }

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    public async Task AddMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(directory, ct);
    }

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    public async Task UpdateMediaDirectoryAsync(MediaDirectory directory, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(directory, ct);
    }

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    public async Task DeleteMediaDirectoryAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<MediaDirectory>(id, ct);
    }
}

#endregion
