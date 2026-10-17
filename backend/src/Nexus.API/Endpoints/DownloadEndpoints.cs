// Nexus.API/Endpoints/DownloadEndpoints.cs
// 下载中心 API 端点

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 下载中心 API 端点
/// </summary>
public static class DownloadEndpoints
{
    public static void MapDownloadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/downloads")
            .WithTags("下载管理")
            .RequireAuthorization();

        // 获取下载统计
        group.MapGet("/stats", GetStats)
            .WithName("GetDownloadStats")
            .WithSummary("获取下载统计概览")
            .WithDescription("获取当前用户的下载任务统计信息")
            .Produces<ApiResponse<DownloadStatsDto>>(StatusCodes.Status200OK);

        // 获取下载任务列表
        group.MapGet("", GetTasks)
            .WithName("GetDownloadTasks")
            .WithSummary("获取下载任务列表")
            .WithDescription("获取当前用户的下载任务列表，可按状态筛选，支持分页")
            .Produces<ApiResponse<PagedResult<DownloadTaskDto>>>(StatusCodes.Status200OK);

        // 获取下载任务详情
        group.MapGet("/{id}", GetTask)
            .WithName("GetDownloadTask")
            .WithSummary("获取下载任务详情")
            .WithDescription("根据任务 ID 获取下载任务详细信息")
            .Produces<ApiResponse<DownloadTaskDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 创建下载任务
        group.MapPost("", CreateTask)
            .WithName("CreateDownloadTask")
            .WithSummary("创建下载任务")
            .WithDescription("创建新的下载任务")
            .Produces<ApiResponse<DownloadTaskDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // 暂停下载任务
        group.MapPut("/{id}/pause", PauseTask)
            .WithName("PauseDownloadTask")
            .WithSummary("暂停下载任务")
            .WithDescription("暂停正在进行的下载任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 恢复下载任务
        group.MapPut("/{id}/resume", ResumeTask)
            .WithName("ResumeDownloadTask")
            .WithSummary("恢复下载任务")
            .WithDescription("恢复已暂停的下载任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 取消下载任务
        group.MapPut("/{id}/cancel", CancelTask)
            .WithName("CancelDownloadTask")
            .WithSummary("取消下载任务")
            .WithDescription("取消正在进行或等待中的下载任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 重试下载任务
        group.MapPut("/{id}/retry", RetryTask)
            .WithName("RetryDownloadTask")
            .WithSummary("重试失败的下载任务")
            .WithDescription("重试状态为失败的下载任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 删除下载任务
        group.MapDelete("/{id}", DeleteTask)
            .WithName("DeleteDownloadTask")
            .WithSummary("删除下载任务")
            .WithDescription("删除指定的下载任务记录")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);
    }

    private static string GetUserId(ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    }

    private static async Task<IResult> GetStats(
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var stats = await downloadService.GetStatsAsync(userId);
        return Results.Ok(ApiResponse<DownloadStatsDto>.Ok(stats));
    }

    private static async Task<IResult> GetTasks(
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct,
        [FromQuery] DownloadStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = GetUserId(user);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var tasks = await downloadService.GetTasksAsync(userId, status, page, pageSize);
        return Results.Ok(ApiResponse<PagedResult<DownloadTaskDto>>.Ok(tasks));
    }

    private static async Task<IResult> GetTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var task = await downloadService.GetTaskAsync(id, userId);
        return task != null 
            ? Results.Ok(ApiResponse<DownloadTaskDto>.Ok(task)) 
            : Results.NotFound(ApiResponse<object>.Fail("DOWNLOAD_NOT_FOUND", "下载任务不存在"));
    }

    private static async Task<IResult> CreateTask(
        CreateDownloadRequest request,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var result = await downloadService.CreateTaskAsync(request, userId);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result, "下载任务已创建")) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_CREATE_FAILED", result.Message ?? "创建失败"));
    }

    private static async Task<IResult> PauseTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var result = await downloadService.PauseTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result)) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_PAUSE_FAILED", result.Message ?? "暂停失败"));
    }

    private static async Task<IResult> ResumeTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var result = await downloadService.ResumeTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result)) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_RESUME_FAILED", result.Message ?? "恢复失败"));
    }

    private static async Task<IResult> CancelTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var result = await downloadService.CancelTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result)) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_CANCEL_FAILED", result.Message ?? "取消失败"));
    }

    private static async Task<IResult> RetryTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct)
    {
        var userId = GetUserId(user);
        var result = await downloadService.RetryTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result)) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_RETRY_FAILED", result.Message ?? "重试失败"));
    }

    private static async Task<IResult> DeleteTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        CancellationToken ct,
        [FromQuery] bool deleteFile = false)
    {
        var userId = GetUserId(user);
        var result = await downloadService.DeleteTaskAsync(id, userId, deleteFile);
        return result.Success 
            ? Results.Ok(ApiResponse<DownloadOperationResult>.Ok(result)) 
            : Results.BadRequest(ApiResponse<object>.Fail("DOWNLOAD_DELETE_FAILED", result.Message ?? "删除失败"));
    }
}
