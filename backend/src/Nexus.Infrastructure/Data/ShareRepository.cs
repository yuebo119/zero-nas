using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 分享链接仓储实现
/// </summary>
public class ShareRepository : IShareRepository
{
    private readonly ISqlSugarClient _db;

    public ShareRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 根据 ID 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        return await _db.Queryable<ShareLink>()
            .FirstAsync(s => s.Id == id);
    }

    /// <summary>
    /// 根据 Token 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        return await _db.Queryable<ShareLink>()
            .FirstAsync(s => s.Token == token);
    }

    /// <summary>
    /// 根据 Token 获取分享链接（包含文件信息）
    /// </summary>
    public async Task<ShareLink?> GetByTokenWithFileAsync(string token, CancellationToken ct = default)
    {
        return await _db.Queryable<ShareLink>()
            .FirstAsync(s => s.Token == token);
    }

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    public async Task<(IEnumerable<ShareLink> Items, int Total)> GetUserSharesAsync(
        string userId, int page, int pageSize)
    {
        // 获取用户拥有的所有文件 ID
        var userFileIds = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == userId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync();

        if (userFileIds.Count == 0)
            return (Enumerable.Empty<ShareLink>(), 0);

        // 在数据库层过滤：FileId 包含用户文件 ID（支持逗号分隔的多文件分享）
        var query = _db.Queryable<ShareLink>()
            .Where(s => userFileIds.Contains(s.FileId) ||
                        userFileIds.Any(fid => s.FileId.StartsWith(fid + ",")))
            .OrderByDescending(s => s.CreatedAt);

        var total = await query.CountAsync();

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>
    /// 获取文件的分享列表
    /// </summary>
    public async Task<IEnumerable<ShareLink>> GetByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        return await _db.Queryable<ShareLink>()
            .Where(s => s.FileId == fileId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 创建分享链接
    /// </summary>
    public async Task<ShareLink> CreateAsync(ShareLink shareLink, CancellationToken ct = default)
    {
        await _db.Insertable(shareLink).ExecuteCommandAsync();
        return shareLink;
    }

    /// <summary>
    /// 更新分享链接
    /// </summary>
    public async Task UpdateAsync(ShareLink shareLink, CancellationToken ct = default)
    {
        await _db.Updateable(shareLink).ExecuteCommandAsync();
    }

    /// <summary>
    /// 删除分享链接
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await _db.Deleteable<ShareLink>().In(id).ExecuteCommandAsync();
    }

    /// <summary>
    /// 增加访问计数
    /// </summary>
    public async Task IncrementAccessCountAsync(string id, CancellationToken ct = default)
    {
        await _db.Ado.ExecuteCommandAsync(
            "UPDATE ShareLinks SET AccessCount = AccessCount + 1 WHERE Id = @id",
            new SugarParameter("@id", id));
    }
}
