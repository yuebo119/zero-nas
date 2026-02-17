using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// AI 数据仓储实现
/// 封装 Faces、Persons、ImageEmbeddings 的数据访问
/// </summary>
public class AIRepository : IAIRepository
{
    private readonly AppDbContext _dbContext;

    public AIRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ============ 文件/照片查询 ============

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataAsync(string fileId)
    {
        return await _dbContext.FileItems
            .AsNoTracking()
            .Include(f => f.MediaMetadata)
            .FirstOrDefaultAsync(f => f.Id == fileId);
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileByIdAndOwnerAsync(string fileId, string userId)
    {
        return await _dbContext.FileItems
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<FileItem?> GetFileWithMetadataByIdAndOwnerAsync(string fileId, string userId)
    {
        return await _dbContext.FileItems
            .AsNoTracking()
            .Include(f => f.MediaMetadata)
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPhotosByIdsPagedAsync(List<string> photoIds, int page, int pageSize)
    {
        return await _dbContext.FileItems
            .AsNoTracking()
            .Include(f => f.MediaMetadata)
            .Where(f => photoIds.Contains(f.Id) && !f.IsDeleted)
            .OrderByDescending(f => f.MediaMetadata != null ? f.MediaMetadata.TakenAt : f.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<FileItem>> SearchPhotosByTagAsync(string userId, string query, int limit)
    {
        return await _dbContext.FileItems
            .AsNoTracking()
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId &&
                       !f.IsDeleted &&
                       f.MediaMetadata != null &&
                       f.MediaMetadata.Tags != null &&
                       f.MediaMetadata.Tags.Contains(query))
            .Take(limit)
            .ToListAsync();
    }

    // ============ 人物查询 ============

    /// <inheritdoc />
    public async Task<(List<Person> Items, int Total)> GetPersonsByOwnerPagedAsync(string userId, int page, int pageSize)
    {
        var query = _dbContext.Persons
            .AsNoTracking()
            .Where(p => p.OwnerId == userId)
            .OrderByDescending(p => p.UpdatedAt);

        var total = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByOwnerWithEmbeddingAsync(string ownerId)
    {
        return await _dbContext.Persons
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId && p.RepresentativeEmbedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetAllPersonsWithEmbeddingAsync()
    {
        return await _dbContext.Persons
            .AsNoTracking()
            .Where(p => p.RepresentativeEmbedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAndOwnerAsync(string personId, string userId)
    {
        return await _dbContext.Persons
            .FirstOrDefaultAsync(p => p.Id == personId && p.OwnerId == userId);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetPersonsByIdsAndOwnerAsync(string[] personIds, string userId)
    {
        return await _dbContext.Persons
            .Where(p => personIds.Contains(p.Id) && p.OwnerId == userId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public Task AddPersonAsync(Person person)
    {
        _dbContext.Persons.Add(person);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task RemovePersonsAsync(IEnumerable<Person> persons)
    {
        _dbContext.Persons.RemoveRange(persons);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<int> GetPersonCountByOwnerAsync(string userId)
    {
        return await _dbContext.Persons
            .Where(p => p.OwnerId == userId)
            .CountAsync();
    }

    // ============ 人脸查询 ============

    /// <inheritdoc />
    public Task AddFaceAsync(Face face)
    {
        _dbContext.Faces.Add(face);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByPersonIdAsync(string personId)
    {
        return await _dbContext.Faces
            .CountAsync(f => f.PersonId == personId);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetPhotoIdsByPersonIdAsync(string personId)
    {
        return await _dbContext.Faces
            .AsNoTracking()
            .Where(f => f.PersonId == personId)
            .Select(f => f.PhotoId)
            .Distinct()
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPersonIdsAsync(string[] personIds)
    {
        return await _dbContext.Faces
            .Where(f => personIds.Contains(f.PersonId!))
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByPhotoIdAsync(string photoId)
    {
        return await _dbContext.Faces
            .AsNoTracking()
            .Where(f => f.PhotoId == photoId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<int> GetFaceCountByOwnerAsync(string userId)
    {
        return await _dbContext.Faces
            .Include(f => f.Photo)
            .Where(f => f.Photo.OwnerId == userId)
            .CountAsync();
    }

    // ============ 图像嵌入 ============

    /// <inheritdoc />
    public async Task<ImageEmbedding?> GetImageEmbeddingByFileIdAsync(string fileId)
    {
        return await _dbContext.ImageEmbeddings
            .FirstOrDefaultAsync(e => e.FileId == fileId);
    }

    /// <inheritdoc />
    public Task AddImageEmbeddingAsync(ImageEmbedding embedding)
    {
        _dbContext.ImageEmbeddings.Add(embedding);
        return Task.CompletedTask;
    }

    // ============ AI 状态查询 ============

    /// <inheritdoc />
    public async Task<int> GetPhotoCountByOwnerAsync(string userId)
    {
        return await _dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId &&
                       !f.IsDeleted &&
                       f.MediaMetadata != null &&
                       f.MediaMetadata.Type == MediaType.Photo)
            .CountAsync();
    }

    /// <inheritdoc />
    public async Task<int> GetProcessedPhotoCountByOwnerAsync(string userId)
    {
        return await _dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId &&
                       !f.IsDeleted &&
                       f.MediaMetadata != null &&
                       f.MediaMetadata.Type == MediaType.Photo &&
                       f.MediaMetadata.IsProcessed)
            .CountAsync();
    }

    // ============ 重置操作 ============

    /// <inheritdoc />
    public async Task<int> ResetAIStatusForUserAsync(string userId)
    {
        // 获取用户所有照片的 FileId
        var photoFileIds = await _dbContext.FileItems
            .Where(f => f.OwnerId == userId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        // 重置 MediaMetadata
        var mediaMetadataToReset = await _dbContext.MediaMetadata
            .Where(m => photoFileIds.Contains(m.FileId) && m.Type == MediaType.Photo)
            .ToListAsync();

        var count = 0;
        foreach (var metadata in mediaMetadataToReset)
        {
            metadata.IsProcessed = false;
            metadata.Tags = null;
            metadata.Faces = null;
            _dbContext.Entry(metadata).State = EntityState.Modified;
            count++;
        }

        // 删除人脸数据
        var facesToDelete = await _dbContext.Faces
            .Include(f => f.Photo)
            .Where(f => f.Photo.OwnerId == userId)
            .ToListAsync();

        if (facesToDelete.Count > 0)
        {
            _dbContext.Faces.RemoveRange(facesToDelete);
        }

        // 删除图像嵌入向量
        var embeddingsToDelete = await _dbContext.ImageEmbeddings
            .Include(e => e.File)
            .Where(e => e.File.OwnerId == userId)
            .ToListAsync();

        if (embeddingsToDelete.Count > 0)
        {
            _dbContext.ImageEmbeddings.RemoveRange(embeddingsToDelete);
        }

        // 删除人物记录
        var personsToDelete = await _dbContext.Persons
            .Where(p => p.OwnerId == userId)
            .ToListAsync();

        if (personsToDelete.Count > 0)
        {
            _dbContext.Persons.RemoveRange(personsToDelete);
        }

        await _dbContext.SaveChangesAsync();

        return count;
    }

    // ============ 批量处理/后台任务 ============

    /// <inheritdoc />
    public async Task<List<FileItem>> GetPendingPhotosAsync(int batchSize)
    {
        return await _dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => !f.IsDeleted &&
                       f.MediaMetadata != null &&
                       f.MediaMetadata.Type == MediaType.Photo &&
                       !f.MediaMetadata.IsProcessed)
            .Take(batchSize)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<Face>> GetFacesByOwnerWithEmbeddingAsync(string userId)
    {
        return await _dbContext.Faces
            .Include(f => f.Photo)
            .Where(f => f.Photo.OwnerId == userId && f.Embedding != null)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<Person?> GetPersonByIdAsync(string personId)
    {
        return await _dbContext.Persons.FindAsync(personId);
    }

    /// <inheritdoc />
    public async Task<List<Person>> GetOrphanedPersonsAsync()
    {
        return await _dbContext.Persons
            .Where(p => !_dbContext.Faces.Any(f => f.PersonId == p.Id))
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
