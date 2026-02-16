namespace Nexus.Core.Interfaces;

/// <summary>
/// 通知服务接口
/// 用于从服务层发送实时通知（SignalR）
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// 通知文件夹内容变更
    /// </summary>
    Task NotifyFolderChangedAsync(string? folderId, FileChangeType changeType, object fileInfo);

    /// <summary>
    /// 通知上传进度
    /// </summary>
    Task NotifyUploadProgressAsync(string userId, string uploadId, string fileName, double progress, long uploadedBytes, long totalBytes);

    /// <summary>
    /// 通知上传完成
    /// </summary>
    Task NotifyUploadCompletedAsync(string userId, string uploadId, string fileName, object fileInfo);

    /// <summary>
    /// 通知上传失败
    /// </summary>
    Task NotifyUploadFailedAsync(string userId, string uploadId, string fileName, string error);

    /// <summary>
    /// 发送系统通知给指定用户
    /// </summary>
    Task NotifyUserAsync(string userId, string title, string message, NotificationLevel level = NotificationLevel.Info);

    /// <summary>
    /// 广播系统通知给所有管理员
    /// </summary>
    Task NotifyAdminsAsync(string title, string message, NotificationLevel level = NotificationLevel.Warning);

    /// <summary>
    /// 广播系统通知给所有用户
    /// </summary>
    Task BroadcastAsync(string title, string message, NotificationLevel level = NotificationLevel.Info);
}

/// <summary>
/// 文件变更类型
/// </summary>
public enum FileChangeType
{
    Created,
    Updated,
    Deleted,
    Moved,
    Renamed
}

/// <summary>
/// 通知级别
/// </summary>
public enum NotificationLevel
{
    Info,
    Success,
    Warning,
    Error
}
