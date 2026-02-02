using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 照片处理后台任务 - 处理新上传的照片，提取人脸和语义特征
/// </summary>
public class PhotoProcessingJob
{
    private readonly ILogger<PhotoProcessingJob> _logger;
    private readonly IAIService _aiService;
    private readonly AppDbContext _dbContext;

    public PhotoProcessingJob(
        ILogger<PhotoProcessingJob> logger,
        IAIService aiService,
        AppDbContext dbContext)
    {
        _logger = logger;
        _aiService = aiService;
        _dbContext = dbContext;
    }

    /// <summary>
    /// 处理单张照片
    /// </summary>
    public async Task ProcessPhotoAsync(string fileId)
    {
        _logger.LogInformation("开始处理照片: {FileId}", fileId);
        
        try
        {
            await _aiService.ProcessNewPhotoAsync(fileId);
            _logger.LogInformation("照片处理完成: {FileId}", fileId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "照片处理失败: {FileId}", fileId);
            throw;
        }
    }

    /// <summary>
    /// 批量处理未处理的照片
    /// </summary>
    public async Task ProcessPendingPhotosAsync(int batchSize = 10)
    {
        _logger.LogInformation("开始批量处理未处理的照片，批次大小: {BatchSize}", batchSize);
        
        try
        {
            // 获取未处理的照片
            var pendingPhotos = await _dbContext.FileItems
                .Include(f => f.MediaMetadata)
                .Where(f => !f.IsDeleted && 
                           f.MediaMetadata != null && 
                           f.MediaMetadata.Type == MediaType.Photo &&
                           !f.MediaMetadata.IsProcessed)
                .Take(batchSize)
                .Select(f => f.Id)
                .ToListAsync();
            
            _logger.LogInformation("找到 {Count} 张待处理照片", pendingPhotos.Count);
            
            foreach (var photoId in pendingPhotos)
            {
                try
                {
                    await _aiService.ProcessNewPhotoAsync(photoId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "处理照片失败: {PhotoId}", photoId);
                    // 继续处理下一张
                }
            }
            
            _logger.LogInformation("批量处理完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "批量处理照片失败");
            throw;
        }
    }

    /// <summary>
    /// 重新聚类所有人脸
    /// </summary>
    public async Task ReclusterFacesAsync(string userId)
    {
        _logger.LogInformation("开始重新聚类用户 {UserId} 的人脸", userId);
        
        try
        {
            // 获取用户所有照片的人脸
            var faces = await _dbContext.Faces
                .Include(f => f.Photo)
                .Where(f => f.Photo.OwnerId == userId && f.Embedding != null)
                .ToListAsync();
            
            if (faces.Count == 0)
            {
                _logger.LogInformation("没有找到人脸数据");
                return;
            }
            
            // 转换为 FaceEmbedding 列表
            var faceEmbeddings = faces
                .Select(f => new FaceEmbedding(
                    f.PhotoId,
                    System.Text.Json.JsonSerializer.Deserialize<float[]>(f.Embedding!) ?? Array.Empty<float>()
                ))
                .Where(f => f.Embedding.Length > 0)
                .ToList();
            
            // 执行聚类
            var personIds = await _aiService.ClusterFacesAsync(faceEmbeddings);
            
            // 更新人脸的 PersonId
            for (int i = 0; i < faces.Count; i++)
            {
                if (i < personIds.Length && !string.IsNullOrEmpty(personIds[i]))
                {
                    faces[i].PersonId = personIds[i];
                }
            }
            
            await _dbContext.SaveChangesAsync();
            
            _logger.LogInformation("人脸聚类完成，共处理 {Count} 个人脸", faces.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "人脸聚类失败");
            throw;
        }
    }

    /// <summary>
    /// 清理孤立的人物记录
    /// </summary>
    public async Task CleanupOrphanedPersonsAsync()
    {
        _logger.LogInformation("开始清理孤立的人物记录");
        
        try
        {
            // 找出没有关联人脸的人物
            var orphanedPersons = await _dbContext.Persons
                .Where(p => !_dbContext.Faces.Any(f => f.PersonId == p.Id))
                .ToListAsync();
            
            if (orphanedPersons.Count > 0)
            {
                _dbContext.Persons.RemoveRange(orphanedPersons);
                await _dbContext.SaveChangesAsync();
                
                _logger.LogInformation("清理了 {Count} 个孤立的人物记录", orphanedPersons.Count);
            }
            else
            {
                _logger.LogInformation("没有孤立的人物记录需要清理");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "清理孤立人物记录失败");
            throw;
        }
    }
}
