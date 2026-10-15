using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 搜索 API 端点
/// </summary>
public static class SearchEndpoints
{
    /// <summary>
    /// 注册搜索相关的 API 端点
    /// </summary>
    public static void MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/search")
            .WithTags("搜索")
            .RequireAuthorization();

        // GET /api/v1/search - 全局搜索
        group.MapGet("", Search)
            .WithName("Search")
            .WithSummary("全局搜索")
            .WithDescription("搜索文件、文件夹、设置项等内容")
            .Produces<ApiResponse<SearchResponse>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/search/suggestions - 获取搜索建议
        group.MapGet("/suggestions", GetSuggestions)
            .WithName("GetSearchSuggestions")
            .WithSummary("获取搜索建议")
            .WithDescription("根据输入获取搜索建议和自动补全")
            .Produces<ApiResponse<SearchSuggestionsResponse>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/search/history - 获取搜索历史
        group.MapGet("/history", GetHistory)
            .WithName("GetSearchHistory")
            .WithSummary("获取搜索历史")
            .WithDescription("获取当前用户的搜索历史记录")
            .Produces<ApiResponse<SearchHistoryResponse>>(200)
            .Produces<ApiResponse<object>>(401);

        // DELETE /api/v1/search/history - 清除搜索历史
        group.MapDelete("/history", ClearHistory)
            .WithName("ClearSearchHistory")
            .WithSummary("清除搜索历史")
            .WithDescription("清除当前用户的所有搜索历史记录")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(401);

        // DELETE /api/v1/search/history/{id} - 删除单条搜索历史
        group.MapDelete("/history/{id}", DeleteHistoryItem)
            .WithName("DeleteSearchHistoryItem")
            .WithSummary("删除单条搜索历史")
            .WithDescription("删除指定的搜索历史记录")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(404);
    }

    /// <summary>
    /// 全局搜索
    /// </summary>
    private static async Task<IResult> Search(
        ISearchService searchService,
        [FromQuery(Name = "q")] string query,
        [FromQuery] string? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool includeDeleted = false)
    {
        // 参数验证
        if (string.IsNullOrWhiteSpace(query))
        {
            return Results.Ok(ApiResponse<SearchResponse>.Fail(
                "SEARCH_QUERY_REQUIRED", 
                "搜索关键词不能为空"));
        }

        // 限制参数范围
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize == 0 ? 20 : pageSize, 1, 100);

        var request = new SearchRequest(
            query.Trim(),
            type,
            page,
            pageSize,
            includeDeleted);

        var result = await searchService.SearchAsync(request);
        
        return Results.Ok(ApiResponse<SearchResponse>.Ok(result));
    }

    /// <summary>
    /// 获取搜索建议
    /// </summary>
    private static async Task<IResult> GetSuggestions(
        ISearchService searchService,
        [FromQuery(Name = "q")] string? query,
        [FromQuery] int limit = 10)
    {
        // 限制参数范围
        limit = Math.Clamp(limit == 0 ? 10 : limit, 1, 20);

        var result = await searchService.GetSuggestionsAsync(query ?? "", limit);
        
        return Results.Ok(ApiResponse<SearchSuggestionsResponse>.Ok(result));
    }

    /// <summary>
    /// 获取搜索历史
    /// </summary>
    private static async Task<IResult> GetHistory(
        ISearchService searchService,
        [FromQuery] int limit = 10)
    {
        // 限制参数范围
        limit = Math.Clamp(limit == 0 ? 10 : limit, 1, 50);

        var result = await searchService.GetHistoryAsync(limit);
        
        return Results.Ok(ApiResponse<SearchHistoryResponse>.Ok(result));
    }

    /// <summary>
    /// 清除搜索历史
    /// </summary>
    private static async Task<IResult> ClearHistory(ISearchService searchService)
    {
        await searchService.ClearHistoryAsync();
        
        return Results.Ok(ApiResponse<object>.Ok(null!, "搜索历史已清除"));
    }

    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    private static async Task<IResult> DeleteHistoryItem(
        string id,
        ISearchService searchService)
    {
        await searchService.DeleteHistoryItemAsync(id);
        
        return Results.Ok(ApiResponse<object>.Ok(null!, "搜索历史已删除"));
    }
}
