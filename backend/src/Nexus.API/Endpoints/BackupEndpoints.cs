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
            .WithDescription("备份计划管理、版本控制、恢复操作和健康检查")
            .RequireAuthorization();

        // 备份计划管理
        group.MapGet("/plans", GetPlans)
            .WithName("GetBackupPlans")
            .WithSummary("获取备份计划列表")
            .WithDescription("获取当前用户的所有备份计划配置，支持分页")
            .Produces<ApiResponse<PagedResult<BackupPlanDto>>>(StatusCodes.Status200OK);
        
        // 备份任务进度相关端点（需求: 3.1, 8.1, 8.3）
        group.MapGet("/tasks/{taskId}/progress", GetTaskProgress)
            .RequireAuthorization("AdminOnly")
            .WithName("GetBackupTaskProgress")
            .WithSummary("获取备份任务进度")
            .WithDescription("获取指定备份任务的实时执行进度和状态");
        
        group.MapPost("/tasks/{taskId}/cancel", CancelTask)
            .RequireAuthorization("AdminOnly")
            .WithName("CancelBackupTask")
            .WithSummary("取消备份任务")
            .WithDescription("取消正在运行的备份任务");
        
        group.MapGet("/tasks/running", GetRunningTasks)
            .RequireAuthorization("AdminOnly")
            .WithName("GetRunningBackupTasks")
            .WithSummary("获取正在运行的备份任务")
            .WithDescription("获取所有当前正在执行的备份任务列表");
        
        // 执行日志相关端点（需求: 4.1, 4.5）
        group.MapGet("/tasks/{taskId}/logs", GetTaskLogs)
            .WithName("GetBackupTaskLogs")
            .WithSummary("获取备份任务执行日志")
            .WithDescription("获取指定备份任务的详细执行日志记录");
        
        group.MapGet("/tasks/{taskId}/logs/export", ExportTaskLogs)
            .WithName("ExportBackupTaskLogs")
            .WithSummary("导出备份任务执行日志")
            .WithDescription("将备份任务日志导出为文本文件下载");
        
        group.MapGet("/tasks/{taskId}/logs/stats", GetTaskLogStats)
            .WithName("GetBackupTaskLogStats")
            .WithSummary("获取备份任务日志统计")
            .WithDescription("获取备份任务日志的统计概览（成功/失败/跳过数量）");

        group.MapGet("/plans/{id}", GetPlanById)
            .WithName("GetBackupPlanById")
            .WithSummary("获取备份计划详情")
            .WithDescription("获取指定备份计划的完整配置信息");

        group.MapPost("/plans", CreatePlan)
            .WithName("CreateBackupPlan")
            .WithSummary("创建备份计划")
            .WithDescription("创建新的备份计划，配置源目录、目标、调度策略等");

        group.MapPut("/plans/{id}", UpdatePlan)
            .WithName("UpdateBackupPlan")
            .WithSummary("更新备份计划")
            .WithDescription("更新指定备份计划的配置参数");

        group.MapDelete("/plans/{id}", DeletePlan)
            .WithName("DeleteBackupPlan")
            .WithSummary("删除备份计划")
            .WithDescription("删除指定的备份计划及其关联的历史记录");

        group.MapPost("/plans/{id}/toggle", TogglePlan)
            .WithName("ToggleBackupPlan")
            .WithSummary("启用/禁用备份计划")
            .WithDescription("切换备份计划的启用/禁用状态");

        group.MapPost("/plans/{id}/run", RunBackup)
            .WithName("RunBackup")
            .WithSummary("立即执行备份")
            .WithDescription("手动触发指定备份计划立即执行一次");

        // 备份历史
        group.MapGet("/history", GetHistory)
            .WithName("GetBackupHistory")
            .WithSummary("获取备份历史")
            .WithDescription("获取备份执行历史记录，支持分页和筛选")
            .Produces<ApiResponse<PagedResult<BackupHistoryDto>>>(StatusCodes.Status200OK);

        group.MapGet("/history/{id}", GetHistoryById)
            .WithName("GetBackupHistoryById")
            .WithSummary("获取备份历史详情")
            .WithDescription("获取指定备份历史记录的完整信息");

        group.MapDelete("/history/{id}", DeleteHistory)
            .WithName("DeleteBackupHistory")
            .WithSummary("删除备份历史")
            .WithDescription("删除指定的备份历史记录");

        // 备份版本（需求: 5.1, 5.3, 5.4, 5.5）
        group.MapGet("/plans/{planId}/versions", GetVersions)
            .WithName("GetBackupVersions")
            .WithSummary("获取备份版本列表")
            .WithDescription("获取指定备份计划的所有版本快照");

        group.MapGet("/versions/{versionId}/files", GetVersionFiles)
            .WithName("GetBackupVersionFiles")
            .WithSummary("获取版本文件树")
            .WithDescription("获取指定备份版本包含的文件目录树结构");

        group.MapDelete("/versions/{versionId}", DeleteVersion)
            .WithName("DeleteBackupVersion")
            .WithSummary("删除备份版本")
            .WithDescription("删除指定的备份版本及其存储的文件");

        group.MapGet("/versions/compare", CompareVersions)
            .WithName("CompareBackupVersions")
            .WithSummary("比较两个版本的差异")
            .WithDescription("对比两个备份版本的文件差异（新增/修改/删除）");

        // 恢复
        group.MapPost("/restore", Restore)
            .WithName("RestoreBackup")
            .WithSummary("恢复备份")
            .WithDescription("从指定的备份版本恢复文件到目标目录");

        group.MapGet("/restore/{taskId}/progress", GetRestoreProgress)
            .WithName("GetRestoreProgress")
            .WithSummary("获取恢复进度")
            .WithDescription("获取指定恢复任务的实时进度和状态");

        group.MapPost("/restore/{taskId}/cancel", CancelRestore)
            .WithName("CancelRestore")
            .WithSummary("取消恢复")
            .WithDescription("取消正在运行的文件恢复任务");

        // 统计
        group.MapGet("/stats", GetStats)
            .WithName("GetBackupStats")
            .WithSummary("获取备份统计")
            .WithDescription("获取备份系统的总体统计信息")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(30)));

        // 健康检查（需求: 7.1, 7.6）
        group.MapGet("/health", GetHealthStatus)
            .WithName("GetBackupHealthStatus")
            .WithSummary("获取备份系统健康状态")
            .WithDescription("获取备份目标存储、任务状态等健康检查结果")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(30)));

        group.MapPost("/health/check", RunHealthCheck)
            .WithName("RunBackupHealthCheck")
            .WithSummary("执行备份系统健康检查")
            .WithDescription("手动触发备份系统的全面健康检查");
    }

    /// <summary>
    /// 委托角色作用域：管理员返回 null（整存储根 + 全量计划），
    /// 其他角色返回自己的用户 ID（只能访问自己创建的计划与自己的用户子树）。
    /// </summary>
    private static string? CallerOwnerScope(ClaimsPrincipal user) =>
        user.IsInRole("Admin") ? null : user.FindFirstValue(ClaimTypes.NameIdentifier);

    private static async Task<bool> CanReadTaskLogsAsync(
        string taskId, ClaimsPrincipal user, IBackupService backupService, CancellationToken cancellationToken)
    {
        var history = await backupService.GetHistoryByIdAsync(taskId, CallerOwnerScope(user), cancellationToken);
        if (history == null)
        {
            return false;
        }

        var plan = await backupService.GetPlanByIdAsync(history.PlanId, CallerOwnerScope(user), cancellationToken);
        return plan != null;
    }

    private static async Task<IResult> GetPlans(
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var plans = await backupService.GetPlansAsync(page, pageSize, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<PagedResult<BackupPlanDto>>.Ok(plans));
    }

    private static async Task<IResult> GetPlanById(
        string id,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var plan = await backupService.GetPlanByIdAsync(id, CallerOwnerScope(user), cancellationToken);
        if (plan == null)
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_PLAN_NOT_FOUND", "备份计划不存在"));
        
        return Results.Ok(ApiResponse<BackupPlanDto>.Ok(plan));
    }

    private static async Task<IResult> CreatePlan(
        [FromBody] CreateBackupPlanRequest request,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var plan = await backupService.CreatePlanAsync(request, userId, CallerOwnerScope(user), cancellationToken);
        return Results.Created($"/api/v1/backup/plans/{plan.Id}", ApiResponse<BackupPlanDto>.Ok(plan, "备份计划创建成功"));
    }

    private static async Task<IResult> UpdatePlan(
        string id,
        [FromBody] UpdateBackupPlanRequest request,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await backupService.UpdatePlanAsync(id, request, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<BackupPlanDto>.Ok(plan));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_PLAN_NOT_FOUND", ex.Message));
        }
    }

    private static async Task<IResult> DeletePlan(
        string id,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        await backupService.DeletePlanAsync(id, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(null!, "备份计划已删除"));
    }

    private static async Task<IResult> TogglePlan(
        string id,
        [FromQuery] bool enabled,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await backupService.TogglePlanAsync(id, enabled, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<BackupPlanDto>.Ok(plan));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_PLAN_NOT_FOUND", ex.Message));
        }
    }

    private static async Task<IResult> RunBackup(
        string id,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var history = await backupService.RunBackupAsync(id, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<BackupHistoryDto>.Ok(history));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_RUN_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> GetHistory(
        ClaimsPrincipal user,
        [FromQuery] string? planId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        IBackupService backupService = null!,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var history = await backupService.GetHistoryAsync(planId, page, pageSize, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<PagedResult<BackupHistoryDto>>.Ok(history));
    }

    private static async Task<IResult> GetHistoryById(
        string id,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var history = await backupService.GetHistoryByIdAsync(id, CallerOwnerScope(user), cancellationToken);
        if (history == null)
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_HISTORY_NOT_FOUND", "备份历史不存在"));
        
        return Results.Ok(ApiResponse<BackupHistoryDto>.Ok(history));
    }

    private static async Task<IResult> DeleteHistory(
        string id,
        ClaimsPrincipal user,
        [FromQuery] bool deleteFiles = false,
        IBackupService backupService = null!,
        CancellationToken cancellationToken = default)
    {
        await backupService.DeleteHistoryAsync(id, deleteFiles, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(null!, "备份历史已删除"));
    }

    private static async Task<IResult> GetVersions(
        string planId,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var versions = await backupService.GetVersionsAsync(planId, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<List<BackupVersionDto>>.Ok(versions));
    }

    /// <summary>
    /// 获取版本文件树
    /// 需求: 5.1
    /// </summary>
    private static async Task<IResult> GetVersionFiles(
        string versionId,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var fileTree = await backupService.GetVersionFilesAsync(versionId, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<BackupFileTreeDto>.Ok(fileTree));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_VERSION_NOT_FOUND", ex.Message));
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_DIR_NOT_FOUND", ex.Message));
        }
    }

    /// <summary>
    /// 删除备份版本
    /// 需求: 5.4
    /// </summary>
    private static async Task<IResult> DeleteVersion(
        string versionId,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            await backupService.DeleteVersionAsync(versionId, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<object>.Ok(null!, "备份版本已删除"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_VERSION_NOT_FOUND", ex.Message));
        }
    }

    /// <summary>
    /// 比较两个版本的差异
    /// 需求: 5.5
    /// </summary>
    private static async Task<IResult> CompareVersions(
        [FromQuery] string v1,
        [FromQuery] string v2,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(v1) || string.IsNullOrEmpty(v2))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PARAMS", "请提供两个版本 ID（v1 和 v2 参数）"));
        }

        try
        {
            var comparison = await backupService.CompareVersionsAsync(v1, v2, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<VersionComparisonDto>.Ok(comparison));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_VERSION_NOT_FOUND", ex.Message));
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_DIR_NOT_FOUND", ex.Message));
        }
    }

    private static async Task<IResult> Restore(
        [FromBody] RestoreRequest request,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        try
        {
            var progress = await backupService.RestoreAsync(request, CallerOwnerScope(user), cancellationToken);
            return Results.Ok(ApiResponse<RestoreProgressDto>.Ok(progress));
        }
        catch (Exception ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("RESTORE_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> GetRestoreProgress(
        string taskId,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var progress = await backupService.GetRestoreProgressAsync(taskId, CallerOwnerScope(user), cancellationToken);
        if (progress == null)
            return Results.NotFound(ApiResponse<object>.Fail("RESTORE_NOT_FOUND", "恢复任务不存在"));
        
        return Results.Ok(ApiResponse<RestoreProgressDto>.Ok(progress));
    }

    private static async Task<IResult> CancelRestore(
        string taskId,
        ClaimsPrincipal user,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        await backupService.CancelRestoreAsync(taskId, CallerOwnerScope(user), cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(null!, "恢复任务已取消"));
    }

    private static async Task<IResult> GetStats(
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        var stats = await backupService.GetStatsAsync(cancellationToken);
        return Results.Ok(ApiResponse<BackupStatsDto>.Ok(stats));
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
                ApiResponse<object>.Fail("BACKUP_TASK_NOT_FOUND", "备份任务不存在或已完成")));
        }
        
        return Task.FromResult(Results.Ok(ApiResponse<BackupProgressDto>.Ok(progress)));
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
                ApiResponse<object>.Fail("BACKUP_TASK_NOT_FOUND", "备份任务不存在或已完成"));
        }
        
        // 标记任务为已取消
        progressService.MarkAsCancelled(taskId);
        
        // 调用备份服务取消任务
        await backupService.CancelBackupAsync(taskId, cancellationToken);
        
        return Results.Ok(ApiResponse<object>.Ok(null!, "备份任务已取消"));
    }

    /// <summary>
    /// 获取正在运行的备份任务
    /// 需求: 8.3
    /// </summary>
    private static Task<IResult> GetRunningTasks(
        IBackupProgressService progressService)
    {
        var runningTasks = progressService.GetRunningTasks();
        return Task.FromResult(Results.Ok(ApiResponse<List<RunningTaskDto>>.Ok(runningTasks)));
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
        ClaimsPrincipal user,
        [FromQuery] string? level,
        IExecutionLogService executionLogService,
        IBackupService backupService,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail("INVALID_PARAMS", "任务 ID 不能为空"));
        }
        
        // 验证日志级别（如果提供）
        if (!string.IsNullOrEmpty(level) && 
            !new[] { "info", "warning", "error" }.Contains(level.ToLowerInvariant()))
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail("INVALID_LOG_LEVEL", "无效的日志级别，有效值为：info, warning, error"));
        }

        if (!await CanReadTaskLogsAsync(taskId, user, backupService, cancellationToken))
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_TASK_NOT_FOUND", "备份任务不存在"));
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var logs = await executionLogService.GetLogsPagedAsync(taskId, level, page, pageSize, cancellationToken);
        return Results.Ok(ApiResponse<PagedResult<ExecutionLogEntryDto>>.Ok(logs));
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
        ClaimsPrincipal user,
        IExecutionLogService executionLogService,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail("INVALID_PARAMS", "任务 ID 不能为空"));
        }
        
        if (!await CanReadTaskLogsAsync(taskId, user, backupService, cancellationToken))
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_TASK_NOT_FOUND", "备份任务不存在"));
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
        ClaimsPrincipal user,
        IExecutionLogService executionLogService,
        IBackupService backupService,
        CancellationToken cancellationToken)
    {
        // 验证任务 ID
        if (string.IsNullOrEmpty(taskId))
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail("INVALID_PARAMS", "任务 ID 不能为空"));
        }
        
        if (!await CanReadTaskLogsAsync(taskId, user, backupService, cancellationToken))
        {
            return Results.NotFound(ApiResponse<object>.Fail("BACKUP_TASK_NOT_FOUND", "备份任务不存在"));
        }

        var stats = await executionLogService.GetLogStatsAsync(taskId, cancellationToken);
        return Results.Ok(ApiResponse<ExecutionLogStatsDto>.Ok(stats));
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
        return Results.Ok(ApiResponse<HealthStatusDto>.Ok(healthStatus));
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
        return Results.Ok(ApiResponse<HealthStatusDto>.Ok(healthStatus));
    }
}
