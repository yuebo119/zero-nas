using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 搜索仓储实现
/// 提供全文搜索、搜索建议、搜索历史等数据访问功能
/// </summary>
public class SearchRepository : ISearchRepository
{
    private readonly ISqlSugarClient _db;
    private readonly ILogger<SearchRepository> _logger;

    public SearchRepository(ISqlSugarClient db, ILogger<SearchRepository> logger)
    {
        _db = db;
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
        var queryable = _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == userId);

        if (!includeDeleted)
        {
            queryable = queryable.Where(f => !f.IsDeleted);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var lowerQuery = query.ToLower();
            queryable = queryable.Where(f =>
                f.Name.ToLower().Contains(lowerQuery) ||
                f.Path.ToLower().Contains(lowerQuery));
        }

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

        var total = await queryable.CountAsync();

        var items = await queryable
            .OrderByDescending(f => f.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // 加载 Owner
        if (items.Count > 0)
        {
            var ownerIds = items.Select(f => f.OwnerId).Distinct().ToList();
            var owners = await _db.Queryable<User>()
                .Where(u => ownerIds.Contains(u.Id))
                .ToListAsync();
            var ownerDict = owners.ToDictionary(u => u.Id);
            foreach (var item in items)
            {
                if (ownerDict.TryGetValue(item.OwnerId, out var owner))
                    item.Owner = owner;
            }
        }

        return (items, total);
    }

    /// <summary>
    /// 获取文件名建议（自动补全）
    /// </summary>
    public async Task<IEnumerable<string>> GetFileNameSuggestionsAsync(
        string userId,
        string prefix,
        int limit = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return Enumerable.Empty<string>();
        }

        var lowerPrefix = prefix.ToLower();

        return await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == userId && !f.IsDeleted)
            .Where(f => f.Name.ToLower().StartsWith(lowerPrefix))
            .Select(f => f.Name)
            .Distinct()
            .OrderBy(n => n)
            .Take(limit)
            .ToListAsync();
    }

    /// <summary>
    /// 获取热门搜索词
    /// </summary>
    public async Task<IEnumerable<(string Query, int Count)>> GetPopularSearchesAsync(int limit = 10)
    {
        var popularSearches = await _db.Queryable<SearchHistory>()
            .GroupBy(h => h.Query)
            .Select(h => new { Query = h.Query, Count = SqlFunc.AggregateCount(h.Id) })
            .OrderByDescending(x => x.Count)
            .Take(limit)
            .ToListAsync();

        return popularSearches.Select(x => (x.Query, x.Count));
    }

    /// <summary>
    /// 保存搜索历史
    /// </summary>
    public async Task SaveSearchHistoryAsync(SearchHistory history, CancellationToken ct = default)
    {
        var existing = await _db.Queryable<SearchHistory>()
            .Where(h => h.UserId == history.UserId &&
                       h.Query.ToLower() == history.Query.ToLower())
            .OrderByDescending(h => h.SearchedAt)
            .FirstAsync();

        if (existing != null)
        {
            existing.SearchedAt = history.SearchedAt;
            existing.ResultCount = history.ResultCount;
            await _db.Updateable(existing).ExecuteCommandAsync();
        }
        else
        {
            await _db.Insertable(history).ExecuteCommandAsync();

            // 限制每个用户的历史记录数量（最多保留 100 条）
            var oldRecords = await _db.Queryable<SearchHistory>()
                .Where(h => h.UserId == history.UserId)
                .OrderByDescending(h => h.SearchedAt)
                .Skip(100)
                .ToListAsync();

            if (oldRecords.Count > 0)
            {
                var oldIds = oldRecords.Select(r => r.Id).ToList();
                await _db.Deleteable<SearchHistory>()
                    .Where(h => oldIds.Contains(h.Id))
                    .ExecuteCommandAsync();
            }
        }
    }

    /// <summary>
    /// 获取用户搜索历史
    /// </summary>
    public async Task<IEnumerable<SearchHistory>> GetSearchHistoryAsync(string userId, int limit = 10, CancellationToken ct = default)
    {
        return await _db.Queryable<SearchHistory>()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.SearchedAt)
            .Take(limit)
            .ToListAsync();
    }

    /// <summary>
    /// 清除用户搜索历史
    /// </summary>
    public async Task ClearSearchHistoryAsync(string userId, CancellationToken ct = default)
    {
        await _db.Deleteable<SearchHistory>()
            .Where(h => h.UserId == userId)
            .ExecuteCommandAsync();
    }

    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    public async Task DeleteSearchHistoryItemAsync(string userId, string historyId, CancellationToken ct = default)
    {
        await _db.Deleteable<SearchHistory>()
            .Where(h => h.Id == historyId && h.UserId == userId)
            .ExecuteCommandAsync();
    }
}
