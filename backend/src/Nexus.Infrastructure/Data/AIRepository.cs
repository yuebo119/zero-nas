using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// AI 数据仓储实现
/// 封装 Faces、Persons、ImageEmbeddings 的数据访问
/// </summary>
public class AIRepository : IAIRepository
{
    private readonly ISqlSugarClient _db;

    public AIRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    // ============ 文件/照片查询 ============

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataAsync(string fileId, CancellationToken ct = default)
    {
        return await _db.Queryable<FileItem>()
            .Mapper(f => f.MediaMetadata, f => f.Id, f => f.MediaMetadata!.FileId)
            .FirstAsync(f => f.Id == fileId);
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<FileItem>()
            .FirstAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<FileItem>()
            .Mapper(f => f.MediaMetadata, f => f.Id, f => f.MediaMetadata!.FileId)
            .FirstAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPhotosByIdsPagedAsync(List<string> photoIds, int page, int pageSize, CancellationToken ct = default)
    {
        var files = await _db.Queryable<FileItem>()
            .Where(f => photoIds.Contains(f.Id) && !f.IsDeleted)
            .OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        await LoadMediaMetadataBatch(files);
        return files;
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> SearchPhotosByTagAsync(string userId, string query, int limit, CancellationToken ct = default)
    {
        var files = await _db.Queryable<FileItem>()
            .InnerJoin<MediaMetadata>((f, m) => f.Id == m.FileId)
            .Where((f, m) => f.OwnerId == userId && !f.IsDeleted && m.Tags != null && m.Tags.Contains(query))
            .Take(limit)
            .ToListAsync();

        await LoadMediaMetadataBatch(files);
        return files;
    }

    // ============ 人物查询 ============

    /// <inheritdoc />
    public async Task<(List<Person> Items, int Total)> GetPersonsByOwnerPagedAsync(string userId, int page, int pageSize)
    {
        var total = await _db.Queryable<Person>()
            .Where(p => p.OwnerId == userId)
            .CountAsync();

        var items = await _db.Queryable<Person>()
            .Where(p => p.OwnerId == userId)
            .OrderByDescending(p => p.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByOwnerWithEmbeddingAsync(string ownerId, CancellationToken ct = default)
    {
        return await _db.Queryable<Person>()
            .Where(p => p.OwnerId == ownerId && p.RepresentativeEmbedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetAllPersonsWithEmbeddingAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<Person>()
            .Where(p => p.RepresentativeEmbedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAndOwnerAsync(string personId, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<Person>()
            .FirstAsync(p => p.Id == personId && p.OwnerId == userId);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByIdsAndOwnerAsync(string[] personIds, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<Person>()
            .Where(p => personIds.Contains(p.Id) && p.OwnerId == userId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task AddPersonAsync(Person person, CancellationToken ct = default)
    {
        await _db.Insertable(person).ExecuteCommandAsync();
    }

    /// <inheritdoc />
    public async Task RemovePersonsAsync(IEnumerable<Person> persons, CancellationToken ct = default)
    {
        var list = persons.ToList();
        if (list.Count > 0)
        {
            await _db.Deleteable(list).ExecuteCommandAsync();
        }
    }

    /// <inheritdoc />
    public async Task<int> GetPersonCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<Person>()
            .Where(p => p.OwnerId == userId)
            .CountAsync();
    }

    // ============ 人脸查询 ============

    /// <inheritdoc />
    public async Task AddFaceAsync(Face face, CancellationToken ct = default)
    {
        await _db.Insertable(face).ExecuteCommandAsync();
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByPersonIdAsync(string personId, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .Where(f => f.PersonId == personId)
            .CountAsync();
    }

    /// <inheritdoc />
    public async Task<List<string>> GetPhotoIdsByPersonIdAsync(string personId, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .Where(f => f.PersonId == personId)
            .Select(f => f.PhotoId)
            .Distinct()
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPersonIdsAsync(string[] personIds, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .Where(f => personIds.Contains(f.PersonId!))
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPhotoIdAsync(string photoId, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .Where(f => f.PhotoId == photoId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .InnerJoin<FileItem>((face, fi) => face.PhotoId == fi.Id && fi.OwnerId == userId)
            .CountAsync();
    }

    // ============ 图像嵌入 ============

    /// <inheritdoc />
    public async Task<ImageEmbedding?> GetImageEmbeddingByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        return await _db.Queryable<ImageEmbedding>()
            .FirstAsync(e => e.FileId == fileId);
    }

    /// <inheritdoc />
    public async Task AddImageEmbeddingAsync(ImageEmbedding embedding, CancellationToken ct = default)
    {
        await _db.Insertable(embedding).ExecuteCommandAsync();
    }

    // ============ AI 状态查询 ============

    /// <inheritdoc />
    public async Task<int> GetPhotoCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<MediaMetadata>()
            .InnerJoin<FileItem>((m, f) => m.FileId == f.Id && f.OwnerId == userId && !f.IsDeleted)
            .Where(m => m.Type == MediaType.Photo)
            .CountAsync();
    }

    /// <inheritdoc />
    public async Task<int> GetProcessedPhotoCountByOwnerAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<MediaMetadata>()
            .InnerJoin<FileItem>((m, f) => m.FileId == f.Id && f.OwnerId == userId && !f.IsDeleted)
            .Where(m => m.Type == MediaType.Photo && m.IsProcessed)
            .CountAsync();
    }

    // ============ 重置操作 ============

    /// <inheritdoc />
    public async Task<int> ResetAIStatusForUserAsync(string userId, CancellationToken ct = default)
    {
        var userFileSubQuery = "SELECT Id FROM FileItems WHERE OwnerId = @userId AND IsDeleted = 0";

        // 用子查询更新 MediaMetadata，避免先加载全部 FileId 到内存
        var count = await _db.Ado.ExecuteCommandAsync(
            $"UPDATE MediaMetadata SET IsProcessed = 0, Tags = NULL, Faces = NULL WHERE Type = @photoType AND FileId IN ({userFileSubQuery})",
            new SugarParameter("@photoType", (int)MediaType.Photo),
            new SugarParameter("@userId", userId));

        // 删除人脸数据
        await _db.Ado.ExecuteCommandAsync(
            $"DELETE FROM Faces WHERE PhotoId IN ({userFileSubQuery})",
            new SugarParameter("@userId", userId));

        // 删除图像嵌入向量
        await _db.Ado.ExecuteCommandAsync(
            $"DELETE FROM ImageEmbeddings WHERE FileId IN ({userFileSubQuery})",
            new SugarParameter("@userId", userId));

        // 删除人物记录
        await _db.Deleteable<Person>()
            .Where(p => p.OwnerId == userId)
            .ExecuteCommandAsync();

        return count;
    }

    // ============ 批量处理/后台任务 ============

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPendingPhotosAsync(int batchSize, CancellationToken ct = default)
    {
        // 获取未处理的照片 FileId
        var pendingFileIds = await _db.Queryable<MediaMetadata>()
            .Where(m => m.Type == MediaType.Photo && !m.IsProcessed)
            .Select(m => m.FileId)
            .Take(batchSize)
            .ToListAsync();

        var files = await _db.Queryable<FileItem>()
            .Where(f => pendingFileIds.Contains(f.Id) && !f.IsDeleted)
            .ToListAsync();

        await LoadMediaMetadataBatch(files);
        return files;
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByOwnerWithEmbeddingAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<Face>()
            .InnerJoin<FileItem>((face, fi) => face.PhotoId == fi.Id && fi.OwnerId == userId)
            .Where(face => face.Embedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAsync(string personId, CancellationToken ct = default)
    {
        return await _db.Queryable<Person>().InSingleAsync(personId);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetOrphanedPersonsAsync(CancellationToken ct = default)
    {
        return await _db.Ado.SqlQueryAsync<Person>(
            "SELECT p.* FROM Persons p WHERE NOT EXISTS (SELECT 1 FROM Faces f WHERE f.PersonId = p.Id)");
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        // SqlSugar 每次操作自动提交，无需显式 SaveChanges
        await Task.CompletedTask;
    }

    // ============ 私有辅助方法 ============

    /// <summary>
    /// 批量加载 MediaMetadata 导航属性
    /// </summary>
    private async Task LoadMediaMetadataBatch(List<FileItem> files)
    {
        if (files.Count == 0) return;

        var fileIds = files.Select(f => f.Id).ToList();
        var metadataList = await _db.Queryable<MediaMetadata>()
            .Where(m => fileIds.Contains(m.FileId))
            .ToListAsync();
        var metaDict = metadataList.ToDictionary(m => m.FileId);
        foreach (var file in files)
        {
            if (metaDict.TryGetValue(file.Id, out var meta))
                file.MediaMetadata = meta;
        }
    }
}
