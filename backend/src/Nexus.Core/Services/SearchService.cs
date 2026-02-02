using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 搜索服务实现
/// 提供全局搜索、搜索建议、搜索历史等功能
/// </summary>
public class SearchService : ISearchService
{
    private readonly ISearchRepository _searchRepository;
    private readonly IAuthService _authService;
    private readonly ILogger<SearchService> _logger;
    
    // 缩略图 URL 基础路径
    private const string ThumbnailBaseUrl = "/api/v1/files";
    
    // 预定义的设置项（用于搜索设置）
    private static readonly List<SettingSearchResult> SettingItems = new()
    {
        new("general", "常规设置", "站点名称、语言、时区等基本配置", "/settings/general", "系统"),
        new("storage", "存储设置", "存储路径、配额、清理策略配置", "/settings/storage", "系统"),
        new("security", "安全设置", "密码策略、登录保护、防火墙配置", "/settings/security", "安全"),
        new("users", "用户管理", "用户列表、角色权限、配额管理", "/settings/users", "用户"),
        new("notifications", "通知设置", "邮件通知、推送通知配置", "/settings/notifications", "通知"),
        new("backup", "备份设置", "自动备份、备份策略配置", "/settings/backup", "数据"),
        new("theme", "主题设置", "主题切换、亮暗模式、自定义颜色", "/settings/theme", "外观"),
        new("docker", "Docker 管理", "容器管理、镜像管理、网络配置", "/settings/docker", "应用"),
        new("download", "下载设置", "下载路径、速度限制、BT 配置", "/settings/download", "下载"),
        new("ai", "AI 设置", "人脸识别、图像分类、模型配置", "/settings/ai", "智能"),
    };

    public SearchService(
        ISearchRepository searchRepository,
        IAuthService authService,
        ILogger<SearchService> logger)
    {
        _searchRepository = searchRepository;
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// 全局搜索
    /// </summary>
    public async Task<SearchResponse> SearchAsync(SearchRequest request)
    {
        var currentUser = await _authService.GetCurrentUserAsync();
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }
        
        var stopwatch = Stopwatch.StartNew();
        
        _logger.LogDebug("开始搜索: UserId={UserId}, Query={Query}, Type={Type}", 
            currentUser.Id, request.Query, request.Type);

        var results = new List<SearchResultItem>();
        var total = 0;

        // 搜索文件和文件夹
        if (string.IsNullOrEmpty(request.Type) || 
            request.Type is "file" or "folder" or "image" or "video" or "audio")
        {
            var (fileItems, fileTotal) = await _searchRepository.SearchFilesAsync(
                currentUser.Id,
                request.Query,
                request.Type,
                request.Page,
                request.PageSize,
                request.IncludeDeleted);

            results.AddRange(fileItems.Select(item => 
                SearchResultItem.FromFileItem(item, request.Query, ThumbnailBaseUrl)));
            total += fileTotal;
        }

        // 搜索设置项
        if (string.IsNullOrEmpty(request.Type) || request.Type == "setting")
        {
            var settingResults = SearchSettings(request.Query);
            results.AddRange(settingResults.Select(s => new SearchResultItem(
                s.Id,
                "setting",
                s.Name,
                s.Path,
                null,
                null,
                null,
                GenerateHighlight(s.Name, request.Query),
                CalculateSettingScore(s, request.Query),
                DateTime.UtcNow
            )));
            total += settingResults.Count;
        }

        // 按相关性得分排序
        results = results.OrderByDescending(r => r.Score).ToList();

        stopwatch.Stop();
        
        // 保存搜索历史
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            await SaveSearchHistoryAsync(currentUser.Id, request.Query, total);
        }

        _logger.LogInformation("搜索完成: Query={Query}, Total={Total}, ElapsedMs={ElapsedMs}", 
            request.Query, total, stopwatch.ElapsedMilliseconds);

        var pagination = PaginationDto.Create(request.Page, request.PageSize, total);
        
