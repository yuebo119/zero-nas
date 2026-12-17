using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Shared.Constants;

namespace Nexus.API.Endpoints;

/// <summary>
/// ffmpeg 检测与一键安装 API 端点（管理员下载安装，所有已登录用户可读状态）
/// </summary>
public static class FfmpegEndpoints
{
    public static IEndpointRouteBuilder MapFfmpegEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/system/ffmpeg")
            .WithTags("ffmpeg 工具")
            .WithDescription("检测 ffmpeg 可用性并从官方推荐构建源下载安装（视频封面依赖）")
            .RequireAuthorization();

        group.MapGet("/status", GetStatusAsync)
            .WithName("GetFfmpegStatus")
            .WithSummary("获取 ffmpeg 状态")
            .WithDescription("返回是否可用、版本、来源、项目/系统安装目录与最近一次安装进度")
            .Produces<ApiResponse<FfmpegStatusDto>>(StatusCodes.Status200OK);

        group.MapGet("/download/progress", GetProgress)
            .WithName("GetFfmpegDownloadProgress")
            .WithSummary("获取 ffmpeg 安装进度")
            .WithDescription("读取当前/最近一次下载安装的阶段、字节进度、错误与结果")
            .Produces<ApiResponse<FfmpegInstallProgressDto>>(StatusCodes.Status200OK);

        group.MapPost("/download", StartDownloadAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("DownloadFfmpeg")
            .WithSummary("下载并安装 ffmpeg（管理员）")
            .WithDescription("后台从官方推荐构建源下载最新版 ffmpeg，校验后安装到选定目录并自动配置可用")
            .Produces<ApiResponse<FfmpegInstallProgressDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/cancel", CancelDownloadAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("CancelFfmpegDownload")
            .WithSummary("取消 ffmpeg 下载安装（管理员）")
            .Produces<ApiResponse<FfmpegInstallProgressDto>>(StatusCodes.Status200OK);

        return app;
    }

    private static async Task<IResult> GetStatusAsync(IFfmpegService ffmpegService, CancellationToken ct)
    {
        var status = await ffmpegService.GetStatusAsync(ct);
        return Results.Ok(ApiResponse<FfmpegStatusDto>.Ok(status));
    }

    private static IResult GetProgress(IFfmpegService ffmpegService)
    {
        return Results.Ok(ApiResponse<FfmpegInstallProgressDto>.Ok(ffmpegService.GetProgress()));
    }

    private static async Task<IResult> StartDownloadAsync(
        [FromBody] StartFfmpegDownloadRequest request,
        IFfmpegService ffmpegService,
        CancellationToken ct)
    {
        try
        {
            var progress = await ffmpegService.StartDownloadAsync(request.Target, ct);
            return Results.Ok(ApiResponse<FfmpegInstallProgressDto>.Ok(progress, "ffmpeg 下载安装已开始"));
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

    private static async Task<IResult> CancelDownloadAsync(IFfmpegService ffmpegService, CancellationToken ct)
    {
        var progress = await ffmpegService.CancelDownloadAsync(ct);
        return Results.Ok(ApiResponse<FfmpegInstallProgressDto>.Ok(progress, "已请求取消 ffmpeg 下载"));
    }
}
