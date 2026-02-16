using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Nexus.Core.Interfaces;

namespace Nexus.API.Hubs;

/// <summary>
/// 实时通知 Hub
/// 用于推送文件变更、上传进度、系统通知等实时消息
/// Requirements: 12.1, 12.2, 12.3, 12.4, 12.5
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    private readonly ILogger<NotificationHub> _logger;
    private readonly IMetricsService? _metricsService;

    // 连接 ID 到用户 ID 的映射
    private static readonly Dictionary<string, string> ConnectionUserMap = new();
    private static readonly object LockObj = new();

    public NotificationHub(ILogger<NotificationHub> logger, IMetricsService? metricsService = null)
    {
        _logger = logger;
        _metricsService = metricsService;
    }

    /// <summary>
    /// 客户端连接时调用
    /// 自动订阅用户通知组，管理员自动加入管理员组
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();

        _logger.LogInformation("客户端连接: ConnectionId={ConnectionId}, UserId={UserId}, IsAdmin={IsAdmin}",
            Context.ConnectionId, userId, isAdmin);

        if (!string.IsNullOrEmpty(userId))
        {
            // 记录连接映射
            lock (LockObj)
            {
                ConnectionUserMap[Context.ConnectionId] = userId;
            }

            // 自动订阅用户通知
            await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroupName(userId));

            // 管理员自动加入管理员组
            if (isAdmin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "admins");
            }
        }

        // 更新 SignalR 连接数指标
        int connectionCount;
        lock (LockObj)
        {
            connectionCount = ConnectionUserMap.Count;
        }
        _metricsService?.SetSignalRConnections("notification", connectionCount);

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// 客户端断开连接时调用
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();

        if (exception != null)
        {
            _logger.LogWarning(exception, "客户端异常断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }
        else
        {
            _logger.LogInformation("客户端断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }

        // 清理连接映射
        lock (LockObj)
        {
            ConnectionUserMap.Remove(Context.ConnectionId);
        }

        // 更新 SignalR 连接数指标
        int connectionCount;
        lock (LockObj)
        {
            connectionCount = ConnectionUserMap.Count;
        }
        _metricsService?.SetSignalRConnections("notification", connectionCount);

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 订阅文件夹变更通知
    /// Requirements: 12.1 - 支持客户端订阅指定文件夹的变更通知
    /// </summary>
    /// <param name="folderId">文件夹 ID，null 表示根目录</param>
    public async Task SubscribeToFolder(string? folderId)
    {
        var groupName = GetFolderGroupName(folderId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 订阅文件夹: {FolderId}", Context.ConnectionId, folderId ?? "root");

        // 确认订阅成功
        await Clients.Caller.SendAsync("SubscriptionConfirmed", new
        {
            Type = "folder",
            Id = folderId ?? "root",
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 取消订阅文件夹变更通知
    /// </summary>
    /// <param name="folderId">文件夹 ID，null 表示根目录</param>
    public async Task UnsubscribeFromFolder(string? folderId)
    {
        var groupName = GetFolderGroupName(folderId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 取消订阅文件夹: {FolderId}", Context.ConnectionId, folderId ?? "root");

        // 确认取消订阅
        await Clients.Caller.SendAsync("UnsubscriptionConfirmed", new
        {
            Type = "folder",
            Id = folderId ?? "root",
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 批量订阅多个文件夹
    /// </summary>
    /// <param name="folderIds">文件夹 ID 列表</param>
    public async Task SubscribeToFolders(string[] folderIds)
    {
        foreach (var folderId in folderIds)
        {
            var groupName = GetFolderGroupName(folderId);
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }

        _logger.LogDebug("客户端 {ConnectionId} 批量订阅 {Count} 个文件夹", Context.ConnectionId, folderIds.Length);

        await Clients.Caller.SendAsync("BatchSubscriptionConfirmed", new
        {
            Type = "folders",
            Count = folderIds.Length,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 订阅用户通知
    /// </summary>
    /// <param name="userId">用户 ID</param>
    public async Task SubscribeToUser(string userId)
    {
        // 只允许订阅自己的通知
        var currentUserId = GetUserId();
        if (currentUserId != userId && !IsAdmin())
        {
            _logger.LogWarning("用户 {CurrentUserId} 尝试订阅其他用户 {UserId} 的通知", currentUserId, userId);
            await Clients.Caller.SendAsync("Error", new { Message = "无权订阅其他用户的通知" });
            return;
        }

        var groupName = GetUserGroupName(userId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 订阅用户通知: {UserId}", Context.ConnectionId, userId);
    }

    /// <summary>
    /// 取消订阅用户通知
    /// </summary>
    /// <param name="userId">用户 ID</param>
    public async Task UnsubscribeFromUser(string userId)
    {
        var groupName = GetUserGroupName(userId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 取消订阅用户通知: {UserId}", Context.ConnectionId, userId);
    }

    /// <summary>
    /// 心跳检测
    /// Requirements: 12.5 - 支持心跳检测以维持连接
    /// </summary>
    public async Task Ping()
    {
        await Clients.Caller.SendAsync("Pong", new
        {
            Timestamp = DateTime.UtcNow,
            ConnectionId = Context.ConnectionId
        });
    }

    /// <summary>
    /// 获取当前连接状态
    /// </summary>
    public async Task GetConnectionStatus()
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();

        await Clients.Caller.SendAsync("ConnectionStatus", new
        {
            ConnectionId = Context.ConnectionId,
            UserId = userId,
            IsAdmin = isAdmin,
            ConnectedAt = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string? GetUserId()
    {
        return Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// 检查当前用户是否为管理员
    /// </summary>
    private bool IsAdmin()
    {
        var role = Context.User?.FindFirst(ClaimTypes.Role)?.Value;
        return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 获取文件夹组名
    /// </summary>
    private static string GetFolderGroupName(string? folderId)
        => $"folder:{folderId ?? "root"}";

    /// <summary>
    /// 获取用户组名
    /// </summary>
    private static string GetUserGroupName(string userId)
        => $"user:{userId}";
}

/// <summary>
/// 通知服务接口
/// 用于从服务层发送实时通知
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// 通知文件夹内容变更
    /// Requirements: 12.2 - 文件被创建、修改或删除时向订阅者推送变更事件
    /// </summary>
    Task NotifyFolderChangedAsync(string? folderId, FileChangeType changeType, object fileInfo);

    /// <summary>
    /// 通知上传进度
    /// Requirements: 12.3 - 文件上传进行中时推送上传进度更新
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
    /// Requirements: 12.4 - 系统资源告警时向管理员推送系统通知
    /// </summary>
    Task NotifyAdminsAsync(string title, string message, NotificationLevel level = NotificationLevel.Warning);

    /// <summary>
    /// 广播系统通知给所有用户
    /// </summary>
    Task BroadcastAsync(string title, string message, NotificationLevel level = NotificationLevel.Info);
}

/// <summary>
/// 通知服务实现
/// </summary>
public class NotificationService : INotificationService
{
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(IHubContext<NotificationHub> hubContext, ILogger<NotificationService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyFolderChangedAsync(string? folderId, FileChangeType changeType, object fileInfo)
    {
        var groupName = $"folder:{folderId ?? "root"}";
        var notification = new
        {
            FolderId = folderId,
            ChangeType = changeType.ToString(),
            File = fileInfo,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送文件夹变更通知: FolderId={FolderId}, ChangeType={ChangeType}",
            folderId ?? "root", changeType);

        await _hubContext.Clients.Group(groupName).SendAsync("FolderChanged", notification);
    }

    public async Task NotifyUploadProgressAsync(string userId, string uploadId, string fileName, double progress, long uploadedBytes, long totalBytes)
    {
        var groupName = $"user:{userId}";
        var notification = new
        {
            UploadId = uploadId,
            FileName = fileName,
            Progress = progress,
            UploadedBytes = uploadedBytes,
            TotalBytes = totalBytes,
            Timestamp = DateTime.UtcNow
        };

        await _hubContext.Clients.Group(groupName).SendAsync("UploadProgress", notification);
    }

    public async Task NotifyUploadCompletedAsync(string userId, string uploadId, string fileName, object fileInfo)
    {
        var groupName = $"user:{userId}";
        var notification = new
        {
            UploadId = uploadId,
            FileName = fileName,
            File = fileInfo,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送上传完成通知: UserId={UserId}, FileName={FileName}", userId, fileName);

        await _hubContext.Clients.Group(groupName).SendAsync("UploadCompleted", notification);
    }

    public async Task NotifyUploadFailedAsync(string userId, string uploadId, string fileName, string error)
    {
        var groupName = $"user:{userId}";
        var notification = new
        {
            UploadId = uploadId,
            FileName = fileName,
            Error = error,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送上传失败通知: UserId={UserId}, FileName={FileName}, Error={Error}",
            userId, fileName, error);

        await _hubContext.Clients.Group(groupName).SendAsync("UploadFailed", notification);
    }

    public async Task NotifyUserAsync(string userId, string title, string message, NotificationLevel level = NotificationLevel.Info)
    {
        var groupName = $"user:{userId}";
        var notification = new
        {
            Title = title,
            Message = message,
            Level = level.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送用户通知: UserId={UserId}, Title={Title}, Level={Level}",
            userId, title, level);

        await _hubContext.Clients.Group(groupName).SendAsync("SystemNotification", notification);
    }

    public async Task NotifyAdminsAsync(string title, string message, NotificationLevel level = NotificationLevel.Warning)
    {
        var notification = new
        {
            Title = title,
            Message = message,
            Level = level.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送管理员通知: Title={Title}, Level={Level}", title, level);

        await _hubContext.Clients.Group("admins").SendAsync("SystemNotification", notification);
    }

    public async Task BroadcastAsync(string title, string message, NotificationLevel level = NotificationLevel.Info)
    {
        var notification = new
        {
            Title = title,
            Message = message,
            Level = level.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("广播系统通知: Title={Title}, Level={Level}", title, level);

        await _hubContext.Clients.All.SendAsync("SystemNotification", notification);
    }
}

/// <summary>
/// 通知 Hub 扩展方法（保留向后兼容）
/// 用于从服务层发送通知
/// </summary>
public static class NotificationHubExtensions
{
    /// <summary>
    /// 通知文件夹内容变更
    /// </summary>
    public static async Task NotifyFolderChanged(
        this IHubContext<NotificationHub> hubContext,
        string? folderId,
        FileChangeType changeType,
        object fileInfo)
    {
        var groupName = $"folder:{folderId ?? "root"}";
        await hubContext.Clients.Group(groupName).SendAsync("FolderChanged", new
        {
            FolderId = folderId,
            ChangeType = changeType.ToString(),
            File = fileInfo,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 通知上传进度
    /// </summary>
    public static async Task NotifyUploadProgress(
        this IHubContext<NotificationHub> hubContext,
        string userId,
        string uploadId,
        string fileName,
        double progress)
    {
        var groupName = $"user:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("UploadProgress", new
        {
            UploadId = uploadId,
            FileName = fileName,
            Progress = progress,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 发送系统通知
    /// </summary>
    public static async Task NotifySystem(
        this IHubContext<NotificationHub> hubContext,
        string userId,
        string title,
        string message,
        NotificationLevel level = NotificationLevel.Info)
    {
        var groupName = $"user:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("SystemNotification", new
        {
            Title = title,
            Message = message,
            Level = level.ToString(),
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 广播系统通知给所有管理员
    /// </summary>
    public static async Task NotifyAdmins(
        this IHubContext<NotificationHub> hubContext,
        string title,
        string message,
        NotificationLevel level = NotificationLevel.Warning)
    {
        await hubContext.Clients.Group("admins").SendAsync("SystemNotification", new
        {
            Title = title,
            Message = message,
            Level = level.ToString(),
            Timestamp = DateTime.UtcNow
        });
    }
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
