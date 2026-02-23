using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 备份恢复 API 端点
/// </summary>
public static class BackupEndpoints
{
    public static void MapBackupEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/backup")
            .WithTags("备份恢复")
            .RequireAuthorization();

        // 备份计划管理
        group.MapGet("/plans", GetPlans)
            .WithName("GetBackupPlans")
            .WithSummary("获取备份计划列表");
        
        // 备份任务进度相关端点（需求: 3.1, 8.1, 8.3）
        group.MapGet("/tasks/{taskId}/progress", GetTaskProgress)
            .WithName("GetBackupTaskProgress")
            .WithSummary("获取备份任务进度");
        
        group.MapPost("/tasks/{taskId}/cancel", CancelTask)
            .WithName("CancelBackupTask")
            .WithSummary("取消备份任务");
        
        group.MapGet("/tasks/running", GetRunningTasks)
            .WithName("GetRunningBackupTasks")
            .WithSummary("获取正在运行的备份任务");
        
        // 执行日志相关端点（需求: 4.1, 4.5）
        group.MapGet("/tasks/{taskId}/logs", GetTaskLogs)
            .WithName("GetBackupTaskLogs")
            .WithSummary("获取备份任务执行日志");
        
        group.MapGet("/tasks/{taskId}/logs/export", ExportTaskLogs)
            .WithName("ExportBackupTaskLogs")
            .WithSummary("导出备份任务执行日志");
        
        group.MapGet("/tasks/{taskId}/logs/stats", GetTaskLogStats)
            .WithName("GetBackupTaskLogStats")
            .WithSummary("获取备份任务日志统计");

        group.MapGet("/plans/{id}", GetPlanById)
            .WithName("GetBackupPlanById")
            .WithSummary("获取备份计划详情");

        group.MapPost("/plans", CreatePlan)
            .WithName("CreateBackupPlan")
            .WithSummary("创建备份计划");

        group.MapPut("/plans/{id}", UpdatePlan)
            .WithName("UpdateBackupPlan")
            .WithSummary("更新备份计划");

        group.MapDelete("/plans/{id}", DeletePlan)
            .WithName("DeleteBackupPlan")
            .WithSummary("删除备份计划");

        group.MapPost("/plans/{id}/toggle", TogglePlan)
            .WithName("ToggleBackupPlan")
            .WithSummary("启用/禁用备份计划");

        group.MapPost("/plans/{id}/run", RunBackup)
            .WithName("RunBackup")
            .WithSummary("立即执行备份");

        // 备份历史
        group.MapGet("/history", GetHistory)
            .WithName("GetBackupHistory")
            .WithSummary("获取备份历史");

        group.MapGet("/history/{id}", GetHistoryById)
            .WithName("GetBackupHistoryById")
            .WithSummary("获取备份历史详情");

        group.MapDelete("/history/{id}", DeleteHistory)
            .WithName("DeleteBackupHistory")
            .WithSummary("删除备份历史");

        // 备份版本（需求: 5.1, 5.3, 5.4, 5.5）
        group.MapGet("/plans/{planId}/versions", GetVersions)
            .WithName("GetBackupVersions")
            .WithSummary("获取备份版本列表");

        group.MapGet("/versions/{versionId}/files", GetVersionFiles)
            .WithName("GetBackupVersionFiles")
            .WithSummary("获取版本文件树");

        group.MapDelete("/versions/{versionId}", DeleteVersion)
            .WithName("DeleteBackupVersion")
            .WithSummary("删除备份版本");

        group.MapGet("/versions/compare", CompareVersions)
            .WithName("CompareBackupVersions")
            .WithSummary("比较两个版本的差异");

        // 恢复
        group.MapPost("/restore", Restore)
            .WithName("RestoreBackup")
            .WithSummary("恢复备份");

        group.MapGet("/restore/{taskId}/progress", GetRestoreProgress)
            .WithName("GetRestoreProgress")
            .WithSummary("获取恢复进度");

        group.MapPost("/restore/{taskId}/cancel", CancelRestore)
            .WithName("CancelRestore")
            .WithSummary("取消恢复");

        // 统计
        group.MapGet("/stats", GetStats)
            .WithName("GetBackupStats")
            .WithSummary("获取备份统计");

        // 健康检查（需求: 7.1, 7.6）
        group.MapGet("/health", GetHealthStatus)
            .WithName("GetBackupHealthStatus")
            .WithSummary("获取备份系统健康状态");

