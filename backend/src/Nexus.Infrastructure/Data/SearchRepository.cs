using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 搜索仓储实现
/// 提供全文搜索、搜索建议、搜索历史等数据访问功能
/// </summary>
public class SearchRepository : ISearchRepository
{
    private readonly AppDbContext _context;
    private readonly ILogger<SearchRepository> _logger;

    public SearchRepository(AppDbContext context, ILogger<SearchRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// 全文搜索文件和文件夹
    /// </summary>
    public async Task<(IEnumerable<FileItem> Items, int Total)> SearchFilesAsync(
        string userId,
        string query,
        string? type,
        int page,
        int pageSize,
        bool includeDeleted = false)
    {
        var queryable = _context.FileItems
            .AsNoTracking()
            .Include(f => f.Owner)
            .Where(f => f.OwnerId == userId);

        // 是否包含已删除的文件
        if (!includeDeleted)
        {
            queryable = queryable.Where(f => !f.IsDeleted);
        }

        // 搜索关键词匹配（文件名、路径）
        if (!string.IsNullOrWhiteSpace(query))
        {
            var lowerQuery = query.ToLower();
            queryable = queryable.Where(f => 
                f.Name.ToLower().Contains(lowerQuery) ||
                f.Path.ToLower().Contains(lowerQuery));
        }

        // 类型过滤
        if (!string.IsNullOrEmpty(type))
        {
            queryable = type switch
            {
                "folder" => queryable.Where(f => f.IsDirectory),
                "file" => queryable.Where(f => !f.IsDirectory),
                "image" => queryable.Where(f => f.MimeType != null && f.MimeType.StartsWith("image/")),
                "video" => queryable.Where(f => f.MimeType != null && f.MimeType.StartsWith("video/")),
                "audio" => queryable.Where(f => f.MimeType != null && f.MimeType.StartsWith("audio/")),
                _ => queryable
            };
        }

        // 获取总数
        var total = await queryable.CountAsync();

        // 按相关性排序（名称匹配优先，然后按更新时间）
        var items = await queryable
            .OrderByDescending(f => f.Name.ToLower().StartsWith(query.ToLower()))
            .ThenByDescending(f => f.Name.ToLower().Contains(query.ToLower()))
            .ThenByDescending(f => f.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>
    /// 获取文件名建议（自动补全）
    /// </summary>
    public async Task<IEnumerable<string>> GetFileNameSuggestionsAsync(
        string userId, 
        string prefix, 
        int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return Enumerable.Empty<string>();
        }

        var lowerPrefix = prefix.ToLower();
        
        var suggestions = await _context.FileItems
            .AsNoTracking()
            .Where(f => f.OwnerId == userId && !f.IsDeleted)
            .Where(f => f.Name.ToLower().StartsWith(lowerPrefix))
            .Select(f => f.Name)
            .Distinct()
            .OrderBy(n => n)
            .Take(limit)
            .ToListAsync();

        return suggestions;
    }

    /// <summary>
    /// 获取热门搜索词
    /// </summary>
    public async Task<IEnumerable<(string Query, int Count)>> GetPopularSearchesAsync(int limit = 10)
    {
        var popularSearches = await _context.SearchHistories
            .AsNoTracking()
            .GroupBy(h => h.Query.ToLower())
            .Select(g => new { Query = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(limit)
            .ToListAsync();

        return popularSearches.Select(x => (x.Query, x.Count));
    }

    /// <summary>
    /// 保存搜索历史
    /// </summary>
    public async Task SaveSearchHistoryAsync(SearchHistory history)
    {
        // 检查是否已存在相同的搜索记录（同一用户、同一关键词）
        var existing = await _context.SearchHistories
            .Where(h => h.UserId == history.UserId && 
                       h.Query.ToLower() == history.Query.ToLower())
            .OrderByDescending(h => h.SearchedAt)
            .FirstOrDefaultAsync();

        if (existing != null)
        {
            // 更新现有记录
            existing.SearchedAt = history.SearchedAt;
            existing.ResultCount = history.ResultCount;
            _context.SearchHistories.Update(existing);
        }
        else
        {
            // 创建新记录
            await _context.SearchHistories.AddAsync(history);
            
            // 限制每个用户的历史记录数量（最多保留 100 条）
            var oldRecords = await _context.SearchHistories
                .Where(h => h.UserId == history.UserId)
                .OrderByDescending(h => h.SearchedAt)
                .Skip(100)
                .ToListAsync();
            
            if (oldRecords.Any())
            {
                _context.SearchHistories.RemoveRange(oldRecords);
            }
        }

        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 获取用户搜索历史
    /// </summary>
    public async Task<IEnumerable<SearchHistory>> GetSearchHistoryAsync(string userId, int limit = 10)
    {
        return await _context.SearchHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.SearchedAt)
            .Take(limit)
            .ToListAsync();
    }

    /// <summary>
    /// 清除用户搜索历史
    /// </summary>
    public async Task ClearSearchHistoryAsync(string userId)
    {
        var histories = await _context.SearchHistories
            .Where(h => h.UserId == userId)
            .ToListAsync();

        if (histories.Any())
        {
            _context.SearchHistories.RemoveRange(histories);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    public async Task DeleteSearchHistoryItemAsync(string userId, string historyId)
    {
        var history = await _context.SearchHistories
            .FirstOrDefaultAsync(h => h.Id == historyId && h.UserId == userId);

        if (history != null)
        {
            _context.SearchHistories.Remove(history);
            await _context.SaveChangesAsync();
        }
    }
}
