using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 全文检索 API 端点（Lucene.NET，对标 TrueNAS TrueSearch）
/// </summary>
public static class FullTextSearchEndpoints
{
    /// <summary>
    /// 注册全文检索相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapFullTextSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/search/fulltext")
            .WithTags("全文检索")
            .WithDescription("文件名与文本内容的全文检索（Lucene.NET）")
            .RequireAuthorization();

        group.MapGet("/", SearchAsync)
            .WithName("FullTextSearch")
            .WithSummary("全文检索")
            .WithDescription("检索用户名下文件的文件名与文本内容，文件名命中权重更高")
            .Produces<ApiResponse<List<FullTextSearchHit>>>(StatusCodes.Status200OK);

        group.MapPost("/reindex", ReindexAsync)
            .WithName("ReindexFullText")
            .WithSummary("重建全文索引")
            .WithDescription("清空索引并遍历全部文件重建（文件量大时耗时较久）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            // 全库重建会清空所有人的索引并遍历全部文件：只允许管理员触发。
            .RequireAuthorization("AdminOnly");

        return app;
    }

    private static async Task<IResult> SearchAsync(
        [FromQuery] string q,
        [FromQuery] int? limit,
        HttpContext context,
        IFullTextSearchService fullTextSearchService)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(q))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("EMPTY_QUERY", "检索词不能为空"));
        }

        var effectiveLimit = limit is null or < 1 or > 200 ? 50 : limit.Value;
        var hits = fullTextSearchService.Search(userId, q, effectiveLimit);

        return Results.Ok(ApiResponse<List<FullTextSearchHit>>.Ok(hits.ToList()));
    }

    private static async Task<IResult> ReindexAsync(
        HttpContext context,
        IFullTextSearchService fullTextSearchService,
        IFileRepository fileRepository)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        fullTextSearchService.ClearIndex();

        var indexed = 0;
        var page = 1;
        const int pageSize = 500;

        while (true)
        {
            var (items, total) = await fileRepository.GetAllForIndexingAsync(page, pageSize);
            var fileList = items.ToList();
            if (fileList.Count == 0) break;

            // 图片靠 OCR 文字进入全文检索，按页批量取回后逐条索引
            var ocrTexts = await fileRepository.GetOcrTextsAsync(
                fileList.Where(f => !f.IsDirectory).Select(f => f.Id));

            foreach (var file in fileList)
            {
                if (file.IsDirectory) continue;
                ocrTexts.TryGetValue(file.Id, out var ocrText);
                fullTextSearchService.IndexFile(file, ocrText);
                indexed++;
            }

            if (page * pageSize >= total) break;
            page++;
        }

        return Results.Ok(ApiResponse<object>.Ok(new { IndexedFiles = indexed }, "索引重建完成"));
    }
}
