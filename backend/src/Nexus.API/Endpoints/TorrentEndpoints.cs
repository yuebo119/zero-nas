using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// BT/PT 下载 API 端点（MonoTorrent）
/// </summary>
public static class TorrentEndpoints
{
    /// <summary>
    /// 注册 BT/PT 下载相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapTorrentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/torrents")
            .WithTags("BT下载")
            .WithDescription("BT/PT/磁力下载任务管理（MonoTorrent 引擎）")
            .RequireAuthorization();

        group.MapPost("/magnet", AddMagnetAsync)
            .WithName("AddMagnetTask")
            .WithSummary("添加磁力链接任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/file", AddTorrentFileAsync)
            .WithName("AddTorrentFileTask")
            .WithSummary("添加种子文件任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapGet("/", ListTasksAsync)
            .WithName("ListTorrentTasks")
            .WithSummary("任务列表（进度/速度/状态）")
            .Produces<ApiResponse<List<TorrentTaskDto>>>(StatusCodes.Status200OK);

        group.MapPost("/{id}/pause", PauseAsync)
            .WithName("PauseTorrentTask")
            .WithSummary("暂停任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapPost("/{id}/resume", ResumeAsync)
            .WithName("ResumeTorrentTask")
            .WithSummary("恢复任务")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapDelete("/{id}", RemoveAsync)
            .WithName("RemoveTorrentTask")
            .WithSummary("移除任务（deleteData=true 同时删除已下载文件）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        return app;
    }

    private static async Task<IResult> AddMagnetAsync(
        [FromBody] AddMagnetRequest request,
        ITorrentService torrentService)
    {
        try
        {
            var taskId = await torrentService.AddMagnetAsync(request.MagnetLink);
            return Results.Ok(ApiResponse<object>.Ok(new { TaskId = taskId }, "任务已添加"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_MAGNET", ex.Message));
        }
    }

    private static async Task<IResult> AddTorrentFileAsync(
        [FromBody] AddTorrentFileRequest request,
        ITorrentService torrentService)
    {
        try
        {
            var taskId = await torrentService.AddTorrentFileAsync(request.File);
            return Results.Ok(ApiResponse<object>.Ok(new { TaskId = taskId }, "任务已添加"));
        }
        catch (Exception ex) when (ex is ArgumentException or FileNotFoundException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TORRENT", ex.Message));
        }
    }

    private static IResult ListTasksAsync(ITorrentService torrentService)
    {
        var tasks = torrentService.ListTasks();
        return Results.Ok(ApiResponse<List<TorrentTaskDto>>.Ok(tasks));
    }

    private static async Task<IResult> PauseAsync(string id, ITorrentService torrentService)
    {
        var paused = await torrentService.PauseAsync(id);
        return paused
            ? Results.Ok(ApiResponse<object>.Ok(null, "已暂停"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }

    private static async Task<IResult> ResumeAsync(string id, ITorrentService torrentService)
    {
        var resumed = await torrentService.ResumeAsync(id);
        return resumed
            ? Results.Ok(ApiResponse<object>.Ok(null, "已恢复"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }

    private static async Task<IResult> RemoveAsync(
        string id,
        [FromQuery] bool? deleteData,
        ITorrentService torrentService)
    {
        var removed = await torrentService.RemoveAsync(id, deleteData ?? false);
        return removed
            ? Results.Ok(ApiResponse<object>.Ok(null, "已移除"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }
}

/// <summary>
/// 添加磁力任务请求
/// </summary>
public record AddMagnetRequest(string MagnetLink);

/// <summary>
/// 添加种子文件任务请求（File 为服务端可访问的种子文件路径）
/// </summary>
public record AddTorrentFileRequest(string File);
