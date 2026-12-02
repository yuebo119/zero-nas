using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 分享链接仓储实现（PalORM 迁移试点）
/// 每次操作从 DataSessionPool 租约会话（PalORM 文档推荐的 Web 场景用法）。
/// 与原 SqlSugar 版的行为对照由 Nexus.Tests.Integration/Repositories/ShareRepositoryTests 锁定。
/// </summary>
public class ShareRepository(PalSessionPool pool) : IShareRepository
{
    /// <summary>
    /// 单条 WHERE 的 IN + LIKE 参数按 2×N 计，每片 2000 个文件 ID 远低于 SQLite 参数上限
    /// </summary>
    private const int FileIdChunkSize = 2000;

    private readonly PalSessionPool _pool = pool;

    /// <summary>
    /// 根据 ID 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ShareLink>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 根据 Token 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ShareLink>().Where($"Token = {token}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 根据 Token 获取分享链接（包含文件信息）
    /// </summary>
    public async Task<ShareLink?> GetByTokenWithFileAsync(string token, CancellationToken ct = default)
    {
        // 与原实现一致：文件导航由 Service 层按需加载，仓储层不加载
        return await GetByTokenAsync(token, ct);
    }

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    public async Task<(IEnumerable<ShareLink> Items, int Total)> GetUserSharesAsync(
        string userId, int page, int pageSize)
    {
        await using var db = await _pool.RentAsync();

        // 获取用户拥有的所有文件 ID（与原实现相同的过滤条件）
        var fileIdRows = await db.QueryAsync<FileIdProjection>(
            $"SELECT Id FROM FileItems WHERE OwnerId = {userId} AND IsDeleted = {false}");
        var userFileIds = fileIdRows.Select(r => r.Id).ToList();

        if (userFileIds.Count == 0)
            return (Enumerable.Empty<ShareLink>(), 0);

        // 原 SqlSugar 语义：FileId 精确命中用户文件，或以 "文件ID," 开头（逗号分隔的批量分享）。
        // PalORM 插值字符串全孔参数化，IN 列表与 LIKE 前缀用 FormattableStringFactory 构建；
        // 文件 ID 数量大时按片查询，内存合并后分页（与原 SQL 分页结果等价）。
        var all = new List<ShareLink>();
        foreach (var chunk in userFileIds.Chunk(FileIdChunkSize))
        {
            var format = string.Join(" OR ", Enumerable.Range(0, chunk.Length)
                .Select(i => $"(FileId = {{{i}}} OR FileId LIKE {{{i + chunk.Length}}})"));
            var args = chunk.SelectMany(id => new[] { (object?)id, id + ",%" }).ToArray();
            var where = FormattableStringFactory.Create(format, args);

            var rows = await db.From<ShareLink>().Where(where).ToListAsync();
            all.AddRange(rows);
        }

        var ordered = all.OrderByDescending(s => s.CreatedAt).ToList();
        var total = ordered.Count;
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (items, total);
    }

    /// <summary>
    /// 获取文件的分享列表
    /// </summary>
    public async Task<IEnumerable<ShareLink>> GetByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ShareLink>()
            .Where($"FileId = {fileId}")
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    /// <summary>
    /// 创建分享链接
    /// </summary>
    public async Task<ShareLink> CreateAsync(ShareLink shareLink, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(shareLink, ct);
        return shareLink;
    }

    /// <summary>
    /// 更新分享链接
    /// </summary>
    public async Task UpdateAsync(ShareLink shareLink, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(shareLink, ct);
    }

    /// <summary>
    /// 删除分享链接
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<ShareLink>(id, ct);
    }

    /// <summary>
    /// 原子占用一次下载配额。
    /// 上限判断写进 UPDATE 的 WHERE，affected=0 即「已达上限或链接不存在」；
    /// 先 SELECT 判断再 UPDATE 会让并发请求同时通过检查（TOCTOU）。
    /// </summary>
    public async Task<bool> TryConsumeDownloadAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 必须直接传插值串：PalORM 只对 $"" 的插值洞参数化。
        // 若先 FormattableStringFactory.Create($"...") 包装，GUID 已烘进格式串，无洞可参数化，
        // 生成 "WHERE Id = 342506d1-fa70-..." 这种非法 token（分享下载必 500）。
        var affected = await db.ExecuteAsync(
            $"UPDATE ShareLinks SET AccessCount = AccessCount + 1 WHERE Id = {id} AND (MaxDownloads IS NULL OR AccessCount < MaxDownloads)",
            ct);
        return affected > 0;
    }

    public async Task CreateDownloadTicketAsync(ShareDownloadTicket ticket, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(ticket, ct);
    }

    public async Task<ShareDownloadTicket?> GetDownloadTicketByHashAsync(string ticketHash, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ShareDownloadTicket>().Where($"TicketHash = {ticketHash}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<bool> ConsumeDownloadTicketAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            $"UPDATE ShareDownloadTickets SET ConsumedAt = {DateTime.UtcNow} WHERE Id = {id} AND ConsumedAt IS NULL",
            ct);
        return affected > 0;
    }

    public async Task DeleteExpiredDownloadTicketsAsync(DateTime cutoff, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM ShareDownloadTickets WHERE ExpiresAt < {cutoff}", ct);
    }
}

/// <summary>
/// 文件 ID 投影（GetUserSharesAsync 取用户文件 ID 列表用）
/// </summary>
[Projection]
public partial class FileIdProjection
{
    public string Id { get; set; } = "";
}
