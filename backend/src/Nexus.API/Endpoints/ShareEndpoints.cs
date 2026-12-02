using Microsoft.AspNetCore.Mvc;
using Nexus.API.Filters;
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
            .WithTags("分享管理")
            .WithDescription("文件分享链接的创建、管理和访问");

        // 创建分享链接
        group.MapPost("/", CreateShare)
            .WithName("CreateShare")
            .WithSummary("创建分享链接")
            .WithDescription("为指定文件创建分享链接，可设置密码、过期时间和最大下载次数")
            .Produces<ApiResponse<ShareLinkDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithValidation<CreateShareRequest>();

        // 创建批量分享链接（多文件打包为 ZIP）
        group.MapPost("/batch", CreateBatchShare)
            .WithName("CreateBatchShare")
            .WithSummary("创建批量分享链接（多文件打包为 ZIP）")
            .WithDescription("将多个文件打包为 ZIP 并创建分享链接，可设置密码、过期时间和最大下载次数")
            .Produces<ApiResponse<ShareLinkDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithValidation<CreateBatchShareRequest>();

        // 获取用户的分享列表
        group.MapGet("/", GetUserShares)
            .WithName("GetUserShares")
            .WithSummary("获取用户的分享列表")
            .WithDescription("获取当前用户创建的所有分享链接，支持分页")
            .Produces<ApiResponse<PagedResult<ShareLinkDto>>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        // 获取分享信息（公开访问）
        group.MapGet("/{token}", GetShareInfo)
            .WithName("GetShareInfo")
            .WithSummary("获取分享信息")
            .WithDescription("根据分享 Token 获取分享详情（公开访问，无需认证）")
            .RequireRateLimiting("share")
            .Produces<ApiResponse<ShareInfoDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 验证分享密码
        group.MapPost("/{token}/verify", VerifySharePassword)
            .WithName("VerifySharePassword")
            .WithSummary("验证分享密码")
            .WithDescription("验证加密分享链接的访问密码")
            .RequireRateLimiting("share")
            .Produces<ApiResponse<bool>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/{token}/download-ticket", CreateDownloadTicket)
            .WithName("CreateShareDownloadTicket")
            .WithSummary("获取一次性分享下载票据")
            .RequireRateLimiting("share");

        // 通过分享下载文件
        group.MapGet("/{token}/download", DownloadByShare)
            .WithName("DownloadByShare")
            .WithSummary("通过分享下载文件")
            .WithDescription("通过分享 Token 下载文件，加密分享需提供密码参数")
            .RequireRateLimiting("share")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 带文件名的下载路由（兼容不认 Content-Disposition 的客户端）
        // 有些下载管理器、旧浏览器、直接地址栏另存为会忽略响应头，
        // 用 URL 末段作为文件名；末段若是 "download" 就会存成无扩展名的文件。
        // 这条路由让 URL 自带真实文件名，响应头仍然照常返回。
        group.MapGet("/{token}/download/{fileName}", DownloadByShare)
            .WithName("DownloadByShareWithName")
            .WithSummary("通过分享下载文件（URL 带文件名）")
            .WithDescription("与 /{token}/download 等价，URL 末段携带文件名，供忽略 Content-Disposition 的客户端使用")
            .RequireRateLimiting("share")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 更新分享链接
        group.MapPut("/{shareId}", UpdateShare)
            .WithName("UpdateShare")
            .WithSummary("更新分享链接设置")
            .WithDescription("更新分享链接的过期时间、密码和最大下载次数")
            .Produces<ApiResponse<ShareLinkDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithValidation<UpdateShareRequest>();

        // 删除分享链接
        group.MapDelete("/{shareId}", DeleteShare)
            .WithName("DeleteShare")
            .WithSummary("删除分享链接")
            .WithDescription("删除指定的分享链接")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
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
        IShareService shareService,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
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
        [FromQuery] string? password,
        IShareService shareService)
    {
        var result = await shareService.GetShareByTokenAsync(token, password);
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
    /// <remarks>
    /// 两条路由共用本方法：
    /// - /{token}/download            → fileName 为 null
    /// - /{token}/download/{fileName} → fileName 仅用于让 URL 末段带扩展名，
    ///   响应里的文件名仍以实际文件记录为准（防止伪造路径或误导）。
    /// </remarks>
    private static async Task<IResult> CreateDownloadTicket(
        string token,
        [FromBody] ShareDownloadTicketRequest request,
        IShareService shareService,
        CancellationToken ct)
    {
        var ticket = await shareService.CreateDownloadTicketAsync(token, request.Password, ct);
        return Results.Ok(ApiResponse<object>.Ok(new { ticket }));
    }

    private static async Task<IResult> DownloadByShare(
        string token,
        [FromQuery] string? password,
        [FromQuery] string? ticket,
        [FromHeader(Name = "X-Share-Password")] string? headerPassword,
        IShareService shareService,
        CancellationToken ct,
        string? fileName = null)
    {
        // 票据路径供浏览器直接导航，密码不进入 URL；旧客户端仍可走密码头。
        var effectivePassword = string.IsNullOrEmpty(headerPassword) ? password : headerPassword;
        var result = !string.IsNullOrEmpty(ticket)
            ? await shareService.DownloadByTicketAsync(token, ticket, ct)
            : await shareService.DownloadByShareAsync(token, effectivePassword, ct);
        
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
    private sealed record ShareDownloadTicketRequest(string? Password);

    private static async Task<IResult> DeleteShare(
        string shareId,
        IShareService shareService)
    {
        await shareService.DeleteShareAsync(shareId);
        return Results.Ok(ApiResponse<object>.Ok(null!, "分享链接已删除"));
    }
}
