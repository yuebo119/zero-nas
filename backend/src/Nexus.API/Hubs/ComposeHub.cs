// Nexus.API/Hubs/ComposeHub.cs
// Docker Compose SignalR Hub - 实时推送部署进度、服务日志和状态变更
// Requirements: 3.4, 4.3, 4.4, 9.1, 9.2, 9.3, 9.4

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Nexus.Core.DTOs;

namespace Nexus.API.Hubs;

/// <summary>
/// Compose Hub 客户端接口
/// 定义服务器可以调用的客户端方法（强类型 Hub）
/// Requirements: 3.4, 4.3, 9.1, 9.2
/// </summary>
public interface IComposeHubClient
{
    /// <summary>
    /// 部署进度推送
    /// Requirements: 3.4 - 部署过程中实时推送进度和日志
    /// </summary>
    /// <param name="progress">部署进度信息</param>
    Task OnDeployProgress(ComposeDeployProgressDto progress);

    /// <summary>
    /// 部署完成推送
    /// Requirements: 3.4 - 部署完成时通知客户端
    /// </summary>
    /// <param name="result">部署结果</param>
    Task OnDeployCompleted(DockerOperationResult result);

    /// <summary>
    /// 部署失败推送
    /// Requirements: 3.4 - 部署失败时通知客户端
    /// </summary>
    /// <param name="error">错误信息</param>
    Task OnDeployFailed(DockerOperationResult error);

    /// <summary>
    /// 服务日志推送
    /// Requirements: 4.3, 9.1, 9.2 - 实时推送服务日志行，500ms 内送达
    /// </summary>
    /// <param name="logEntry">日志条目</param>
    Task OnServiceLog(ComposeLogEntryDto logEntry);

    /// <summary>
    /// 服务状态变更推送
    /// Requirements: 4.1 - 服务状态发生变化时通知客户端
    /// </summary>
    /// <param name="status">状态变更信息</param>
    Task OnServiceStatusChanged(ComposeServiceStatusChangedDto status);
}

/// <summary>
/// Docker Compose SignalR Hub
/// 用于实时推送 Compose 项目的部署进度、服务日志和状态变更
/// 
/// 使用 SignalR Groups 管理订阅：
/// - 项目组（compose-project:{projectId}）：接收部署进度、完成/失败通知、状态变更
/// - 服务日志组（compose-logs:{projectId}:{serviceName}）：接收指定服务的实时日志
/// 
/// Requirements: 3.4, 4.3, 4.4, 9.1, 9.2, 9.3, 9.4
/// </summary>
[Authorize]
public class ComposeHub : Hub<IComposeHubClient>
{
    private readonly ILogger<ComposeHub> _logger;

    // 连接 ID 到用户 ID 的映射
    private static readonly Dictionary<string, string> ConnectionUserMap = new();
    // 连接 ID 到订阅的项目组集合的映射
    private static readonly Dictionary<string, HashSet<string>> ConnectionProjectSubscriptions = new();
    // 连接 ID 到订阅的服务日志组集合的映射
    private static readonly Dictionary<string, HashSet<string>> ConnectionLogSubscriptions = new();
    private static readonly object LockObj = new();

