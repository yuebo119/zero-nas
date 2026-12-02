using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Hubs;

/// <summary>
/// 备份 Hub 客户端接口
/// 定义服务器可以调用的客户端方法
/// 需求: 3.6
/// </summary>
public interface IBackupHubClient
{
    /// <summary>
    /// 备份进度更新
    /// </summary>
    /// <param name="progress">进度信息</param>
    Task OnBackupProgressUpdate(BackupProgressDto progress);
    
    /// <summary>
    /// 备份完成
    /// </summary>
    /// <param name="result">备份结果</param>
    Task OnBackupCompleted(BackupResultDto result);
    
    /// <summary>
    /// 备份失败
    /// </summary>
    /// <param name="error">错误信息</param>
    Task OnBackupFailed(BackupErrorDto error);
    
    /// <summary>
    /// 恢复进度更新
    /// </summary>
    /// <param name="progress">进度信息</param>
    Task OnRestoreProgressUpdate(RestoreProgressDto progress);
    
    /// <summary>
    /// 恢复完成
    /// </summary>
    /// <param name="result">恢复结果</param>
    Task OnRestoreCompleted(RestoreResultDto result);
    
    /// <summary>
    /// 恢复失败
    /// </summary>
    /// <param name="error">错误信息</param>
    Task OnRestoreFailed(RestoreErrorDto error);
    
    /// <summary>
    /// 执行日志条目
    /// </summary>
    /// <param name="entry">日志条目</param>
    Task OnLogEntry(ExecutionLogEntryDto entry);

    /// <summary>
    /// 订阅或操作被拒绝时通知调用者。
    /// </summary>
    Task Error(string message);
}

