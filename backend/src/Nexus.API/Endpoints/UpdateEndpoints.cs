using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Shared.Constants;

namespace Nexus.API.Endpoints;

/// <summary>
/// 系统更新端到端端点：GitHub Release 检测、升级包下载与升级脚本。
/// 状态与下载进度所有已登录用户可读；检查、下载、取消与脚本下载仅管理员。
/// </summary>
public static class UpdateEndpoints
{
    public static IEndpointRouteBuilder MapUpdateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/system/update")
            .WithTags("系统更新")
            .WithDescription("GitHub Release 版本检测、升级包下载与升级指引")
            .RequireAuthorization();

        group.MapGet("/status", GetStatusAsync)
            .WithName("GetUpdateStatus")
            .WithSummary("获取更新状态")
            .WithDescription("返回当前版本、最近检查结果、可用新版本与发布说明、升级步骤、运行环境与升级包下载进度")
            .Produces<ApiResponse<UpdateStatusDto>>(StatusCodes.Status200OK);

        group.MapPost("/check", CheckUpdateAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("CheckUpdate")
            .WithSummary("立即检查 GitHub 最新发布版本（管理员）")
            .WithDescription("请求 GitHub Releases API 并比对当前版本；并发请求共享同一次检查")
            .Produces<ApiResponse<UpdateStatusDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/download", StartDownloadAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("DownloadUpdatePackage")
            .WithSummary("下载升级包（管理员）")
            .WithDescription("后台下载当前最新版本的升级包（优先发布附件，其次 GitHub 源码归档），支持进度查询与取消")
            .Produces<ApiResponse<UpdateDownloadProgressDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapGet("/download/progress", GetDownloadProgress)
            .WithName("GetUpdateDownloadProgress")
            .WithSummary("获取升级包下载进度")
            .WithDescription("读取当前/最近一次升级包下载与校验进度")
            .Produces<ApiResponse<UpdateDownloadProgressDto>>(StatusCodes.Status200OK);

        group.MapPost("/download/cancel", CancelDownloadAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("CancelUpdateDownload")
            .WithSummary("取消升级包下载（管理员）")
            .Produces<ApiResponse<UpdateDownloadProgressDto>>(StatusCodes.Status200OK);

        group.MapGet("/upgrade-script", GetUpgradeScriptAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("GetUpdateUpgradeScript")
            .WithSummary("获取升级脚本（管理员）")
            .WithDescription("按当前部署环境（Docker/原生）与操作系统生成升级脚本文本")
            .Produces<ApiResponse<UpdateUpgradeScriptDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        return app;
    }

    private static async Task<IResult> GetStatusAsync(IUpdateService updateService, CancellationToken ct)
    {
        var status = await updateService.GetStatusAsync(ct);
        return Results.Ok(ApiResponse<UpdateStatusDto>.Ok(status));
    }

    private static async Task<IResult> CheckUpdateAsync(IUpdateService updateService, CancellationToken ct)
    {
        try
        {
            var status = await updateService.CheckNowAsync(ct);
            var message = status.UpdateAvailable
                ? $"发现新版本 v{status.LatestRelease?.Version}"
                : "当前已是最新版本";
            return Results.Ok(ApiResponse<UpdateStatusDto>.Ok(status, message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidOperation, ex.Message));
        }
    }

    private static async Task<IResult> StartDownloadAsync(IUpdateService updateService, CancellationToken ct)
    {
        try
        {
            var progress = await updateService.StartDownloadAsync(ct);
            return Results.Ok(ApiResponse<UpdateDownloadProgressDto>.Ok(progress, "升级包下载已开始"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidArgument, ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidOperation, ex.Message));
        }
    }

    private static IResult GetDownloadProgress(IUpdateService updateService)
    {
        return Results.Ok(ApiResponse<UpdateDownloadProgressDto>.Ok(updateService.GetDownloadProgress()));
    }

    private static async Task<IResult> CancelDownloadAsync(IUpdateService updateService, CancellationToken ct)
    {
        var progress = await updateService.CancelDownloadAsync(ct);
        return Results.Ok(ApiResponse<UpdateDownloadProgressDto>.Ok(progress, "已请求取消升级包下载"));
    }

    private static async Task<IResult> GetUpgradeScriptAsync(IUpdateService updateService, CancellationToken ct)
    {
        try
        {
            var script = await updateService.GetUpgradeScriptAsync(ct);
            return Results.Ok(ApiResponse<UpdateUpgradeScriptDto>.Ok(script));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidOperation, ex.Message));
        }
    }
}
