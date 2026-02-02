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
            .WithTags("Downloads")
            .RequireAuthorization();

        // 获取下载统计
        group.MapGet("/stats", GetStats)
            .WithName("GetDownloadStats")
            .WithSummary("获取下载统计概览");

        // 获取下载任务列表
        group.MapGet("", GetTasks)
            .WithName("GetDownloadTasks")
            .WithSummary("获取下载任务列表");

        // 获取下载任务详情
        group.MapGet("/{id}", GetTask)
            .WithName("GetDownloadTask")
            .WithSummary("获取下载任务详情");

        // 创建下载任务
        group.MapPost("", CreateTask)
            .WithName("CreateDownloadTask")
            .WithSummary("创建下载任务");

        // 暂停下载任务
        group.MapPut("/{id}/pause", PauseTask)
            .WithName("PauseDownloadTask")
            .WithSummary("暂停下载任务");

        // 恢复下载任务
        group.MapPut("/{id}/resume", ResumeTask)
            .WithName("ResumeDownloadTask")
            .WithSummary("恢复下载任务");

        // 取消下载任务
        group.MapPut("/{id}/cancel", CancelTask)
            .WithName("CancelDownloadTask")
            .WithSummary("取消下载任务");

        // 重试下载任务
        group.MapPut("/{id}/retry", RetryTask)
            .WithName("RetryDownloadTask")
            .WithSummary("重试失败的下载任务");

        // 删除下载任务
        group.MapDelete("/{id}", DeleteTask)
            .WithName("DeleteDownloadTask")
            .WithSummary("删除下载任务");
    }

    private static string GetUserId(ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    }

    private static async Task<IResult> GetStats(
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var stats = await downloadService.GetStatsAsync(userId);
        return Results.Ok(stats);
    }

    private static async Task<IResult> GetTasks(
        ClaimsPrincipal user,
        IDownloadService downloadService,
        [FromQuery] DownloadStatus? status = null)
    {
        var userId = GetUserId(user);
        var tasks = await downloadService.GetTasksAsync(userId, status);
        return Results.Ok(tasks);
    }

    private static async Task<IResult> GetTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var task = await downloadService.GetTaskAsync(id, userId);
        return task != null 
            ? Results.Ok(task) 
            : Results.NotFound(new { error = "下载任务不存在" });
    }

    private static async Task<IResult> CreateTask(
        CreateDownloadRequest request,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var result = await downloadService.CreateTaskAsync(request, userId);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> PauseTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var result = await downloadService.PauseTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> ResumeTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var result = await downloadService.ResumeTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> CancelTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var result = await downloadService.CancelTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RetryTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService)
    {
        var userId = GetUserId(user);
        var result = await downloadService.RetryTaskAsync(id, userId);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> DeleteTask(
        string id,
        ClaimsPrincipal user,
        IDownloadService downloadService,
        [FromQuery] bool deleteFile = false)
    {
        var userId = GetUserId(user);
        var result = await downloadService.DeleteTaskAsync(id, userId, deleteFile);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }
}
