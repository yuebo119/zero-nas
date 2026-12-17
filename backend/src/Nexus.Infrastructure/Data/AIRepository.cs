using System.Runtime.CompilerServices;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// AI 数据仓储实现（PalORM）
/// 封装 Faces、Persons、ImageEmbeddings 的数据访问。
/// InnerJoin 统计与标签搜索走原生 SQL（QueryBuilder 的 InnerJoin 需确认别名约定，
/// 原生 SQL 更直接）；Mapper 导航保留原批量装配语义。
/// </summary>
public class AIRepository(PalSessionPool pool) : IAIRepository
{
    private readonly PalSessionPool _pool = pool;

    // ============ 文件/照片查询 ============

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataAsync(string fileId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FileItem>().Where($"Id = {fileId}").ToListAsync(ct);
        var file = rows.FirstOrDefault();
        if (file != null) await LoadMediaMetadataBatch(db, [file]);
        return file;
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FileItem>()
            .Where($"Id = {fileId} AND OwnerId = {userId} AND IsDeleted = 0")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FileItem>()
            .Where($"Id = {fileId} AND OwnerId = {userId} AND IsDeleted = 0")
            .ToListAsync(ct);
        var file = rows.FirstOrDefault();
        if (file != null) await LoadMediaMetadataBatch(db, [file]);
        return file;
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPhotosByIdsPagedAsync(List<string> photoIds, int page, int pageSize, CancellationToken ct = default)
    {
        if (photoIds.Count == 0) return [];

        await using var db = await _pool.RentAsync(ct);
        var files = await db.From<FileItem>()
            .WhereIn(f => f.Id, photoIds)
            .Where($"IsDeleted = 0")
            .OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        await LoadMediaMetadataBatch(db, files);
        return files;
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> SearchPhotosByTagAsync(string userId, string query, int limit, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // InnerJoin + Tags LIKE 走原生 SQL（与原实现的连接语义一致）；
        // 列清单显式按实体声明序（SqlFragments），兼容存量库 ALTER 补列后的列序漂移
        var files = await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.FileItemColumns("f") + " FROM FileItems f INNER JOIN MediaMetadata m ON f.Id = m.FileId " +
                "WHERE f.OwnerId = {0} AND f.IsDeleted = 0 AND m.Tags LIKE {1} LIMIT {2}",
                userId, $"%{query}%", limit));

        await LoadMediaMetadataBatch(db, files);
        return files;
    }

    // ============ 人物查询 ============