        return new SearchResponse(results, pagination, stopwatch.ElapsedMilliseconds, request.Query);
    }

    /// <summary>
    /// 获取搜索建议
    /// </summary>
    public async Task<SearchSuggestionsResponse> GetSuggestionsAsync(string query, int limit = 10)
    {
        var currentUser = await _authService.GetCurrentUserAsync();
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }

        var suggestions = new List<SearchSuggestion>();

        if (string.IsNullOrWhiteSpace(query))
        {
            // 如果没有输入，返回最近搜索和热门搜索
            var recentSearches = await _searchRepository.GetSearchHistoryAsync(currentUser.Id, 5);
            suggestions.AddRange(recentSearches.Select(h => new SearchSuggestion(
                h.Query,
                "recent",
                h.ResultCount
            )));

            var popularSearches = await _searchRepository.GetPopularSearchesAsync(5);
            suggestions.AddRange(popularSearches.Select(p => new SearchSuggestion(
                p.Query,
                "popular",
                p.Count
            )));
        }
        else
        {
            // 获取文件名建议
            var fileNameSuggestions = await _searchRepository.GetFileNameSuggestionsAsync(
                currentUser.Id, query, limit);
            suggestions.AddRange(fileNameSuggestions.Select(name => new SearchSuggestion(
                name,
                "file",
                1
            )));

            // 添加匹配的设置项
            var settingMatches = SearchSettings(query).Take(3);
            suggestions.AddRange(settingMatches.Select(s => new SearchSuggestion(
                s.Name,
                "setting",
                1
            )));
        }

        // 去重并限制数量
        var distinctSuggestions = suggestions
            .GroupBy(s => s.Text.ToLowerInvariant())
            .Select(g => g.First())
            .Take(limit)
            .ToList();

        return new SearchSuggestionsResponse(distinctSuggestions);
    }

    /// <summary>
    /// 获取搜索历史
    /// </summary>
    public async Task<SearchHistoryResponse> GetHistoryAsync(int limit = 10)
    {
        var currentUser = await _authService.GetCurrentUserAsync();
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }

        var history = await _searchRepository.GetSearchHistoryAsync(currentUser.Id, limit);
        
        var items = history.Select(h => new SearchHistoryItem(
            h.Id,
            h.Query,
            h.SearchedAt,
            h.ResultCount
        ));

        return new SearchHistoryResponse(items);
    }

    /// <summary>
    /// 清除搜索历史
    /// </summary>
    public async Task ClearHistoryAsync()
    {
        var currentUser = await _authService.GetCurrentUserAsync();
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }

        await _searchRepository.ClearSearchHistoryAsync(currentUser.Id);
        
        _logger.LogInformation("已清除搜索历史: UserId={UserId}", currentUser.Id);
    }

    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    public async Task DeleteHistoryItemAsync(string historyId)
    {
        var currentUser = await _authService.GetCurrentUserAsync();
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }

        await _searchRepository.DeleteSearchHistoryItemAsync(currentUser.Id, historyId);
        
        _logger.LogDebug("已删除搜索历史: HistoryId={HistoryId}", historyId);
    }

    #region 私有方法

    /// <summary>
    /// 搜索设置项
    /// </summary>
    private static List<SettingSearchResult> SearchSettings(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<SettingSearchResult>();

        var lowerQuery = query.ToLowerInvariant();
        
        return SettingItems
            .Where(s => 
                s.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                s.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// 生成高亮文本
    /// </summary>
    private static string GenerateHighlight(string text, string query)
    {
        if (string.IsNullOrEmpty(query))
            return text;
            
        var index = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            var before = text[..index];
            var match = text.Substring(index, query.Length);
            var after = text[(index + query.Length)..];
            return $"{before}<mark>{match}</mark>{after}";
        }
        
        return text;
    }

    /// <summary>
    /// 计算设置项相关性得分
    /// </summary>
    private static double CalculateSettingScore(SettingSearchResult setting, string query)
    {
        var lowerQuery = query.ToLowerInvariant();
        
        // 名称完全匹配
        if (setting.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
            return 100;
            
        // 名称包含关键词
        if (setting.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 70;
            
        // 描述包含关键词
        if (setting.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 50;
            
        // 分类匹配
        if (setting.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 30;
            
        return 0;
    }

    /// <summary>
    /// 保存搜索历史
    /// </summary>
    private async Task SaveSearchHistoryAsync(string userId, string query, int resultCount)
    {
        try
        {
            var history = new SearchHistory
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                Query = query.Trim(),
                ResultCount = resultCount,
                SearchedAt = DateTime.UtcNow
            };

            await _searchRepository.SaveSearchHistoryAsync(history);
        }
        catch (Exception ex)
        {
            // 保存历史失败不影响搜索结果
            _logger.LogWarning(ex, "保存搜索历史失败: Query={Query}", query);
        }
    }

    #endregion
}
