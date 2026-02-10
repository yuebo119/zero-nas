// Nexus.API/Hubs/ComposeNotificationService.cs
// Compose 通知服务 - 通过 SignalR Hub 推送部署进度、日志和状态变更
// Requirements: 3.4, 4.3, 9.1, 9.2

using Microsoft.AspNetCore.SignalR;
using Nexus.Core.DTOs;

namespace Nexus.API.Hubs;

/// <summary>
/// Compose 通知服务接口
/// 用于从服务层（ComposeService、ComposeExecutor 等）发送 Compose 相关的实时通知
/// 遵循依赖倒置原则（DIP），服务层依赖此抽象接口而非具体的 SignalR Hub
/// Requirements: 3.4, 4.3, 9.1, 9.2
/// </summary>
public interface IComposeNotificationService
{
    /// <summary>
    /// 发送部署进度更新
    /// Requirements: 3.4 - 部署过程中实时推送进度
    /// </summary>
    /// <param name="progress">部署进度信息</param>
    Task SendDeployProgressAsync(ComposeDeployProgressDto progress);

    /// <summary>
    /// 发送部署完成通知
    /// Requirements: 3.4 - 部署完成时通知客户端
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="result">部署结果</param>
    Task SendDeployCompletedAsync(string projectId, DockerOperationResult result);

    /// <summary>
    /// 发送部署失败通知
    /// Requirements: 3.4 - 部署失败时通知客户端
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="error">错误信息</param>
    Task SendDeployFailedAsync(string projectId, DockerOperationResult error);

    /// <summary>
    /// 发送服务日志条目
    /// Requirements: 4.3, 9.1, 9.2 - 实时推送服务日志，500ms 内送达
    /// </summary>
    /// <param name="logEntry">日志条目</param>
    Task SendServiceLogAsync(ComposeLogEntryDto logEntry);

    /// <summary>
    /// 发送服务状态变更通知
    /// Requirements: 4.1 - 服务状态变化时通知客户端
    /// </summary>
    /// <param name="status">状态变更信息</param>
    Task SendServiceStatusChangedAsync(ComposeServiceStatusChangedDto status);
}

/// <summary>
/// Compose 通知服务实现
/// 通过 IHubContext 向 SignalR 客户端推送通知
/// 使用强类型 Hub（IComposeHubClient）确保类型安全
/// </summary>
public class ComposeNotificationService : IComposeNotificationService
{
    private readonly IHubContext<ComposeHub, IComposeHubClient> _hubContext;
    private readonly ILogger<ComposeNotificationService> _logger;

    public ComposeNotificationService(
        IHubContext<ComposeHub, IComposeHubClient> hubContext,
        ILogger<ComposeNotificationService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task SendDeployProgressAsync(ComposeDeployProgressDto progress)
    {
        var groupName = ComposeHub.GetProjectGroupName(progress.ProjectId);

        _logger.LogDebug(
            "发送 Compose 部署进度: ProjectId={ProjectId}, Stage={Stage}, Progress={Progress}%",
            progress.ProjectId, progress.Stage, progress.ProgressPercent);

        await _hubContext.Clients.Group(groupName).OnDeployProgress(progress);
    }

    /// <inheritdoc />
    public async Task SendDeployCompletedAsync(string projectId, DockerOperationResult result)
    {
        var groupName = ComposeHub.GetProjectGroupName(projectId);

        _logger.LogInformation(
            "发送 Compose 部署完成通知: ProjectId={ProjectId}, Success={Success}",
            projectId, result.Success);

        await _hubContext.Clients.Group(groupName).OnDeployCompleted(result);
    }

    /// <inheritdoc />
    public async Task SendDeployFailedAsync(string projectId, DockerOperationResult error)
    {
        var groupName = ComposeHub.GetProjectGroupName(projectId);

        _logger.LogWarning(
            "发送 Compose 部署失败通知: ProjectId={ProjectId}, Message={Message}",
            projectId, error.Message);

        await _hubContext.Clients.Group(groupName).OnDeployFailed(error);
    }

    /// <inheritdoc />
    public async Task SendServiceLogAsync(ComposeLogEntryDto logEntry)
    {
        var groupName = ComposeHub.GetServiceLogGroupName(logEntry.ProjectId, logEntry.ServiceName);

        // 日志推送使用 Trace 级别，避免高频日志影响性能
        _logger.LogTrace(
            "发送服务日志: ProjectId={ProjectId}, ServiceName={ServiceName}",
            logEntry.ProjectId, logEntry.ServiceName);

        await _hubContext.Clients.Group(groupName).OnServiceLog(logEntry);
    }

    /// <inheritdoc />
    public async Task SendServiceStatusChangedAsync(ComposeServiceStatusChangedDto status)
    {
        var groupName = ComposeHub.GetProjectGroupName(status.ProjectId);

        _logger.LogInformation(
            "发送服务状态变更: ProjectId={ProjectId}, ServiceName={ServiceName}, OldStatus={OldStatus}, NewStatus={NewStatus}",
            status.ProjectId, status.ServiceName, status.OldStatus, status.NewStatus);

        await _hubContext.Clients.Group(groupName).OnServiceStatusChanged(status);
    }
}
