using Nexus.API.Hubs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Services;

/// <summary>
/// AI 处理通知器实现
/// 将 Core 层的通知接口桥接到 SignalR Hub
/// </summary>
public class AIProcessingNotifier : IAIProcessingNotifier
{
    private readonly IAIProcessingNotificationService _notificationService;

    public AIProcessingNotifier(IAIProcessingNotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task NotifyProcessingStartedAsync(string userId, int totalPhotos)
    {
        await _notificationService.NotifyProcessingStartedAsync(userId, totalPhotos);
    }

    public async Task NotifyProcessingProgressAsync(string userId, AIProcessingProgressInfo progress)
    {
        var hubProgress = new AIProcessingProgress(
            progress.PhotoId,
            progress.PhotoName,
            progress.ProcessedCount,
            progress.TotalCount,
            progress.DetectedFaces,
            progress.NewPersonIds,
            progress.Status,
            progress.Error
        );
        
        await _notificationService.NotifyProcessingProgressAsync(userId, hubProgress);
    }

    public async Task NotifyNewPersonDetectedAsync(
        string userId, 
        string personId, 
        string? personName, 
        string coverPhotoUrl, 
        int faceCount)
    {
        await _notificationService.NotifyNewPersonDetectedAsync(
            userId, personId, personName, coverPhotoUrl, faceCount);
    }

    public async Task NotifyProcessingCompletedAsync(
        string userId, 
        int totalProcessed, 
        int totalFaces, 
        int totalPersons, 
        int newPersons)
    {
        await _notificationService.NotifyProcessingCompletedAsync(
            userId, totalProcessed, totalFaces, totalPersons, newPersons);
    }

    public async Task NotifyProcessingErrorAsync(
        string userId, 
        string photoId, 
        string photoName, 
        string error)
    {
        await _notificationService.NotifyProcessingErrorAsync(userId, photoId, photoName, error);
    }
}
