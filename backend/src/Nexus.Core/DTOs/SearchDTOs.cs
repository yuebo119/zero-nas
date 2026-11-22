using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

/// <summary>
/// 搜索请求
/// </summary>
public record SearchRequest(
    /// <summary>
    /// 搜索关键词
    /// </summary>
    string Query,
    
    /// <summary>
    /// 搜索类型过滤（file, folder, image, video, audio, setting）
    /// </summary>
    string? Type = null,
    
    /// <summary>
    /// 页码
    /// </summary>
    int Page = 1,
    
    /// <summary>
    /// 每页数量
    /// </summary>
    int PageSize = 20,
    
    /// <summary>
    /// 是否包含回收站中的文件
    /// </summary>
    bool IncludeDeleted = false
);

/// <summary>
/// 搜索结果项
/// </summary>
public record SearchResultItem(
    /// <summary>
    /// 项目 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 类型（file, folder, image, video, audio, setting）
    /// </summary>
    string Type,
    
    /// <summary>
    /// 标题/名称
    /// </summary>
    string Title,
    
    /// <summary>
    /// 路径
    /// </summary>
    string? Path,
    
    /// <summary>
    /// MIME 类型
    /// </summary>
    string? MimeType,
    
    /// <summary>
    /// 文件大小
    /// </summary>
    long? Size,
    
    /// <summary>
    /// 缩略图 URL
    /// </summary>
    string? ThumbnailUrl,
    
    /// <summary>
    /// 匹配的高亮片段
    /// </summary>
    string? Highlight,
    
    /// <summary>
    /// 相关性得分
    /// </summary>
    double Score,
    
    /// <summary>
    /// 更新时间
    /// </summary>
    DateTime UpdatedAt
)
{
    /// <summary>
    /// 从文件实体创建搜索结果
    /// </summary>
    public static SearchResultItem FromFileItem(FileItem item, string query, string? thumbnailBaseUrl = null)
    {
        // 确定类型
        var type = item.IsDirectory ? "folder" : DetermineFileType(item.MimeType);
        
        // 生成高亮文本
        var highlight = GenerateHighlight(item.Name, query);
        
        // 计算相关性得分
        var score = CalculateScore(item.Name, query);
        
        return new SearchResultItem(
            item.Id,
            type,
            item.Name,
            item.Path,
            item.MimeType,
            item.Size,
            !item.IsDirectory && item.MimeType != null && item.MimeType.StartsWith("image/")
                ? $"{thumbnailBaseUrl}/{item.Id}/thumbnail"
                : null,
            highlight,
            score,
            item.UpdatedAt
        );
    }
    
    /// <summary>
    /// 根据 MIME 类型确定文件类型
    /// </summary>
    private static string DetermineFileType(string? mimeType)
    {
        if (string.IsNullOrEmpty(mimeType))
            return "file";
            
        if (mimeType.StartsWith("image/"))
            return "image";
        if (mimeType.StartsWith("video/"))
            return "video";
        if (mimeType.StartsWith("audio/"))
            return "audio";
            
        return "file";
    }
    
    /// <summary>
    /// 生成高亮文本
    /// </summary>
    private static string GenerateHighlight(string text, string query)
    {
        // 高亮结果会被前端当作 HTML 渲染，文本部分必须转义（只保留 <mark> 标签）
        if (string.IsNullOrEmpty(query))
            return System.Net.WebUtility.HtmlEncode(text);
            
        // 使用 <mark> 标签包裹匹配的关键词
        var index = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            var before = System.Net.WebUtility.HtmlEncode(text[..index]);
            var match = System.Net.WebUtility.HtmlEncode(text.Substring(index, query.Length));
            var after = System.Net.WebUtility.HtmlEncode(text[(index + query.Length)..]);
            return $"{before}<mark>{match}</mark>{after}";
        }
        
        return System.Net.WebUtility.HtmlEncode(text);
    }
    
    /// <summary>
    /// 计算相关性得分
    /// </summary>
    private static double CalculateScore(string text, string query)
    {
        if (string.IsNullOrEmpty(query))
            return 0;
            
        var lowerText = text.ToLowerInvariant();
        var lowerQuery = query.ToLowerInvariant();
        
        // 完全匹配得分最高
        if (lowerText == lowerQuery)
            return 100;
            
        // 以关键词开头得分较高
        if (lowerText.StartsWith(lowerQuery))
            return 80;
            
        // 包含关键词
        if (lowerText.Contains(lowerQuery))
            return 60;
            
        // 部分匹配
        var matchCount = lowerQuery.Count(c => lowerText.Contains(c));
        return (double)matchCount / lowerQuery.Length * 40;
    }
}

/// <summary>
/// 搜索响应
/// </summary>
public record SearchResponse(
    /// <summary>
    /// 搜索结果列表
    /// </summary>
    IEnumerable<SearchResultItem> Items,
    
    /// <summary>
    /// 分页信息
    /// </summary>
    PaginationDto Pagination,
    
    /// <summary>
    /// 搜索耗时（毫秒）
    /// </summary>
    long ElapsedMs,
    
    /// <summary>
    /// 搜索关键词
    /// </summary>
    string Query
);

/// <summary>
/// 搜索建议
/// </summary>
public record SearchSuggestion(
    /// <summary>
    /// 建议文本
    /// </summary>
    string Text,
    
    /// <summary>
    /// 建议类型（recent, popular, file, folder）
    /// </summary>
    string Type,
    
    /// <summary>
    /// 匹配次数/热度
    /// </summary>
    int Count
);

/// <summary>
/// 搜索建议响应
/// </summary>
public record SearchSuggestionsResponse(
    /// <summary>
    /// 建议列表
    /// </summary>
    IEnumerable<SearchSuggestion> Suggestions
);

/// <summary>
/// 搜索历史记录
/// </summary>
public record SearchHistoryItem(
    /// <summary>
    /// 记录 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 搜索关键词
    /// </summary>
    string Query,
    
    /// <summary>
    /// 搜索时间
    /// </summary>
    DateTime SearchedAt,
    
    /// <summary>
    /// 结果数量
    /// </summary>
    int ResultCount
);

/// <summary>
/// 搜索历史响应
/// </summary>
public record SearchHistoryResponse(
    /// <summary>
    /// 历史记录列表
    /// </summary>
    IEnumerable<SearchHistoryItem> Items
);

/// <summary>
/// 设置项搜索结果
/// </summary>
public record SettingSearchResult(
    /// <summary>
    /// 设置项 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 设置项名称
    /// </summary>
    string Name,
    
    /// <summary>
    /// 设置项描述
    /// </summary>
    string Description,
    
    /// <summary>
    /// 设置页面路径
    /// </summary>
    string Path,
    
    /// <summary>
    /// 设置分类
    /// </summary>
    string Category
);
