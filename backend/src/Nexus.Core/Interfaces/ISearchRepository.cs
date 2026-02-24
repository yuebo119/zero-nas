using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 搜索仓储接口
/// </summary>
public interface ISearchRepository
{
    /// <summary>
    /// 全文搜索文件和文件夹
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="query">搜索关键词</param>
    /// <param name="type">类型过滤</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <param name="includeDeleted">是否包含已删除的文件</param>
    /// <returns>搜索结果和总数</returns>
    Task<(IEnumerable<FileItem> Items, int Total)> SearchFilesAsync(
        string userId,
        string query,
        string? type,
        int page,
        int pageSize,
        bool includeDeleted = false);
    
    /// <summary>
    /// 获取文件名建议（自动补全）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="prefix">前缀</param>
    /// <param name="limit">返回数量限制</param>
    /// <returns>文件名建议列表</returns>
    Task<IEnumerable<string>> GetFileNameSuggestionsAsync(string userId, string prefix, int limit = 10, CancellationToken ct = default);
    /// <summary>
    /// 获取热门搜索词
    /// </summary>
    /// <param name="limit">返回数量限制</param>
    /// <returns>热门搜索词列表</returns>
    Task<IEnumerable<(string Query, int Count)>> GetPopularSearchesAsync(int limit = 10);
    
    /// <summary>
    /// 保存搜索历史
    /// </summary>
    /// <param name="history">搜索历史记录</param>
    Task SaveSearchHistoryAsync(SearchHistory history, CancellationToken ct = default);
    /// <summary>
    /// 获取用户搜索历史
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="limit">返回数量限制</param>
    /// <returns>搜索历史列表</returns>
    Task<IEnumerable<SearchHistory>> GetSearchHistoryAsync(string userId, int limit = 10, CancellationToken ct = default);
    /// <summary>
    /// 清除用户搜索历史
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task ClearSearchHistoryAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="historyId">历史记录 ID</param>
    Task DeleteSearchHistoryItemAsync(string userId, string historyId, CancellationToken ct = default);
}
