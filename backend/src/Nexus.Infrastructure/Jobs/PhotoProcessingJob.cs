using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 照片处理后台任务 - 处理新上传的照片，提取人脸和语义特征
/// 支持 SignalR 实时通知处理进度
/// Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
/// </summary>
public class PhotoProcessingJob(
    ILogger<PhotoProcessingJob> logger,
    IAIService aiService,
    IAIRepository aiRepository,
    IAIProcessingNotifier? notifier = null)
{
    private readonly ILogger<PhotoProcessingJob> _logger = logger;
    private readonly IAIService _aiService = aiService;
    private readonly IAIRepository _aiRepository = aiRepository;
    private readonly IAIProcessingNotifier? _notifier = notifier;

    /// <summary>
    /// 处理单张照片
    /// </summary>
    public async Task ProcessPhotoAsync(string fileId, CancellationToken ct = default)
    {
        _logger.LogInformation("开始处理照片: {FileId}", fileId);

        try
        {
            await _aiService.ProcessNewPhotoAsync(fileId, ct);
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
    public async Task ProcessPendingPhotosAsync(int batchSize = 10, CancellationToken ct = default)
    {
        // 模型全缺时直接返回，不取照片。
        // 取出来也只能逐张跳过，而 ProcessNewPhotoAsync 在跳过时不会把
        // IsProcessed 置位，于是下一分钟又取到同一批，形成无限空转
        // （实测：同一批 10 张照片被反复处理 4 轮以上）。
        // 保持 pending 状态，模型装好后下一轮自然补处理。
        if (!_aiService.IsPhotoProcessingAvailable)
        {
            _logger.LogDebug("AI 模型未就绪，跳过本轮照片处理（照片保持待处理状态）");
            return;
        }

        _logger.LogInformation("开始批量处理未处理的照片，批次大小: {BatchSize}", batchSize);
        
        try
        {
            // 获取未处理的照片
            var pendingPhotos = await _aiRepository.GetPendingPhotosAsync(batchSize);
            
            _logger.LogInformation("找到 {Count} 张待处理照片", pendingPhotos.Count);
            
            if (pendingPhotos.Count == 0)
            {
                return;
            }
            
            // 待处理集合是全库取出的，一批里可能混有多个用户的照片：
            // 通知与统计必须按每张照片自己的 OwnerId 归集，不能取 First().OwnerId
            // 代表整批（那会把他人新人物名称/封面推给第一个用户，完成数也只归属他）。
            var ownerStats = new Dictionary<string, (int Processed, int Faces, HashSet<string> NewPersonIds)>();

            // 通知处理开始（按用户分别通知各自本批的照片数）
            if (_notifier != null)
            {
                foreach (var group in pendingPhotos.GroupBy(p => p.OwnerId))
                {
                    await _notifier.NotifyProcessingStartedAsync(group.Key, group.Count());
                }
            }
            
            foreach (var photo in pendingPhotos)
            {
                // 批处理是逐张串行推理，取消要按张生效
                ct.ThrowIfCancellationRequested();

                var ownerId = photo.OwnerId;

                try
                {
                    await _aiService.ProcessNewPhotoAsync(photo.Id, ct);
                    var (ownerProcessed, ownerFacesCount, ownerNewPersons) = ownerStats.TryGetValue(ownerId, out var existing)
                        ? existing
                        : (0, 0, new HashSet<string>());
                    ownerProcessed++;
                    var totalCount = pendingPhotos.Count(p => p.OwnerId == ownerId);
                    
                    // 一次查询获取该照片的所有人脸信息（替代 3 次独立查询）
                    var faceList = await _aiRepository.GetFacesByPhotoIdAsync(photo.Id);
                    var facesInPhoto = faceList.Count;
                    ownerFacesCount += facesInPhoto;
                    
                    // 检测新人物：不在本用户已知集合中的 PersonId 即为新增
                    var personIdsInPhoto = faceList
                        .Where(f => f.PersonId != null)
                        .Select(f => f.PersonId!)
                        .Distinct()
                        .ToList();
                    
                    var newPersonsInPhoto = personIdsInPhoto
                        .Where(pid => ownerNewPersons.Add(pid))
                        .ToList();
                    ownerStats[ownerId] = (ownerProcessed, ownerFacesCount, ownerNewPersons);
                    
                    // 发送处理进度通知
                    if (_notifier != null)
                    {
                        var progress = new AIProcessingProgressInfo(
                            PhotoId: photo.Id,
                            PhotoName: photo.Name,
                            ProcessedCount: ownerProcessed,
                            TotalCount: totalCount,
                            DetectedFaces: facesInPhoto,
                            NewPersonIds: [.. newPersonsInPhoto],
                            Status: "processing",
                            Error: null
                        );
                        
                        await _notifier.NotifyProcessingProgressAsync(ownerId, progress);
                        
                        // 如果有新人物，发送新人物通知
                        foreach (var personId in newPersonsInPhoto)
                        {
                            var person = await _aiRepository.GetPersonByIdAsync(personId);
                            if (person != null)
                            {
                                var faceCountForPerson = faceList.Count(f => f.PersonId == personId);
                                
                                await _notifier.NotifyNewPersonDetectedAsync(
                                    ownerId,
                                    personId,
                                    person.Name,
                                    $"/api/ai/persons/{personId}/cover",
                                    faceCountForPerson
                                );
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "处理照片失败: {PhotoId}", photo.Id);
                    
                    // 发送错误通知（发给该照片的所有者）
                    if (_notifier != null)
                    {
                        await _notifier.NotifyProcessingErrorAsync(
                            ownerId,
                            photo.Id,
                            photo.Name,
                            ex.Message
                        );
                    }
                    
                    // 继续处理下一张
                }
            }
            
            // 通知处理完成（按用户分别汇总本批结果）
            if (_notifier != null)
            {
                foreach (var (ownerId, stats) in ownerStats)
                {
                    var totalPersons = await _aiRepository.GetPersonCountByOwnerAsync(ownerId);
                    
                    await _notifier.NotifyProcessingCompletedAsync(
                        ownerId,
                        stats.Processed,
                        stats.Faces,
                        totalPersons,
                        stats.NewPersonIds.Count
                    );
                }
            }
            
            _logger.LogInformation("批量处理完成，共 {TotalProcessed} 张照片，检测 {TotalFaces} 个人脸，新增 {NewPersons} 个人物",
                ownerStats.Values.Sum(s => s.Processed),
                ownerStats.Values.Sum(s => s.Faces),
                ownerStats.Values.Sum(s => s.NewPersonIds.Count));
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
    public async Task ReclusterFacesAsync(string userId, CancellationToken ct = default)
    {
        _logger.LogInformation("开始重新聚类用户 {UserId} 的人脸", userId);
        
        try
        {
            // 获取用户所有照片的人脸
            var faces = await _aiRepository.GetFacesByOwnerWithEmbeddingAsync(userId);
            
            if (faces.Count == 0)
            {
                _logger.LogInformation("没有找到人脸数据");
                return;
            }
            
            // 转换为 FaceEmbedding 列表
            var faceEmbeddings = faces
                .Select(f => new FaceEmbedding(
                    f.PhotoId,
                    System.Text.Json.JsonSerializer.Deserialize<float[]>(f.Embedding!) ?? []
                ))
                .Where(f => f.Embedding.Length > 0)
                .ToList();
            
            // 执行聚类
            // 聚类是 CPU 密集的全量计算，取消要落在它之前
            ct.ThrowIfCancellationRequested();
            var personIds = await _aiService.ClusterFacesAsync(faceEmbeddings, userId);
            
            // 更新人脸的 PersonId
            for (int i = 0; i < faces.Count; i++)
            {
                if (i < personIds.Length && !string.IsNullOrEmpty(personIds[i]))
                {
                    faces[i].PersonId = personIds[i];
                }
            }
            
            // 写回前再确认一次：避免客户端已断开仍提交一次大批量更新
            ct.ThrowIfCancellationRequested();
            await _aiRepository.UpdateFacesAsync(faces);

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
            var orphanedPersons = await _aiRepository.GetOrphanedPersonsAsync();
            
            if (orphanedPersons.Count > 0)
            {
                await _aiRepository.RemovePersonsAsync(orphanedPersons);
                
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
