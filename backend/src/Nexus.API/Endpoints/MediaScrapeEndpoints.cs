using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 影视刮削 API 端点（TMDB）
/// </summary>
public static class MediaScrapeEndpoints
{
    /// <summary>
    /// 注册影视刮削相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapMediaScrapeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/media/scrape")
            .WithTags("影视刮削")
            .WithDescription("TMDB 元数据刮削（海报墙数据源）")
            .RequireAuthorization();

        group.MapGet("/status", GetStatusAsync)
            .WithName("GetScrapeStatus")
            .WithSummary("刮削配置状态")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapPut("/settings", UpdateSettingsAsync)
            .WithName("UpdateScrapeSettings")
            .WithSummary("保存 TMDB API Key（管理员）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapPost("/search", SearchAsync)
            .WithName("ScrapeSearch")
            .WithSummary("按文件名搜索匹配影片")
            .WithDescription("解析文件名得到标题与年份，返回 TMDB 候选列表")
            .Produces<ApiResponse<ScrapeSearchResponse>>(StatusCodes.Status200OK);

        group.MapPost("/apply", ApplyAsync)
            .WithName("ScrapeApply")
            .WithSummary("应用刮削结果到文件")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/batch", BatchAsync)
            .WithName("ScrapeBatch")
            .WithSummary("批量刮削缺失元数据的视频")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        return app;
    }

    private static async Task<IResult> GetStatusAsync(ITmdbService tmdbService)
    {
        var configured = await tmdbService.IsConfiguredAsync();
        return Results.Ok(ApiResponse<object>.Ok(new { Configured = configured }));
    }

    private static async Task<IResult> UpdateSettingsAsync(
        [FromBody] UpdateScrapeSettingsRequest request,
        HttpContext context,
        ITmdbService tmdbService)
    {
        if (!context.User.IsInRole("Admin"))
        {
            return Results.Forbid();
        }

        await tmdbService.SetApiKeyAsync(request.ApiKey ?? string.Empty);
        return Results.Ok(ApiResponse<object>.Ok(null, "API Key 已保存"));
    }

    private static async Task<IResult> SearchAsync(
        [FromBody] ScrapeSearchRequest request,
        ITmdbService tmdbService)
    {
        if (string.IsNullOrWhiteSpace(request.FileName))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("EMPTY_FILE_NAME", "文件名不能为空"));
        }

        try
        {
            var (title, year) = tmdbService.ParseFileName(request.FileName);
            var candidates = string.IsNullOrWhiteSpace(title)
                ? []
                : await tmdbService.SearchAsync(title);

            return Results.Ok(ApiResponse<ScrapeSearchResponse>.Ok(new ScrapeSearchResponse(
                title, year, candidates)));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SCRAPE_NOT_CONFIGURED", ex.Message));
        }
    }

    private static async Task<IResult> ApplyAsync(
        [FromBody] ScrapeApplyRequest request,
        HttpContext context,
        ITmdbService tmdbService)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 非管理员只能写自己文件的元数据；管理员保留全库操作能力
        var ownerScope = isAdmin ? null : userId;

        try
        {
            var applied = await tmdbService.ApplyToFileAsync(
                request.FileId, request.TmdbId, request.MediaKind, ownerScope);
            return applied
                ? Results.Ok(ApiResponse<object>.Ok(null, "刮削结果已应用"))
                : Results.BadRequest(ApiResponse<object>.Fail("SCRAPE_APPLY_FAILED", "应用失败（文件或影片不存在）"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SCRAPE_NOT_CONFIGURED", ex.Message));
        }
    }

    private static async Task<IResult> BatchAsync(
        [FromQuery] int? limit,
        HttpContext context,
        ITmdbService tmdbService)
    {
        var (userId, isAdmin) = GetCaller(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var effectiveLimit = limit is null or < 1 or > 500 ? 50 : limit.Value;
            var scraped = await tmdbService.ScrapeMissingVideosAsync(
                effectiveLimit, isAdmin ? null : userId);
            return Results.Ok(ApiResponse<object>.Ok(new { Scraped = scraped }, "批量刮削完成"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SCRAPE_NOT_CONFIGURED", ex.Message));
        }
    }

    /// <summary>调用者身份：管理员返回 (id, true)，普通用户 (id, false)</summary>
    private static (string? UserId, bool IsAdmin) GetCaller(HttpContext context) =>
        (context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.User.IsInRole("Admin"));
}

/// <summary>
/// 刮削设置请求
/// </summary>
public record UpdateScrapeSettingsRequest(string? ApiKey);

/// <summary>
/// 刮削搜索请求
/// </summary>
public record ScrapeSearchRequest(string FileName);

/// <summary>
/// 刮削搜索响应（解析出的标题/年份 + 候选列表）
/// </summary>
public record ScrapeSearchResponse(string ParsedTitle, int? ParsedYear, List<TmdbSearchResult> Candidates);

/// <summary>
/// 刮削应用请求
/// </summary>
public record ScrapeApplyRequest(string FileId, int TmdbId, string MediaKind);
