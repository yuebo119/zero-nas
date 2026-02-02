using System.Security.Claims;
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

        // 备份版本
        group.MapGet("/plans/{planId}/versions", GetVersions)
            .WithName("GetBackupVersions")
            .WithSummary("获取备份版本列表");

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
}
