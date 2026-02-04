using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Nexus.API.Hubs;

/// <summary>
/// AI 处理实时通知 Hub
/// 用于推送 AI 照片处理进度、人物识别结果等实时消息
/// Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
/// </summary>
[Authorize]
public class AIProcessingHub : Hub
{
    private readonly ILogger<AIProcessingHub> _logger;

    // 连接 ID 到用户 ID 的映射
    private static readonly Dictionary<string, string> ConnectionUserMap = new();
    private static readonly object LockObj = new();

    public AIProcessingHub(ILogger<AIProcessingHub> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 客户端连接时调用
    /// 自动加入用户专属组
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();

        _logger.LogInformation("AI 处理 Hub 客户端连接: ConnectionId={ConnectionId}, UserId={UserId}",
            Context.ConnectionId, userId);

        if (!string.IsNullOrEmpty(userId))
        {
            // 记录连接映射
            lock (LockObj)
            {
                ConnectionUserMap[Context.ConnectionId] = userId;
            }

            // 自动加入用户专属组
            await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroupName(userId));
            
            // 发送连接成功确认
            await Clients.Caller.SendAsync("Connected", new
            {
                ConnectionId = Context.ConnectionId,
                UserId = userId,
                Timestamp = DateTime.UtcNow
            });
        }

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
            _logger.LogWarning(exception, "AI 处理 Hub 客户端异常断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }
        else
        {
            _logger.LogInformation("AI 处理 Hub 客户端断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }

        // 清理连接映射
        lock (LockObj)
        {
            ConnectionUserMap.Remove(Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 加入用户专属组
    /// Requirements: 8.1 - 支持客户端订阅 AI 处理进度
    /// </summary>
    /// <param name="userId">用户 ID</param>
    public async Task JoinUserGroup(string userId)
    {
        // 只允许加入自己的组
        var currentUserId = GetUserId();
        if (currentUserId != userId)
        {
            _logger.LogWarning("用户 {CurrentUserId} 尝试加入其他用户 {UserId} 的 AI 处理组", currentUserId, userId);
            await Clients.Caller.SendAsync("Error", new { Message = "无权加入其他用户的 AI 处理组" });
            return;
        }

        var groupName = GetUserGroupName(userId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 加入 AI 处理组: {UserId}", Context.ConnectionId, userId);

        // 确认加入成功
        await Clients.Caller.SendAsync("JoinedGroup", new
        {
            GroupName = groupName,
            UserId = userId,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 离开用户专属组
    /// </summary>
    /// <param name="userId">用户 ID</param>
    public async Task LeaveUserGroup(string userId)
    {
        var groupName = GetUserGroupName(userId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        _logger.LogDebug("客户端 {ConnectionId} 离开 AI 处理组: {UserId}", Context.ConnectionId, userId);

        // 确认离开成功
        await Clients.Caller.SendAsync("LeftGroup", new
        {
            GroupName = groupName,
            UserId = userId,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 心跳检测
    /// Requirements: 8.5 - 支持心跳检测以维持连接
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

        await Clients.Caller.SendAsync("ConnectionStatus", new
        {
            ConnectionId = Context.ConnectionId,
            UserId = userId,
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
    /// 获取用户组名
    /// </summary>
    private static string GetUserGroupName(string userId)
        => $"ai_processing:{userId}";
}


/// <summary>
/// AI 处理进度消息
/// Requirements: 8.1 - 定义处理进度消息类型
/// </summary>
public record AIProcessingProgress(
    string PhotoId,
    string PhotoName,
    int ProcessedCount,
    int TotalCount,
    int DetectedFaces,
    string[] NewPersonIds,
    string Status,
    string? Error
);

/// <summary>
/// AI 处理状态枚举
/// </summary>
public enum AIProcessingStatus
{
    /// <summary>
    /// 等待处理
    /// </summary>
    Pending,
    
    /// <summary>
    /// 正在处理
    /// </summary>
    Processing,
    
    /// <summary>
    /// 处理完成
    /// </summary>
    Completed,
    
    /// <summary>
    /// 处理出错
    /// </summary>
    Error
}

/// <summary>
/// AI 处理通知服务接口
/// 用于从服务层发送 AI 处理相关的实时通知
/// </summary>
public interface IAIProcessingNotificationService
{
    /// <summary>
    /// 通知处理开始
    /// Requirements: 8.1 - AI 开始处理照片时推送通知
    /// </summary>
    Task NotifyProcessingStartedAsync(string userId, int totalPhotos);

    /// <summary>
    /// 通知处理进度
    /// Requirements: 8.2 - 实时更新处理进度
    /// </summary>
    Task NotifyProcessingProgressAsync(string userId, AIProcessingProgress progress);

    /// <summary>
    /// 通知新人物被识别
    /// Requirements: 8.3 - 新的人物被识别时推送通知
    /// </summary>
    Task NotifyNewPersonDetectedAsync(string userId, string personId, string? personName, string coverPhotoUrl, int faceCount);

    /// <summary>
    /// 通知处理完成
    /// Requirements: 8.5 - 处理完成后自动刷新人物列表和统计数据
    /// </summary>
    Task NotifyProcessingCompletedAsync(string userId, int totalProcessed, int totalFaces, int totalPersons, int newPersons);

    /// <summary>
    /// 通知处理出错
    /// Requirements: 8.4 - 处理出错时实时显示错误通知
    /// </summary>
    Task NotifyProcessingErrorAsync(string userId, string photoId, string photoName, string error);

    /// <summary>
    /// 通知模型加载状态变更
    /// </summary>
    Task NotifyModelStatusChangedAsync(string userId, string modelName, bool isLoaded, string? error);
}

/// <summary>
/// AI 处理通知服务实现
/// </summary>
public class AIProcessingNotificationService : IAIProcessingNotificationService
{
    private readonly IHubContext<AIProcessingHub> _hubContext;
    private readonly ILogger<AIProcessingNotificationService> _logger;

    public AIProcessingNotificationService(
        IHubContext<AIProcessingHub> hubContext, 
        ILogger<AIProcessingNotificationService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyProcessingStartedAsync(string userId, int totalPhotos)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            TotalPhotos = totalPhotos,
            Status = AIProcessingStatus.Processing.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送 AI 处理开始通知: UserId={UserId}, TotalPhotos={TotalPhotos}",
            userId, totalPhotos);

        await _hubContext.Clients.Group(groupName).SendAsync("ProcessingStarted", notification);
    }

    public async Task NotifyProcessingProgressAsync(string userId, AIProcessingProgress progress)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            progress.PhotoId,
            progress.PhotoName,
            progress.ProcessedCount,
            progress.TotalCount,
            progress.DetectedFaces,
            progress.NewPersonIds,
            progress.Status,
            progress.Error,
            Progress = progress.TotalCount > 0 
                ? (double)progress.ProcessedCount / progress.TotalCount * 100 
                : 0,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送 AI 处理进度通知: UserId={UserId}, Progress={ProcessedCount}/{TotalCount}",
            userId, progress.ProcessedCount, progress.TotalCount);

        await _hubContext.Clients.Group(groupName).SendAsync("ProcessingProgress", notification);
    }

    public async Task NotifyNewPersonDetectedAsync(
        string userId, 
        string personId, 
        string? personName, 
        string coverPhotoUrl, 
        int faceCount)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            PersonId = personId,
            PersonName = personName,
            CoverPhotoUrl = coverPhotoUrl,
            FaceCount = faceCount,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送新人物识别通知: UserId={UserId}, PersonId={PersonId}, FaceCount={FaceCount}",
            userId, personId, faceCount);

        await _hubContext.Clients.Group(groupName).SendAsync("NewPersonDetected", notification);
    }

    public async Task NotifyProcessingCompletedAsync(
        string userId, 
        int totalProcessed, 
        int totalFaces, 
        int totalPersons, 
        int newPersons)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            TotalProcessed = totalProcessed,
            TotalFaces = totalFaces,
            TotalPersons = totalPersons,
            NewPersons = newPersons,
            Status = AIProcessingStatus.Completed.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送 AI 处理完成通知: UserId={UserId}, TotalProcessed={TotalProcessed}, NewPersons={NewPersons}",
            userId, totalProcessed, newPersons);

        await _hubContext.Clients.Group(groupName).SendAsync("ProcessingCompleted", notification);
    }

    public async Task NotifyProcessingErrorAsync(string userId, string photoId, string photoName, string error)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            PhotoId = photoId,
            PhotoName = photoName,
            Error = error,
            Status = AIProcessingStatus.Error.ToString(),
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送 AI 处理错误通知: UserId={UserId}, PhotoId={PhotoId}, Error={Error}",
            userId, photoId, error);

        await _hubContext.Clients.Group(groupName).SendAsync("ProcessingError", notification);
    }

    public async Task NotifyModelStatusChangedAsync(string userId, string modelName, bool isLoaded, string? error)
    {
        var groupName = GetUserGroupName(userId);
        var notification = new
        {
            ModelName = modelName,
            IsLoaded = isLoaded,
            Error = error,
            Timestamp = DateTime.UtcNow
        };

        _logger.LogDebug("发送模型状态变更通知: UserId={UserId}, ModelName={ModelName}, IsLoaded={IsLoaded}",
            userId, modelName, isLoaded);

        await _hubContext.Clients.Group(groupName).SendAsync("ModelStatusChanged", notification);
    }

    /// <summary>
    /// 获取用户组名
    /// </summary>
    private static string GetUserGroupName(string userId)
        => $"ai_processing:{userId}";
}

/// <summary>
/// AI 处理 Hub 扩展方法
/// 用于从服务层发送通知（保留向后兼容）
/// </summary>
public static class AIProcessingHubExtensions
{
    /// <summary>
    /// 通知处理进度
    /// </summary>
    public static async Task NotifyAIProcessingProgress(
        this IHubContext<AIProcessingHub> hubContext,
        string userId,
        AIProcessingProgress progress)
    {
        var groupName = $"ai_processing:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("ProcessingProgress", new
        {
            progress.PhotoId,
            progress.PhotoName,
            progress.ProcessedCount,
            progress.TotalCount,
            progress.DetectedFaces,
            progress.NewPersonIds,
            progress.Status,
            progress.Error,
            Progress = progress.TotalCount > 0 
                ? (double)progress.ProcessedCount / progress.TotalCount * 100 
                : 0,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 通知新人物被识别
    /// </summary>
    public static async Task NotifyNewPerson(
        this IHubContext<AIProcessingHub> hubContext,
        string userId,
        string personId,
        string? personName,
        string coverPhotoUrl,
        int faceCount)
    {
        var groupName = $"ai_processing:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("NewPersonDetected", new
        {
            PersonId = personId,
            PersonName = personName,
            CoverPhotoUrl = coverPhotoUrl,
            FaceCount = faceCount,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 通知处理完成
    /// </summary>
    public static async Task NotifyAIProcessingCompleted(
        this IHubContext<AIProcessingHub> hubContext,
        string userId,
        int totalProcessed,
        int totalFaces,
        int totalPersons,
        int newPersons)
    {
        var groupName = $"ai_processing:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("ProcessingCompleted", new
        {
            TotalProcessed = totalProcessed,
            TotalFaces = totalFaces,
            TotalPersons = totalPersons,
            NewPersons = newPersons,
            Status = AIProcessingStatus.Completed.ToString(),
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 通知处理错误
    /// </summary>
    public static async Task NotifyAIProcessingError(
        this IHubContext<AIProcessingHub> hubContext,
        string userId,
        string photoId,
        string photoName,
        string error)
    {
        var groupName = $"ai_processing:{userId}";
        await hubContext.Clients.Group(groupName).SendAsync("ProcessingError", new
        {
            PhotoId = photoId,
            PhotoName = photoName,
            Error = error,
            Status = AIProcessingStatus.Error.ToString(),
            Timestamp = DateTime.UtcNow
        });
    }
}
