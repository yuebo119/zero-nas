using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 分享相关 API 端点
/// </summary>
public static class ShareEndpoints
{
    public static void MapShareEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/share")
            .WithTags("分享管理");

        // 创建分享链接
        group.MapPost("/", CreateShare)
            .WithName("CreateShare")
            .WithSummary("创建分享链接")
            .RequireAuthorization();

        // 创建批量分享链接（多文件打包为 ZIP）
        group.MapPost("/batch", CreateBatchShare)
            .WithName("CreateBatchShare")
            .WithSummary("创建批量分享链接（多文件打包为 ZIP）")
            .RequireAuthorization();

        // 获取用户的分享列表
        group.MapGet("/", GetUserShares)
            .WithName("GetUserShares")
            .WithSummary("获取用户的分享列表")
            .RequireAuthorization();

        // 获取分享信息（公开访问）
        group.MapGet("/{token}", GetShareInfo)
            .WithName("GetShareInfo")
            .WithSummary("获取分享信息");

        // 验证分享密码
        group.MapPost("/{token}/verify", VerifySharePassword)
            .WithName("VerifySharePassword")
            .WithSummary("验证分享密码");

        // 通过分享下载文件
        group.MapGet("/{token}/download", DownloadByShare)
            .WithName("DownloadByShare")
            .WithSummary("通过分享下载文件");

        // 更新分享链接
        group.MapPut("/{shareId}", UpdateShare)
            .WithName("UpdateShare")
            .WithSummary("更新分享链接设置")
            .RequireAuthorization();

        // 删除分享链接
        group.MapDelete("/{shareId}", DeleteShare)
            .WithName("DeleteShare")
            .WithSummary("删除分享链接")
            .RequireAuthorization();
    }

    /// <summary>
    /// 创建分享链接
    /// </summary>
    private static async Task<IResult> CreateShare(
        [FromBody] CreateShareRequest request,
        IShareService shareService)
    {
        var result = await shareService.CreateShareLinkAsync(request);
        return Results.Ok(ApiResponse<ShareLinkDto>.Ok(result, "分享链接创建成功"));
    }

    /// <summary>
    /// 创建批量分享链接（多文件打包为 ZIP）
    /// </summary>
    private static async Task<IResult> CreateBatchShare(
        [FromBody] CreateBatchShareRequest request,
        IShareService shareService)
    {
        if (request.FileIds == null || request.FileIds.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILES_REQUIRED", "请选择要分享的文件"));
        }

        var result = await shareService.CreateBatchShareLinkAsync(request);
        return Results.Ok(ApiResponse<ShareLinkDto>.Ok(result, "批量分享链接创建成功"));
    }

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    private static async Task<IResult> GetUserShares(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        IShareService shareService)
    {
        var result = await shareService.GetUserSharesAsync(
            Math.Max(1, page), 
            Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 100));
        return Results.Ok(ApiResponse<PagedResult<ShareLinkDto>>.Ok(result));
    }

    /// <summary>
    /// 获取分享信息
    /// </summary>
    private static async Task<IResult> GetShareInfo(
        string token,
        IShareService shareService)
    {
        var result = await shareService.GetShareByTokenAsync(token);
        return Results.Ok(ApiResponse<ShareInfoDto>.Ok(result));
    }

    /// <summary>
    /// 验证分享密码
    /// </summary>
    private static async Task<IResult> VerifySharePassword(
        string token,
        [FromBody] ValidateSharePasswordRequest request,
        IShareService shareService)
    {
        var isValid = await shareService.ValidateSharePasswordAsync(token, request.Password);
        return Results.Ok(ApiResponse<bool>.Ok(isValid, isValid ? "密码正确" : "密码错误"));
    }

    /// <summary>
    /// 通过分享下载文件
    /// </summary>
    private static async Task<IResult> DownloadByShare(
        string token,
        [FromQuery] string? password,
        IShareService shareService)
    {
        var result = await shareService.DownloadByShareAsync(token, password);
        
        return Results.File(
            result.Stream,
            result.ContentType,
            result.FileName,
            enableRangeProcessing: true);
    }

    /// <summary>
    /// 更新分享链接
    /// </summary>
    private static async Task<IResult> UpdateShare(
        string shareId,
        [FromBody] UpdateShareRequest request,
        IShareService shareService)
    {
        var result = await shareService.UpdateShareAsync(shareId, request);
        return Results.Ok(ApiResponse<ShareLinkDto>.Ok(result, "分享链接已更新"));
    }

    /// <summary>
    /// 删除分享链接
    /// </summary>
    private static async Task<IResult> DeleteShare(
        string shareId,
        IShareService shareService)
    {
        await shareService.DeleteShareAsync(shareId);
        return Results.Ok(ApiResponse<object>.Ok(null!, "分享链接已删除"));
    }
}
