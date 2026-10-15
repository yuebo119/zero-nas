using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 搜索仓储实现（PalORM）
/// 提供全文搜索、搜索建议、搜索历史等数据访问功能
/// </summary>
public class SearchRepository : ISearchRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool;
    private readonly ILogger<SearchRepository> _logger;

    public SearchRepository(DataSessionPool<SqliteProvider> pool, ILogger<SearchRepository> logger)
    {
        _pool = pool;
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
        await using var db = await _pool.RentAsync();
        // 条件列表一律用 {N} 占位符 + args 数组，最后经 FormattableStringFactory 包装；
        // 不能先用 $"..." 插值（值会被烘进字符串，GUID 等带连字符值直接成非法 token）
        var conditions = new List<string>();
        var args = new List<object?>();

        conditions.Add($"OwnerId = {{{args.Count}}}");
        args.Add(userId);

        if (!includeDeleted)
        {
            conditions.Add("IsDeleted = 0");
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            conditions.Add($"(Name LIKE {{{args.Count}}} OR Path LIKE {{{args.Count}}})");
            args.Add($"%{query}%");
        }

        if (!string.IsNullOrEmpty(type))
        {
            conditions.Add(type switch
            {
                "folder" => "IsDirectory = 1",
                "file" => "IsDirectory = 0",
                "image" => "MimeType LIKE 'image/%'",
                "video" => "MimeType LIKE 'video/%'",
                "audio" => "MimeType LIKE 'audio/%'",
                _ => "1 = 1"
            });
        }

        var where = string.Join(" AND ", conditions);
        var whereArgs = args.ToArray();

        var total = await db.CountAsync<FileItem>(
            FormattableStringFactory.Create(where, whereArgs));

        var items = await db.From<FileItem>()
            .Where(FormattableStringFactory.Create(where, whereArgs))
            .OrderByDescending(f => f.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // 加载 Owner（与原实现一致的单次批量加载）
        if (items.Count > 0)
        {
            var owners = await db.From<User>()
                .WhereIn(u => u.Id, items.Select(i => i.OwnerId).Distinct().ToList())
                .ToListAsync();
            var ownerDict = owners.ToDictionary(u => u.Id);
            foreach (var item in items)
            {
                if (ownerDict.TryGetValue(item.OwnerId, out var owner))
                    item.Owner = owner;
            }
        }

        return (items, (int)total);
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

        await using var db = await _pool.RentAsync(ct);
        // DISTINCT 走原生 SQL（QueryBuilder 无 Distinct 操作符）；
        // 排序在 SQL 层完成（曾因 Select 后 OrderBy 生成非法 "ORDER BY ASC"）。
        // 拼接字符串会退化为普通 string，必须用 Factory 包装才能参数化
        var names = await db.QueryAsync<NameProjection>(
            FormattableStringFactory.Create(
                "SELECT DISTINCT Name FROM FileItems WHERE OwnerId = {0} AND IsDeleted = {1} " +
                "AND Name LIKE {2} ORDER BY Name LIMIT {3}",
                userId, false, prefix + "%", limit));
        return names.Select(n => n.Name);
    }

    /// <summary>
    /// 获取热门搜索词
    /// </summary>
    public async Task<IEnumerable<(string Query, int Count)>> GetPopularSearchesAsync(int limit = 10)
    {
        await using var db = await _pool.RentAsync();
        var rows = await db.QueryAsync<PopularSearchProjection>(
            $"SELECT Query, COUNT(*) AS Count FROM SearchHistories GROUP BY Query ORDER BY Count DESC LIMIT {limit}");
        return rows.Select(x => (x.Query, x.Count));
    }

    /// <summary>
    /// 保存搜索历史
    /// </summary>
    public async Task SaveSearchHistoryAsync(SearchHistory history, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var existing = await db.From<SearchHistory>()
            .Where($"UserId = {history.UserId} AND Query = {history.Query}")
            .OrderByDescending(h => h.SearchedAt)
            .ToListAsync(ct);

        if (existing.Count > 0)
        {
            var row = existing[0];
            row.SearchedAt = history.SearchedAt;
            row.ResultCount = history.ResultCount;
            await db.UpdateAsync(row, ct);
        }
        else
        {
            await db.InsertAsync(history, ct);

            // 限制每个用户的历史记录数量（最多保留 100 条），单条 SQL 完成
            await db.ExecuteAsync(
                FormattableStringFactory.Create(
                    $"DELETE FROM SearchHistories WHERE UserId = {history.UserId} AND Id NOT IN (" +
                    $"SELECT Id FROM SearchHistories WHERE UserId = {history.UserId} ORDER BY SearchedAt DESC LIMIT 100)"),
                ct);
        }
    }

    /// <summary>
    /// 获取用户搜索历史
    /// </summary>
    public async Task<IEnumerable<SearchHistory>> GetSearchHistoryAsync(string userId, int limit = 10, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<SearchHistory>()
            .Where($"UserId = {userId}")
            .OrderByDescending(h => h.SearchedAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    /// <summary>
    /// 清除用户搜索历史
    /// </summary>
    public async Task ClearSearchHistoryAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM SearchHistories WHERE UserId = {userId}", ct);
    }

    /// <summary>
    /// 删除单条搜索历史
    /// </summary>
    public async Task DeleteSearchHistoryItemAsync(string userId, string historyId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            $"DELETE FROM SearchHistories WHERE Id = {historyId} AND UserId = {userId}", ct);
    }
}

/// <summary>
/// 热门搜索词投影（[Projection] DTO 获得源生成 RowFactory）
/// </summary>
[Projection]
public partial class PopularSearchProjection
{
    public string Query { get; set; } = "";

    public int Count { get; set; }
}

/// <summary>
/// 文件名建议投影
/// </summary>
[Projection]
public partial class NameProjection
{
    public string Name { get; set; } = "";
}