    /// <inheritdoc />
    public async Task<(List<Person> Items, int Total)> GetPersonsByOwnerPagedAsync(string userId, int page, int pageSize)
    {
        await using var db = await _pool.RentAsync();
        var total = await db.CountAsync<Person>($"OwnerId = {userId}");

        var items = await db.From<Person>()
            .Where($"OwnerId = {userId}")
            .OrderByDescending(p => p.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, (int)total);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByOwnerWithEmbeddingAsync(string ownerId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<Person>()
            .Where($"OwnerId = {ownerId} AND RepresentativeEmbedding IS NOT NULL")
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetAllPersonsWithEmbeddingAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<Person>()
            .Where($"RepresentativeEmbedding IS NOT NULL")
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAndOwnerAsync(string personId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<Person>()
            .Where($"Id = {personId} AND OwnerId = {userId}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByIdsAndOwnerAsync(string[] personIds, string userId, CancellationToken ct = default)
    {
        if (personIds.Length == 0) return [];

        await using var db = await _pool.RentAsync(ct);
        return await db.From<Person>()
            .WhereIn(p => p.Id, personIds)
            .Where($"OwnerId = {userId}")
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddPersonAsync(Person person, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(person, ct);
    }

    /// <inheritdoc />
    public async Task RemovePersonsAsync(IEnumerable<Person> persons, CancellationToken ct = default)
    {
        var list = persons.ToList();
        if (list.Count == 0) return;

        await using var db = await _pool.RentAsync(ct);

        // 孤儿人物清理可能涉及成百条：逐条 DeleteAsync 会带来成百次往返，
        // 改成一条 IN 语句（与 FileRepository.DeleteManyAsync 同模式）。
        var placeholders = string.Join(",", Enumerable.Range(0, list.Count).Select(i => $"{{{i}}}"));
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"DELETE FROM Persons WHERE Id IN ({placeholders})",
                [.. list.Select(p => (object?)p.Id)]));
    }

    /// <inheritdoc />
    public async Task<int> GetPersonCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.CountAsync<Person>($"OwnerId = {userId}", ct);
    }

    // ============ 人脸查询 ============

    /// <inheritdoc />
    public async Task AddFaceAsync(Face face, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(face, ct);
    }

    /// <inheritdoc />
    public async Task<int> DeleteFacesByPhotoIdAsync(string photoId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync($"DELETE FROM Faces WHERE PhotoId = {photoId}", ct);
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByPersonIdAsync(string personId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.CountAsync<Face>($"PersonId = {personId}", ct);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetPhotoIdsByPersonIdAsync(string personId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // DISTINCT 走原生 SQL（QueryBuilder 无 Distinct 操作符）
        var rows = await db.QueryAsync<NameProjection>(
            FormattableStringFactory.Create(
                "SELECT DISTINCT PhotoId AS Name FROM Faces WHERE PersonId = {0}", personId));
        return [.. rows.Select(r => r.Name)];
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPersonIdsAsync(string[] personIds, CancellationToken ct = default)
    {
        if (personIds.Length == 0) return [];

        await using var db = await _pool.RentAsync(ct);
        return await db.From<Face>()
            .WhereIn(f => f.PersonId!, personIds)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPhotoIdAsync(string photoId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<Face>().Where($"PhotoId = {photoId}").ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // InnerJoin 统计走原生 SQL
        return await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM Faces face INNER JOIN FileItems fi ON face.PhotoId = fi.Id " +
                "WHERE fi.OwnerId = {0}", userId),
            false, ct);
    }

    // ============ 图像嵌入 ============

    /// <inheritdoc />
    public async Task<ImageEmbedding?> GetImageEmbeddingByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ImageEmbedding>().Where($"FileId = {fileId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task AddImageEmbeddingAsync(ImageEmbedding embedding, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(embedding, ct);
    }

    /// <inheritdoc />
    public async Task UpdateImageEmbeddingAsync(ImageEmbedding embedding, CancellationToken ct = default)
    {
        // PalORM 无变更跟踪：改了属性必须显式 Update，否则重算的向量永远不落库
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(embedding, ct);
    }

    /// <inheritdoc />
    public async Task<List<ImageEmbedding>> GetImageEmbeddingsByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 语义搜索需要用户全部照片的嵌入做余弦排序，走原生 JOIN 一次取回
        var rows = await db.QueryAsync<ImageEmbeddingProjection>(
            FormattableStringFactory.Create(
                "SELECT e.FileId, e.Embedding FROM ImageEmbeddings e " +
                "INNER JOIN FileItems f ON e.FileId = f.Id " +
                "WHERE f.OwnerId = {0} AND f.IsDeleted = 0",
                userId));

        return rows.Select(r => new ImageEmbedding
        {
            FileId = r.FileId,
            Embedding = r.Embedding
        }).ToList();
    }

    // ============ AI 状态查询 ============

    /// <inheritdoc />
    public async Task<int> GetPhotoCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.OwnerId = {0} AND f.IsDeleted = 0 AND m.Type = {1}",
                userId, (int)MediaType.Photo),
            false, ct);
    }

