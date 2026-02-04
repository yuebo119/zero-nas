namespace Nexus.Core.Interfaces;

/// <summary>
/// AI 处理进度通知接口
/// 用于在 Infrastructure 层发送 AI 处理相关的实时通知
/// Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
/// </summary>
public interface IAIProcessingNotifier
{
    /// <summary>
    /// 通知处理开始
    /// Requirements: 8.1 - AI 开始处理照片时推送通知
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="totalPhotos">总照片数</param>
    Task NotifyProcessingStartedAsync(string userId, int totalPhotos);

    /// <summary>
    /// 通知处理进度
    /// Requirements: 8.2 - 实时更新处理进度
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="progress">处理进度信息</param>
    Task NotifyProcessingProgressAsync(string userId, AIProcessingProgressInfo progress);

    /// <summary>
    /// 通知新人物被识别
    /// Requirements: 8.3 - 新的人物被识别时推送通知
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="personId">人物 ID</param>
    /// <param name="personName">人物名称</param>
    /// <param name="coverPhotoUrl">封面照片 URL</param>
    /// <param name="faceCount">人脸数量</param>
    Task NotifyNewPersonDetectedAsync(string userId, string personId, string? personName, string coverPhotoUrl, int faceCount);

    /// <summary>
    /// 通知处理完成
    /// Requirements: 8.5 - 处理完成后自动刷新人物列表和统计数据
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="totalProcessed">总处理数</param>
    /// <param name="totalFaces">总人脸数</param>
    /// <param name="totalPersons">总人物数</param>
    /// <param name="newPersons">新人物数</param>
    Task NotifyProcessingCompletedAsync(string userId, int totalProcessed, int totalFaces, int totalPersons, int newPersons);

    /// <summary>
    /// 通知处理出错
    /// Requirements: 8.4 - 处理出错时实时显示错误通知
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="photoId">照片 ID</param>
    /// <param name="photoName">照片名称</param>
    /// <param name="error">错误信息</param>
    Task NotifyProcessingErrorAsync(string userId, string photoId, string photoName, string error);
}

/// <summary>
/// AI 处理进度信息
/// </summary>
public record AIProcessingProgressInfo(
    string PhotoId,
    string PhotoName,
    int ProcessedCount,
    int TotalCount,
    int DetectedFaces,
    string[] NewPersonIds,
    string Status,
    string? Error
);
