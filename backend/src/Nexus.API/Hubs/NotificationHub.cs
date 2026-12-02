using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

// INotificationService, FileChangeType, NotificationLevel are defined in Nexus.Core.Interfaces

namespace Nexus.API.Hubs;

/// <summary>
/// 实时通知 Hub
/// 用于推送文件变更、上传进度、系统通知等实时消息
/// Requirements: 12.1, 12.2, 12.3, 12.4, 12.5
/// </summary>
[Authorize]
public class NotificationHub(
    ILogger<NotificationHub> logger,
    IPermissionService permissionService,
    IMetricsService? metricsService = null) : Hub
{
    private readonly ILogger<NotificationHub> _logger = logger;
    private readonly IPermissionService _permissionService = permissionService;
    private readonly IMetricsService? _metricsService = metricsService;

    // 连接 ID 到用户 ID 的映射（线程安全）
    private static readonly ConcurrentDictionary<string, string> ConnectionUserMap = new();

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
            ConnectionUserMap[Context.ConnectionId] = userId;

            // 自动订阅用户通知
            await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroupName(userId));

            // 管理员自动加入管理员组
            if (isAdmin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "admins");
            }
        }

        // 更新 SignalR 连接数指标
        _metricsService?.SetSignalRConnections("notification", ConnectionUserMap.Count);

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
        ConnectionUserMap.TryRemove(Context.ConnectionId, out _);

        // 更新 SignalR 连接数指标
        _metricsService?.SetSignalRConnections("notification", ConnectionUserMap.Count);

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 订阅文件夹变更通知
    /// Requirements: 12.1 - 支持客户端订阅指定文件夹的变更通知
    /// </summary>
    /// <param name="folderId">文件夹 ID，null 表示根目录</param>
    public async Task SubscribeToFolder(string? folderId)
    {
        if (!await CanReadFolderAsync(folderId))
        {
            await Clients.Caller.SendAsync("Error", new { Message = "无权订阅该文件夹" });
            return;
        }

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
            if (!await CanReadFolderAsync(folderId))
            {
                await Clients.Caller.SendAsync("Error", new { Message = "无权订阅该文件夹", FolderId = folderId });
                continue;
            }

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
            Context.ConnectionId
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
            Context.ConnectionId,
            UserId = userId,
            IsAdmin = isAdmin,
            ConnectedAt = DateTime.UtcNow
        });
    }

    private async Task<bool> CanReadFolderAsync(string? folderId)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return false;
        }

        // 根目录随用户隔离；具体文件夹必须持有读取权限，继承规则由权限服务统一裁决。
        if (string.IsNullOrEmpty(folderId))
        {
            return true;
        }

        var permission = await _permissionService.GetEffectiveFolderPermissionAsync(userId, folderId);
        return permission.HasFlag(ResourcePermission.Read);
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
/// 通知服务实现
/// 实时推送（SignalR）+ 站内通知持久化（落库失败不影响推送）
/// </summary>
public class NotificationService(
    IHubContext<NotificationHub> hubContext,
    ILogger<NotificationService> logger,
    INotificationRepository? notificationRepository = null) : INotificationService
{
    private readonly IHubContext<NotificationHub> _hubContext = hubContext;
    private readonly ILogger<NotificationService> _logger = logger;
    private readonly INotificationRepository? _notificationRepository = notificationRepository;

    /// <summary>
    /// 持久化站内通知（userId 为 null 表示广播）；失败只记日志，不阻塞实时推送
    /// </summary>
    private async Task PersistAsync(string? userId, string title, string message, string level)
    {
        if (_notificationRepository == null) return;

        try
        {
            await _notificationRepository.CreateAsync(new Nexus.Core.Entities.Notification
            {
                UserId = userId,
                Title = title,
                Message = message,
                Level = level,
                Category = "System"
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "站内通知落库失败（不影响实时推送）: Title={Title}", title);
        }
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

        await PersistAsync(userId, title, message, level.ToString());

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

        await PersistAsync(null, title, message, level.ToString());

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

        await PersistAsync(null, title, message, level.ToString());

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