    /// <inheritdoc />
    public async Task<int> GetProcessedPhotoCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ScalarAsync<int>(
            FormattableStringFactory.Create(
                "SELECT COUNT(*) FROM MediaMetadata m INNER JOIN FileItems f ON m.FileId = f.Id " +
                "WHERE f.OwnerId = {0} AND f.IsDeleted = 0 AND m.Type = {1} AND m.IsProcessed = {2}",
                userId, (int)MediaType.Photo, true),
            false, ct);
    }

    // ============ 重置操作 ============

    /// <inheritdoc />
    public async Task<int> ResetAIStatusForUserAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 子查询更新，避免先加载全部 FileId 到内存（与原实现一致）
        var count = await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE MediaMetadata SET IsProcessed = {0}, Tags = NULL, Faces = NULL " +
                "WHERE Type = {1} AND FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {2} AND IsDeleted = {3})",
                false, (int)MediaType.Photo, userId, false));

        // 删除人脸数据
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "DELETE FROM Faces WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0} AND IsDeleted = {1})",
                userId, false));

        // 删除图像嵌入向量
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "DELETE FROM ImageEmbeddings WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0} AND IsDeleted = {1})",
                userId, false));

        // 删除人物记录
        await db.ExecuteAsync($"DELETE FROM Persons WHERE OwnerId = {userId}");

        return count;
    }

    // ============ 批量处理/后台任务 ============

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPendingPhotosAsync(int batchSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 未处理照片 FileId + 文件详情一次原生 SQL 取回（LIMIT 在子查询内，与原实现一致）；
        // 列清单显式按实体声明序（SqlFragments），兼容存量库 ALTER 补列后的列序漂移
        var files = await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.FileItemColumns("f") + " FROM FileItems f INNER JOIN (" +
                "  SELECT FileId FROM MediaMetadata WHERE Type = {0} AND IsProcessed = {1} LIMIT {2}" +
                ") p ON f.Id = p.FileId WHERE f.IsDeleted = {3}",
                (int)MediaType.Photo, false, batchSize, false));

        await LoadMediaMetadataBatch(db, files);
        return files;
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByOwnerWithEmbeddingAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 显式列清单（同实体声明序）：face.* 取物理列序，存量库补列即失配
        return await db.QueryAsync<Face>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.FaceColumns("face") +
                " FROM Faces face INNER JOIN FileItems fi ON face.PhotoId = fi.Id " +
                "WHERE fi.OwnerId = {0} AND face.Embedding IS NOT NULL", userId));
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAsync(string personId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.GetAsync<Person>(personId, ct);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetOrphanedPersonsAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 显式列清单（同实体声明序）：p.* 取物理列序，存量库补列即失配
        return await db.QueryAsync<Person>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.PersonColumns("p") +
                " FROM Persons p WHERE NOT EXISTS (SELECT 1 FROM Faces f WHERE f.PersonId = p.Id)"));
    }

    /// <inheritdoc />
    public async Task UpdatePersonAsync(Person person, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(person, ct);
    }

    /// <inheritdoc />
    public async Task UpdateFacesAsync(IEnumerable<Face> faces, CancellationToken ct = default)
    {
        var list = faces as IReadOnlyCollection<Face> ?? faces.ToList();
        if (list.Count == 0)
        {
            return;
        }

        await using var db = await _pool.RentAsync(ct);
        // 单事务批量回写：重聚类可能涉及成千人脸，逐条自动提交会产生大量 WAL 往返
        await db.WithTransaction(async token =>
        {
            foreach (var face in list)
            {
                await db.UpdateAsync(face, token);
            }
        }, null, ct);
    }

    /// <inheritdoc />
    public async Task UpdateMediaMetadataAsync(MediaMetadata metadata, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(metadata, ct);
    }

    // ============ 私有辅助方法 ============

    /// <summary>
    /// 批量加载 MediaMetadata 导航属性（与原实现一致）
    /// </summary>
    private static async Task LoadMediaMetadataBatch(DataSession<SqliteProvider> db, List<FileItem> files)
    {
        if (files.Count == 0) return;

        var fileIds = files.Select(f => f.Id).ToList();
        // 列清单显式按实体声明序（SqlFragments）：这是裸 SQL，PalORM 按结果集序号映射，
        // 存量库 ALTER 补列后物理列序与实体声明序不符会拒绝映射。
        // 注意 From<MediaMetadata>() 本身安全（编译期列清单），需要显式列清单的正是这种手写 SQL
        var metadataList = await db.QueryAsync<MediaMetadata>(
            FormattableStringFactory.Create(
                "SELECT " + SqlFragments.MediaMetadataColumns("m") +
                " FROM MediaMetadata m WHERE m.FileId IN (" +
                string.Join(", ", fileIds.Select((_, i) => $"{{{i}}}")) + ")",
                fileIds.Cast<object>().ToArray()));
        var metaDict = metadataList.ToDictionary(m => m.FileId);
        foreach (var file in files)
        {
            if (metaDict.TryGetValue(file.Id, out var meta))
                file.MediaMetadata = meta;
        }
    }
}

/// <summary>
/// 图像嵌入投影（语义搜索按用户批量取嵌入用，列名与实体属性对应）。
/// 必须标记 [Projection]，否则 PalORM 的 GetRowFactory 会抛
/// "Type ... is not registered"，语义搜索被上层 catch 后静默返回空。
/// </summary>
[Projection]
public partial class ImageEmbeddingProjection
{
    /// <summary>关联的文件 ID</summary>
    public string FileId { get; set; } = string.Empty;

    /// <summary>嵌入向量（JSON 数组）</summary>
    public string Embedding { get; set; } = string.Empty;
}