        group.MapPost("/health/check", RunHealthCheck)
            .WithName("RunBackupHealthCheck")
            .WithSummary("执行备份系统健康检查");
    }

    private static async Task<IResult> GetPlans(
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var plans = await backupService.GetPlansAsync(cancellationToken);
        return Results.Ok(new ApiResponse<List<BackupPlanDto>> { Data = plans });
    }

    private static async Task<IResult> GetPlanById(
        string id,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var plan = await backupService.GetPlanByIdAsync(id, cancellationToken);
        if (plan == null)
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = "备份计划不存在" });
        
        return Results.Ok(new ApiResponse<BackupPlanDto> { Data = plan });
    }

    private static async Task<IResult> CreatePlan(
        [FromBody] CreateBackupPlanRequest request,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var plan = await backupService.CreatePlanAsync(request, userId, cancellationToken);
        return Results.Created($"/api/v1/backup/plans/{plan.Id}", new ApiResponse<BackupPlanDto> { Data = plan });
    }

    private static async Task<IResult> UpdatePlan(
        string id,
        [FromBody] UpdateBackupPlanRequest request,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await backupService.UpdatePlanAsync(id, request, cancellationToken);
            return Results.Ok(new ApiResponse<BackupPlanDto> { Data = plan });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> DeletePlan(
        string id,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        await backupService.DeletePlanAsync(id, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "备份计划已删除" });
    }

    private static async Task<IResult> TogglePlan(
        string id,
        [FromQuery] bool enabled,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await backupService.TogglePlanAsync(id, enabled, cancellationToken);
            return Results.Ok(new ApiResponse<BackupPlanDto> { Data = plan });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> RunBackup(
        string id,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var history = await backupService.RunBackupAsync(id, cancellationToken);
            return Results.Ok(new ApiResponse<BackupHistoryDto> { Data = history });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> GetHistory(
        [FromQuery] string? planId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        IBackupService backupService = null!,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var history = await backupService.GetHistoryAsync(planId, page, pageSize, cancellationToken);
        return Results.Ok(new ApiResponse<List<BackupHistoryDto>> { Data = history });
    }

    private static async Task<IResult> GetHistoryById(
        string id,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var history = await backupService.GetHistoryByIdAsync(id, cancellationToken);
        if (history == null)
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = "备份历史不存在" });
        
        return Results.Ok(new ApiResponse<BackupHistoryDto> { Data = history });
    }

    private static async Task<IResult> DeleteHistory(
        string id,
        [FromQuery] bool deleteFiles = false,
        IBackupService backupService = null!,
        CancellationToken cancellationToken = default)
    {
        await backupService.DeleteHistoryAsync(id, deleteFiles, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "备份历史已删除" });
    }

    private static async Task<IResult> GetVersions(
        string planId,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var versions = await backupService.GetVersionsAsync(planId, cancellationToken);
        return Results.Ok(new ApiResponse<List<BackupVersionDto>> { Data = versions });
    }

    /// <summary>
    /// 获取版本文件树
    /// 需求: 5.1
    /// </summary>
    private static async Task<IResult> GetVersionFiles(
        string versionId,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var fileTree = await backupService.GetVersionFilesAsync(versionId, cancellationToken);
            return Results.Ok(new ApiResponse<BackupFileTreeDto> { Data = fileTree });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    /// <summary>
    /// 删除备份版本
    /// 需求: 5.4
    /// </summary>
    private static async Task<IResult> DeleteVersion(
        string versionId,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            await backupService.DeleteVersionAsync(versionId, cancellationToken);
            return Results.Ok(new ApiResponse<object> { Message = "备份版本已删除" });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    /// <summary>
    /// 比较两个版本的差异
    /// 需求: 5.5
    /// </summary>
    private static async Task<IResult> CompareVersions(
        [FromQuery] string v1,
        [FromQuery] string v2,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(v1) || string.IsNullOrEmpty(v2))
        {
            return Results.BadRequest(new ApiResponse<object> 
            { 
                Success = false, 
                Message = "请提供两个版本 ID（v1 和 v2 参数）" 
            });
        }

        try
        {
            var comparison = await backupService.CompareVersionsAsync(v1, v2, cancellationToken);
            return Results.Ok(new ApiResponse<VersionComparisonDto> { Data = comparison });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> Restore(
        [FromBody] RestoreRequest request,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var progress = await backupService.RestoreAsync(request, cancellationToken);
            return Results.Ok(new ApiResponse<RestoreProgressDto> { Data = progress });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> GetRestoreProgress(
        string taskId,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var progress = await backupService.GetRestoreProgressAsync(taskId, cancellationToken);
        if (progress == null)
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = "恢复任务不存在" });
        
        return Results.Ok(new ApiResponse<RestoreProgressDto> { Data = progress });
    }

    private static async Task<IResult> CancelRestore(
        string taskId,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        await backupService.CancelRestoreAsync(taskId, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "恢复任务已取消" });
    }

    private static async Task<IResult> GetStats(
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var stats = await backupService.GetStatsAsync(cancellationToken);
        return Results.Ok(new ApiResponse<BackupStatsDto> { Data = stats });
    }

    /// <summary>
    /// 获取备份任务进度
    /// 需求: 3.1
    /// </summary>
    private static Task<IResult> GetTaskProgress(
        string taskId,
        IBackupProgressService progressService)
    {
        var progress = progressService.GetProgress(taskId);
        if (progress == null)
        {
            return Task.FromResult(Results.NotFound(
                new ApiResponse<object> { Success = false, Message = "备份任务不存在或已完成" }));
        }
        
        return Task.FromResult(Results.Ok(new ApiResponse<BackupProgressDto> { Data = progress }));
    }

    /// <summary>
    /// 取消备份任务
    /// 需求: 8.1
    /// </summary>
    private static async Task<IResult> CancelTask(
        string taskId,
        IBackupProgressService progressService,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        // 检查任务是否存在
        if (!progressService.IsTaskRunning(taskId))
        {
            return Results.NotFound(
                new ApiResponse<object> { Success = false, Message = "备份任务不存在或已完成" });
        }
        
        // 标记任务为已取消
        progressService.MarkAsCancelled(taskId);
        
        // 调用备份服务取消任务
        await backupService.CancelBackupAsync(taskId, cancellationToken);
        
        return Results.Ok(new ApiResponse<object> { Message = "备份任务已取消" });
    }

    /// <summary>
    /// 获取正在运行的备份任务
    /// 需求: 8.3
    /// </summary>
    private static Task<IResult> GetRunningTasks(
        IBackupProgressService progressService)
    {
        var runningTasks = progressService.GetRunningTasks();
        return Task.FromResult(Results.Ok(new ApiResponse<List<RunningTaskDto>> { Data = runningTasks }));
    }

    /// <summary>
    /// 获取备份任务执行日志
    /// 需求: 4.1
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="level">日志级别筛选（可选：info/warning/error）</param>
    /// <param name="executionLogService">执行日志服务</param>
    /// <param name="cancellationToken">取消令牌</param>
    private static async Task<IResult> GetTaskLogs(
        string taskId,
        [FromQuery] string? level,
        IExecutionLogService executionLogService,
        CancellationToken cancellationToken)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                new ApiResponse<object> { Success = false, Message = "任务 ID 不能为空" });
        }
        
        // 验证日志级别（如果提供）
        if (!string.IsNullOrEmpty(level) && 
            !new[] { "info", "warning", "error" }.Contains(level.ToLowerInvariant()))
        {
            return Results.BadRequest(
                new ApiResponse<object> { Success = false, Message = "无效的日志级别，有效值为：info, warning, error" });
        }
        
        var logs = await executionLogService.GetLogsAsync(taskId, level, cancellationToken);
        return Results.Ok(new ApiResponse<List<ExecutionLogEntryDto>> { Data = logs });
    }

    /// <summary>
    /// 导出备份任务执行日志
    /// 需求: 4.5
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="executionLogService">执行日志服务</param>
    /// <param name="cancellationToken">取消令牌</param>
    private static async Task<IResult> ExportTaskLogs(
        string taskId,
        IExecutionLogService executionLogService,
        CancellationToken cancellationToken)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                new ApiResponse<object> { Success = false, Message = "任务 ID 不能为空" });
        }
        
        var logContent = await executionLogService.ExportLogsAsync(taskId, cancellationToken);
        
        // 返回文本文件
        var bytes = Encoding.UTF8.GetBytes(logContent);
        var fileName = $"execution-log-{taskId}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.txt";
        
        return Results.File(
            bytes, 
            "text/plain; charset=utf-8", 
            fileName);
    }

    /// <summary>
    /// 获取备份任务日志统计
    /// 需求: 4.1
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="executionLogService">执行日志服务</param>
    /// <param name="cancellationToken">取消令牌</param>
    private static async Task<IResult> GetTaskLogStats(
        string taskId,
        IExecutionLogService executionLogService,
        CancellationToken cancellationToken)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                new ApiResponse<object> { Success = false, Message = "任务 ID 不能为空" });
        }
        
        var stats = await executionLogService.GetLogStatsAsync(taskId, cancellationToken);
        return Results.Ok(new ApiResponse<ExecutionLogStatsDto> { Data = stats });
    }

    /// <summary>
    /// 获取备份系统健康状态
    /// 需求: 7.1
    /// </summary>
    private static async Task<IResult> GetHealthStatus(
        IBackupHealthService healthService,
        CancellationToken cancellationToken)
    {
        var healthStatus = await healthService.GetHealthStatusAsync(cancellationToken);
        return Results.Ok(new ApiResponse<HealthStatusDto> { Data = healthStatus });
    }

    /// <summary>
    /// 执行备份系统健康检查
    /// 需求: 7.6
    /// </summary>
    private static async Task<IResult> RunHealthCheck(
        IBackupHealthService healthService,
        CancellationToken cancellationToken)
    {
        var healthStatus = await healthService.RunHealthCheckAsync(cancellationToken);
        return Results.Ok(new ApiResponse<HealthStatusDto> { Data = healthStatus });
    }
}