/// <summary>
/// 备份 SignalR Hub
/// 用于实时推送备份/恢复任务的进度更新
/// 需求: 3.6
/// </summary>
[Authorize]
public class BackupHub(
    ILogger<BackupHub> logger,
    IBackupProgressService progressService,
    IPermissionService permissionService) : Hub<IBackupHubClient>
{
    private readonly ILogger<BackupHub> _logger = logger;
    private readonly IBackupProgressService _progressService = progressService;
    private readonly IPermissionService _permissionService = permissionService;

    // 连接 ID 到用户 ID 的映射（线程安全）
    private static readonly ConcurrentDictionary<string, string> ConnectionUserMap = new();
    // 连接 ID 到订阅任务的映射
    private static readonly ConcurrentDictionary<string, HashSet<string>> ConnectionTaskSubscriptions = new();

    /// <summary>
    /// 客户端连接时调用
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();

        _logger.LogInformation(
            "备份 Hub 客户端连接: ConnectionId={ConnectionId}, UserId={UserId}",
            Context.ConnectionId, userId);

        if (!string.IsNullOrEmpty(userId))
        {
            ConnectionUserMap[Context.ConnectionId] = userId;
            ConnectionTaskSubscriptions[Context.ConnectionId] = [];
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
            _logger.LogWarning(exception,
                "备份 Hub 客户端异常断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }
        else
        {
            _logger.LogInformation(
                "备份 Hub 客户端断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }

        // 清理连接映射和订阅
        ConnectionUserMap.TryRemove(Context.ConnectionId, out _);

        if (ConnectionTaskSubscriptions.TryRemove(Context.ConnectionId, out var subscriptions))
        {
            foreach (var taskId in subscriptions)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetTaskGroupName(taskId));
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 订阅任务进度更新
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    public async Task SubscribeToTask(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("订阅任务时任务 ID 为空: ConnectionId={ConnectionId}", Context.ConnectionId);
            return;
        }

        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)
            || !await _permissionService.HasFeaturePermissionAsync(userId, FeaturePermission.BackupView))
        {
            await Clients.Caller.Error("无权订阅备份任务");
            return;
        }

        var groupName = GetTaskGroupName(taskId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

        // 记录订阅
        if (ConnectionTaskSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
        {
            lock (subscriptions) { subscriptions.Add(taskId); }
        }

        _logger.LogDebug(
            "客户端订阅任务: ConnectionId={ConnectionId}, TaskId={TaskId}",
            Context.ConnectionId, taskId);

        // 如果任务正在运行，立即发送当前进度
        var currentProgress = _progressService.GetProgress(taskId);
        if (currentProgress != null)
        {
            await Clients.Caller.OnBackupProgressUpdate(currentProgress);
        }
    }

    /// <summary>
    /// 取消订阅任务进度更新
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    public async Task UnsubscribeFromTask(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return;
        }

        var groupName = GetTaskGroupName(taskId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

        // 移除订阅记录
        if (ConnectionTaskSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
        {
            lock (subscriptions) { subscriptions.Remove(taskId); }
        }

        _logger.LogDebug(
            "客户端取消订阅任务: ConnectionId={ConnectionId}, TaskId={TaskId}",
            Context.ConnectionId, taskId);
    }

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string? GetUserId()
    {
        return Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// 获取任务组名
    /// </summary>
    private static string GetTaskGroupName(string taskId)
        => $"backup-task:{taskId}";
}

/// <summary>
/// 备份通知服务接口
/// 用于从服务层发送备份相关的实时通知
/// </summary>
public interface IBackupNotificationService
{
    /// <summary>
    /// 发送备份进度更新
    /// </summary>
    Task SendProgressUpdateAsync(BackupProgressDto progress);
    
    /// <summary>
    /// 发送备份完成通知
    /// </summary>
    Task SendBackupCompletedAsync(BackupResultDto result);
    
    /// <summary>
    /// 发送备份失败通知
    /// </summary>
    Task SendBackupFailedAsync(BackupErrorDto error);
    
    /// <summary>
    /// 发送恢复进度更新
    /// </summary>
    Task SendRestoreProgressUpdateAsync(RestoreProgressDto progress);
    
    /// <summary>
    /// 发送恢复完成通知
    /// </summary>
    Task SendRestoreCompletedAsync(RestoreResultDto result);
    
    /// <summary>
    /// 发送恢复失败通知
    /// </summary>
    Task SendRestoreFailedAsync(RestoreErrorDto error);
    
    /// <summary>
    /// 发送执行日志条目
    /// </summary>
    Task SendLogEntryAsync(string taskId, ExecutionLogEntryDto entry);
}

/// <summary>
/// 备份通知服务实现
/// </summary>
public class BackupNotificationService(
    IHubContext<BackupHub, IBackupHubClient> hubContext,
    ILogger<BackupNotificationService> logger) : IBackupNotificationService
{
    private readonly IHubContext<BackupHub, IBackupHubClient> _hubContext = hubContext;
    private readonly ILogger<BackupNotificationService> _logger = logger;

    /// <inheritdoc />
    public async Task SendProgressUpdateAsync(BackupProgressDto progress)
    {
        var groupName = $"backup-task:{progress.TaskId}";
        
        _logger.LogDebug(
            "发送备份进度更新: TaskId={TaskId}, Progress={Progress:F1}%",
            progress.TaskId, progress.Progress);
        
        await _hubContext.Clients.Group(groupName).OnBackupProgressUpdate(progress);
    }

    /// <inheritdoc />
    public async Task SendBackupCompletedAsync(BackupResultDto result)
    {
        var groupName = $"backup-task:{result.TaskId}";
        
        _logger.LogInformation(
            "发送备份完成通知: TaskId={TaskId}, TotalFiles={TotalFiles}, TotalSize={TotalSize}",
            result.TaskId, result.TotalFiles, result.TotalSize);
        
        await _hubContext.Clients.Group(groupName).OnBackupCompleted(result);
    }

    /// <inheritdoc />
    public async Task SendBackupFailedAsync(BackupErrorDto error)
    {
        var groupName = $"backup-task:{error.TaskId}";
        
        _logger.LogWarning(
            "发送备份失败通知: TaskId={TaskId}, Error={ErrorMessage}",
            error.TaskId, error.ErrorMessage);
        
        await _hubContext.Clients.Group(groupName).OnBackupFailed(error);
    }

    /// <inheritdoc />
    public async Task SendRestoreProgressUpdateAsync(RestoreProgressDto progress)
    {
        var groupName = $"backup-task:{progress.TaskId}";
        
        _logger.LogDebug(
            "发送恢复进度更新: TaskId={TaskId}, Progress={Progress:F1}%",
            progress.TaskId, progress.Progress);
        
        await _hubContext.Clients.Group(groupName).OnRestoreProgressUpdate(progress);
    }

    /// <inheritdoc />
    public async Task SendRestoreCompletedAsync(RestoreResultDto result)
    {
        var groupName = $"backup-task:{result.TaskId}";
        
        _logger.LogInformation(
            "发送恢复完成通知: TaskId={TaskId}, TotalFiles={TotalFiles}",
            result.TaskId, result.TotalFiles);
        
        await _hubContext.Clients.Group(groupName).OnRestoreCompleted(result);
    }

    /// <inheritdoc />
    public async Task SendRestoreFailedAsync(RestoreErrorDto error)
    {
        var groupName = $"backup-task:{error.TaskId}";
        
        _logger.LogWarning(
            "发送恢复失败通知: TaskId={TaskId}, Error={ErrorMessage}",
            error.TaskId, error.ErrorMessage);
        
        await _hubContext.Clients.Group(groupName).OnRestoreFailed(error);
    }

    /// <inheritdoc />
    public async Task SendLogEntryAsync(string taskId, ExecutionLogEntryDto entry)
    {
        var groupName = $"backup-task:{taskId}";
        
        _logger.LogDebug(
            "发送执行日志: TaskId={TaskId}, Level={Level}, Message={Message}",
            taskId, entry.Level, entry.Message);
        
        await _hubContext.Clients.Group(groupName).OnLogEntry(entry);
    }
}
