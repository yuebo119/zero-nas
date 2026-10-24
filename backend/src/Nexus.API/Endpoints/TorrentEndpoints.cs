using System.Security.Claims;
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
        HttpContext context,
        ITorrentService torrentService)
    {
        var (userId, _) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var taskId = await torrentService.AddMagnetAsync(request.MagnetLink, userId);
            return Results.Ok(ApiResponse<object>.Ok(new { TaskId = taskId }, "任务已添加"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_MAGNET", ex.Message));
        }
    }

    private static async Task<IResult> AddTorrentFileAsync(
        [FromBody] AddTorrentFileRequest request,
        HttpContext context,
        ITorrentService torrentService,
        ISettingsService settingsService)
    {
        var (userId, _) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            // 种子文件本身也按用户隔离：普通用户只能加载自己存储子树内的种子，
            // 避免借此读取他人目录内容或用错误码做存在性探测。
            var rootConfig = await settingsService.GetRootDirectoryAsync();
            var storageRoot = string.IsNullOrWhiteSpace(rootConfig.Path)
                ? Nexus.Core.Helpers.PathHelper.StorageRoot
                : rootConfig.Path;
            var allowedSeedRoot = Nexus.Core.Helpers.PathHelper.ResolveUserRoot(storageRoot, userId);

            var taskId = await torrentService.AddTorrentFileAsync(request.File, userId, allowedSeedRoot);
            return Results.Ok(ApiResponse<object>.Ok(new { TaskId = taskId }, "任务已添加"));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(ApiResponse<object>.Fail("TORRENT_FORBIDDEN", ex.Message),
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (Exception ex) when (ex is ArgumentException or FileNotFoundException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TORRENT", ex.Message));
        }
    }

    private static IResult ListTasksAsync(HttpContext context, ITorrentService torrentService)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var tasks = torrentService.ListTasks(userId, isAdmin);
        return Results.Ok(ApiResponse<List<TorrentTaskDto>>.Ok(tasks));
    }

    private static async Task<IResult> PauseAsync(string id, HttpContext context, ITorrentService torrentService)
    {
        var (userId, isAdmin) = GetCaller(context);
        var paused = await torrentService.PauseAsync(id, userId ?? string.Empty, isAdmin);
        return paused
            ? Results.Ok(ApiResponse<object>.Ok(null, "已暂停"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }

    private static async Task<IResult> ResumeAsync(string id, HttpContext context, ITorrentService torrentService)
    {
        var (userId, isAdmin) = GetCaller(context);
        var resumed = await torrentService.ResumeAsync(id, userId ?? string.Empty, isAdmin);
        return resumed
            ? Results.Ok(ApiResponse<object>.Ok(null, "已恢复"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }

    private static async Task<IResult> RemoveAsync(
        string id,
        [FromQuery] bool? deleteData,
        HttpContext context,
        ITorrentService torrentService)
    {
        var (userId, isAdmin) = GetCaller(context);
        var removed = await torrentService.RemoveAsync(id, deleteData ?? false, userId ?? string.Empty, isAdmin);
        return removed
            ? Results.Ok(ApiResponse<object>.Ok(null, "已移除"))
            : Results.NotFound(ApiResponse<object>.Fail("TASK_NOT_FOUND", "任务不存在"));
    }

    /// <summary>调用者身份与管理员标记</summary>
    private static (string? UserId, bool IsAdmin) GetCaller(HttpContext context) =>
        (context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.User.IsInRole("Admin"));
}

/// <summary>
/// 添加磁力任务请求
/// </summary>
public record AddMagnetRequest(string MagnetLink);

/// <summary>
/// 添加种子文件任务请求（File 为服务端可访问的种子文件路径）
/// </summary>
public record AddTorrentFileRequest(string File);
