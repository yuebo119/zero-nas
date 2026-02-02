using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 搜索服务接口
/// </summary>
public interface ISearchService
{
    /// <summary>
    /// 全局搜索（文件、文件夹、设置）
    /// </summary>
    /// <param name="request">搜索请求</param>
    /// <returns>搜索结果</returns>
    Task<SearchResponse> SearchAsync(SearchRequest request);
    
    /// <summary>
    /// 获取搜索建议
    /// </summary>
    /// <param name="query">部分输入的关键词</param>
    /// <param name="limit">返回数量限制</param>
    /// <returns>搜索建议列表</returns>
    Task<SearchSuggestionsResponse> GetSuggestionsAsync(string query, int limit = 10);
    
    /// <summary>
    /// 获取搜索历史
    /// </summary>
    /// <param name="limit">返回数量限制</param>
    /// <returns>搜索历史列表</returns>
    Task<SearchHistoryResponse> GetHistoryAsync(int limit = 10);
    
    /// <summary>
    /// 清除搜索历史
    /// </summary>
    Task ClearHistoryAsync();
    
    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    /// <param name="historyId">历史记录 ID</param>
    Task DeleteHistoryItemAsync(string historyId);
}