    public ComposeHub(ILogger<ComposeHub> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 客户端连接时调用
    /// 初始化连接映射和订阅集合
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();

        _logger.LogInformation(
            "Compose Hub 客户端连接: ConnectionId={ConnectionId}, UserId={UserId}",
            Context.ConnectionId, userId);

        if (!string.IsNullOrEmpty(userId))
        {
            lock (LockObj)
            {
                ConnectionUserMap[Context.ConnectionId] = userId;
                ConnectionProjectSubscriptions[Context.ConnectionId] = new HashSet<string>();
                ConnectionLogSubscriptions[Context.ConnectionId] = new HashSet<string>();
            }
        }

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// 客户端断开连接时调用
    /// 清理所有订阅和连接映射，释放服务端资源
    /// Requirements: 4.4, 9.3 - 断开连接时释放相关资源
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();

        if (exception != null)
        {
            _logger.LogWarning(exception,
                "Compose Hub 客户端异常断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }
        else
        {
            _logger.LogInformation(
                "Compose Hub 客户端断开: ConnectionId={ConnectionId}, UserId={UserId}",
                Context.ConnectionId, userId);
        }

        // 清理连接映射和所有订阅
        lock (LockObj)
        {
            ConnectionUserMap.Remove(Context.ConnectionId);

            // 清理项目订阅
            if (ConnectionProjectSubscriptions.TryGetValue(Context.ConnectionId, out var projectSubscriptions))
            {
                foreach (var groupName in projectSubscriptions)
                {
                    Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                }
                ConnectionProjectSubscriptions.Remove(Context.ConnectionId);
            }

            // 清理服务日志订阅
            if (ConnectionLogSubscriptions.TryGetValue(Context.ConnectionId, out var logSubscriptions))
            {
                foreach (var groupName in logSubscriptions)
                {
                    Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                }
                ConnectionLogSubscriptions.Remove(Context.ConnectionId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 订阅项目事件（部署进度、完成/失败通知、服务状态变更）
    /// Requirements: 3.4 - 订阅项目的部署进度推送
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    public async Task SubscribeToProject(string projectId)
    {
        if (string.IsNullOrEmpty(projectId))
        {
            _logger.LogWarning(
                "订阅项目时项目 ID 为空: ConnectionId={ConnectionId}",
                Context.ConnectionId);
            return;
        }

        var groupName = GetProjectGroupName(projectId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

        // 记录订阅
        lock (LockObj)
        {
            if (ConnectionProjectSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
            {
                subscriptions.Add(groupName);
            }
        }

        _logger.LogDebug(
            "客户端订阅 Compose 项目: ConnectionId={ConnectionId}, ProjectId={ProjectId}",
            Context.ConnectionId, projectId);
    }

    /// <summary>
    /// 取消订阅项目事件
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    public async Task UnsubscribeFromProject(string projectId)
    {
        if (string.IsNullOrEmpty(projectId))
        {
            return;
        }

        var groupName = GetProjectGroupName(projectId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

        // 移除订阅记录
        lock (LockObj)
        {
            if (ConnectionProjectSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
            {
                subscriptions.Remove(groupName);
            }
        }

        _logger.LogDebug(
            "客户端取消订阅 Compose 项目: ConnectionId={ConnectionId}, ProjectId={ProjectId}",
            Context.ConnectionId, projectId);
    }

    /// <summary>
    /// 订阅服务日志流
    /// Requirements: 4.3, 9.1, 9.4 - 通过 SignalR 建立连接并开始推送实时日志，支持同时订阅多个服务
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="serviceName">服务名称</param>
    public async Task SubscribeToServiceLogs(string projectId, string serviceName)
    {
        if (string.IsNullOrEmpty(projectId) || string.IsNullOrEmpty(serviceName))
        {
            _logger.LogWarning(
                "订阅服务日志时参数为空: ConnectionId={ConnectionId}, ProjectId={ProjectId}, ServiceName={ServiceName}",
                Context.ConnectionId, projectId, serviceName);
            return;
        }

        var groupName = GetServiceLogGroupName(projectId, serviceName);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

        // 记录订阅
        lock (LockObj)
        {
            if (ConnectionLogSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
            {
                subscriptions.Add(groupName);
            }
        }

        _logger.LogDebug(
            "客户端订阅服务日志: ConnectionId={ConnectionId}, ProjectId={ProjectId}, ServiceName={ServiceName}",
            Context.ConnectionId, projectId, serviceName);
    }

    /// <summary>
    /// 取消订阅服务日志流
    /// Requirements: 4.4, 9.3 - 停止推送并释放相关资源
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="serviceName">服务名称</param>
    public async Task UnsubscribeFromServiceLogs(string projectId, string serviceName)
    {
        if (string.IsNullOrEmpty(projectId) || string.IsNullOrEmpty(serviceName))
        {
            return;
        }

        var groupName = GetServiceLogGroupName(projectId, serviceName);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

        // 移除订阅记录
        lock (LockObj)
        {
            if (ConnectionLogSubscriptions.TryGetValue(Context.ConnectionId, out var subscriptions))
            {
                subscriptions.Remove(groupName);
            }
        }

        _logger.LogDebug(
            "客户端取消订阅服务日志: ConnectionId={ConnectionId}, ProjectId={ProjectId}, ServiceName={ServiceName}",
            Context.ConnectionId, projectId, serviceName);
    }

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string? GetUserId()
    {
        return Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// 获取项目组名
    /// </summary>
    public static string GetProjectGroupName(string projectId)
        => $"compose-project:{projectId}";

    /// <summary>
    /// 获取服务日志组名
    /// </summary>
    public static string GetServiceLogGroupName(string projectId, string serviceName)
        => $"compose-logs:{projectId}:{serviceName}";
}
