using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 照片处理后台任务 - 处理新上传的照片，提取人脸和语义特征
/// 支持 SignalR 实时通知处理进度
/// Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
/// </summary>
public class PhotoProcessingJob
{
    private readonly ILogger<PhotoProcessingJob> _logger;
    private readonly IAIService _aiService;
    private readonly AppDbContext _dbContext;
    private readonly IAIProcessingNotifier? _notifier;

    public PhotoProcessingJob(
        ILogger<PhotoProcessingJob> logger,
        IAIService aiService,
        AppDbContext dbContext,
        IAIProcessingNotifier? notifier = null)
    {
        _logger = logger;
        _aiService = aiService;
        _dbContext = dbContext;
        _notifier = notifier;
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
    /// 支持 SignalR 实时通知处理进度
    /// Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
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
                .ToListAsync();
            
            _logger.LogInformation("找到 {Count} 张待处理照片", pendingPhotos.Count);
            
            if (pendingPhotos.Count == 0)
            {
                return;
            }
            
            // 获取用户 ID（假设同一批次的照片属于同一用户）
            var userId = pendingPhotos.First().OwnerId;
            var totalCount = pendingPhotos.Count;
            var processedCount = 0;
            var totalFaces = 0;
            var newPersonIds = new List<string>();
            
            // 通知处理开始
            if (_notifier != null)
            {
                await _notifier.NotifyProcessingStartedAsync(userId, totalCount);
            }
            
            foreach (var photo in pendingPhotos)
            {
                try
                {
                    // 处理照片前获取当前人物数量
                    var personCountBefore = await _dbContext.Persons
                        .Where(p => p.OwnerId == userId)
                        .CountAsync();
                    
                    await _aiService.ProcessNewPhotoAsync(photo.Id);
                    processedCount++;
                    
                    // 获取处理后的人脸数量
                    var facesInPhoto = await _dbContext.Faces
                        .Where(f => f.PhotoId == photo.Id)
                        .CountAsync();
                    totalFaces += facesInPhoto;
                    
                    // 检查是否有新人物被创建
                    var personCountAfter = await _dbContext.Persons
                        .Where(p => p.OwnerId == userId)
                        .CountAsync();
                    
                    var newPersonsInPhoto = new List<string>();
                    if (personCountAfter > personCountBefore)
                    {
                        // 获取新创建的人物 ID
                        var newPersons = await _dbContext.Faces
                            .Where(f => f.PhotoId == photo.Id && f.PersonId != null)
                            .Select(f => f.PersonId!)
                            .Distinct()
                            .ToListAsync();
                        
                        newPersonsInPhoto.AddRange(newPersons);
                        newPersonIds.AddRange(newPersons);
                    }
                    
                    // 发送处理进度通知
                    if (_notifier != null)
                    {
                        var progress = new AIProcessingProgressInfo(
                            PhotoId: photo.Id,
                            PhotoName: photo.Name,
                            ProcessedCount: processedCount,
                            TotalCount: totalCount,
                            DetectedFaces: facesInPhoto,
                            NewPersonIds: newPersonsInPhoto.ToArray(),
                            Status: "processing",
                            Error: null
                        );
                        
                        await _notifier.NotifyProcessingProgressAsync(userId, progress);
                        
                        // 如果有新人物，发送新人物通知
                        foreach (var personId in newPersonsInPhoto)
                        {
                            var person = await _dbContext.Persons.FindAsync(personId);
                            if (person != null)
                            {
                                var faceCount = await _dbContext.Faces
                                    .Where(f => f.PersonId == personId)
                                    .CountAsync();
                                
                                await _notifier.NotifyNewPersonDetectedAsync(
                                    userId,
                                    personId,
                                    person.Name,
                                    $"/api/ai/persons/{personId}/cover",
                                    faceCount
                                );
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "处理照片失败: {PhotoId}", photo.Id);
                    
                    // 发送错误通知
                    if (_notifier != null)
                    {
                        await _notifier.NotifyProcessingErrorAsync(
                            userId,
                            photo.Id,
                            photo.Name,
                            ex.Message
                        );
                    }
                    
                    // 继续处理下一张
                }
            }
            
            // 通知处理完成
            if (_notifier != null)
            {
                var totalPersons = await _dbContext.Persons
                    .Where(p => p.OwnerId == userId)
                    .CountAsync();
                
                await _notifier.NotifyProcessingCompletedAsync(
                    userId,
                    processedCount,
                    totalFaces,
                    totalPersons,
                    newPersonIds.Distinct().Count()
                );
            }
            
            _logger.LogInformation("批量处理完成，处理 {ProcessedCount} 张照片，检测 {TotalFaces} 个人脸，新增 {NewPersons} 个人物",
                processedCount, totalFaces, newPersonIds.Distinct().Count());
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
