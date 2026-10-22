using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 目录快照 API 端点
/// 硬链接快照 + 保留期 + WORM 锁定，防误删与改名覆盖型勒索
/// </summary>
public static class SnapshotEndpoints
{
    /// <summary>
    /// 注册快照相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapSnapshotEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/snapshots")
            .WithTags("目录快照")
            .WithDescription("目录快照管理接口（硬链接快照、保留期、WORM 锁定）")
            .RequireAuthorization();

        group.MapPost("/", CreateSnapshotAsync)
            .WithName("CreateSnapshot")
            .WithSummary("创建目录快照")
            .WithDescription("对指定目录创建硬链接快照；跨卷或不支持硬链接时自动回退为复制")
            .Produces<ApiResponse<SnapshotDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapGet("/", GetSnapshotsAsync)
            .WithName("GetSnapshots")
            .WithSummary("获取快照列表")
            .Produces<ApiResponse<PagedResult<SnapshotDto>>>(StatusCodes.Status200OK);

        group.MapGet("/{id}", GetSnapshotByIdAsync)
            .WithName("GetSnapshotById")
            .WithSummary("获取快照详情")
            .Produces<ApiResponse<SnapshotDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapGet("/{id}/files", GetSnapshotFilesAsync)
            .WithName("GetSnapshotFiles")
            .WithSummary("获取快照文件清单")
            .Produces<ApiResponse<List<SnapshotFileDto>>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/{id}/restore", RestoreSnapshotAsync)
            .WithName("RestoreSnapshot")
            .WithSummary("从快照恢复")
            .WithDescription("将快照内容写回源目录或指定目标目录（覆盖已存在文件）")
            .Produces<ApiResponse<SnapshotRestoreResultDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/{id}/lock", LockSnapshotAsync)
            .WithName("LockSnapshot")
            .WithSummary("WORM 锁定快照")
            .WithDescription("锁定期间禁止删除与自动清理；lockDays 传 null 为永久锁定")
            .Produces<ApiResponse<SnapshotDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/{id}/unlock", UnlockSnapshotAsync)
            .WithName("UnlockSnapshot")
            .WithSummary("解锁快照")
            .Produces<ApiResponse<SnapshotDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id}", DeleteSnapshotAsync)
            .WithName("DeleteSnapshot")
            .WithSummary("删除快照")
            .WithDescription("锁定中的快照拒绝删除")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CreateSnapshotAsync(
        [FromBody] CreateSnapshotRequest request,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var snapshot = await snapshotService.CreateAsync(request, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<SnapshotDto>.Ok(snapshot, "快照创建成功"));
        }
        catch (Exception ex) when (ex is ArgumentException or DirectoryNotFoundException or InvalidOperationException or UnauthorizedAccessException)
        {
            var status = ex is UnauthorizedAccessException ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest;
            var code = ex is UnauthorizedAccessException ? "SNAPSHOT_FORBIDDEN" : "SNAPSHOT_ERROR";
            return Results.Json(ApiResponse<object>.Fail(code, ex.Message), statusCode: status);
        }
    }

    private static async Task<IResult> GetSnapshotsAsync(
        HttpContext context,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var effectivePage = page is null or < 1 ? 1 : page.Value;
        var effectivePageSize = pageSize is null or < 1 or > 100 ? 20 : pageSize.Value;
        var result = await snapshotService.GetListAsync(effectivePage, effectivePageSize, userId, isAdmin, ct);
        return Results.Ok(ApiResponse<PagedResult<SnapshotDto>>.Ok(result));
    }

    private static async Task<IResult> GetSnapshotByIdAsync(
        string id,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var snapshot = await snapshotService.GetByIdAsync(id, userId, isAdmin, ct);
        return snapshot == null
            ? Results.NotFound(ApiResponse<object>.Fail("SNAPSHOT_NOT_FOUND", "快照不存在"))
            : Results.Ok(ApiResponse<SnapshotDto>.Ok(snapshot));
    }

    private static async Task<IResult> GetSnapshotFilesAsync(
        string id,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var files = await snapshotService.GetFilesAsync(id, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<List<SnapshotFileDto>>.Ok(files));
        }
        catch (Exception ex) when (ex is InvalidOperationException or DirectoryNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("SNAPSHOT_ERROR", ex.Message));
        }
    }

    private static async Task<IResult> RestoreSnapshotAsync(
        string id,
        [FromBody] RestoreSnapshotRequest request,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var result = await snapshotService.RestoreAsync(id, request, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<SnapshotRestoreResultDto>.Ok(result, "恢复完成"));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(ApiResponse<object>.Fail("SNAPSHOT_FORBIDDEN", ex.Message),
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (Exception ex) when (ex is InvalidOperationException or DirectoryNotFoundException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SNAPSHOT_ERROR", ex.Message));
        }
    }

    private static async Task<IResult> LockSnapshotAsync(
        string id,
        [FromQuery] int? lockDays,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var snapshot = await snapshotService.LockAsync(id, lockDays, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<SnapshotDto>.Ok(snapshot, "快照已锁定"));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SNAPSHOT_ERROR", ex.Message));
        }
    }

    private static async Task<IResult> UnlockSnapshotAsync(
        string id,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var snapshot = await snapshotService.UnlockAsync(id, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<SnapshotDto>.Ok(snapshot, "快照已解锁"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SNAPSHOT_ERROR", ex.Message));
        }
    }

    private static async Task<IResult> DeleteSnapshotAsync(
        string id,
        HttpContext context,
        ISnapshotService snapshotService,
        CancellationToken ct)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            await snapshotService.DeleteAsync(id, userId, isAdmin, ct);
            return Results.Ok(ApiResponse<object>.Ok(null, "快照已删除"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SNAPSHOT_ERROR", ex.Message));
        }
    }

    /// <summary>调用者身份与管理员标记</summary>
    private static (string? UserId, bool IsAdmin) GetCaller(HttpContext context) =>
        (context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.User.IsInRole("Admin"));
}
