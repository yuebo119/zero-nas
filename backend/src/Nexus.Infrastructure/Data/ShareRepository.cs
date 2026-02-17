using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 分享链接仓储实现
/// </summary>
public class ShareRepository : IShareRepository
{
    private readonly AppDbContext _context;

    public ShareRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// 根据 ID 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByIdAsync(string id)
    {
        return await _context.ShareLinks
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    /// <summary>
    /// 根据 Token 获取分享链接
    /// </summary>
    public async Task<ShareLink?> GetByTokenAsync(string token)
    {
        return await _context.ShareLinks
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Token == token);
    }

    /// <summary>
    /// 根据 Token 获取分享链接（包含文件信息）
    /// 注意：由于批量分享支持，File 导航属性已被忽略，此方法仅返回 ShareLink
    /// </summary>
    public async Task<ShareLink?> GetByTokenWithFileAsync(string token)
    {
        return await _context.ShareLinks
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Token == token);
    }

    /// <summary>
    /// 获取用户的分享列表
    /// 注意：由于批量分享支持，不再使用 File 导航属性，改为在 Service 层处理
    /// </summary>
    public async Task<(IEnumerable<ShareLink> Items, int Total)> GetUserSharesAsync(
        string userId, int page, int pageSize)
    {
        // 获取用户拥有的所有文件 ID（HashSet 加速查找）
        var userFileIds = (await _context.FileItems
            .AsNoTracking()
            .Where(f => f.OwnerId == userId && !f.IsDeleted)
            .Select(f => f.Id)
            .ToListAsync())
            .ToHashSet();

        // 数据库端先按用户单文件分享精确匹配过滤（覆盖大部分场景）
        // 对于逗号分隔的批量分享，使用 LIKE 匹配用户任一文件 ID 开头
        // 注意：SQLite 不支持数组操作，只能用字符串匹配
        var candidateShares = await _context.ShareLinks
            .AsNoTracking()
            .Where(s => userFileIds.Contains(s.FileId) || 
                        _context.FileItems.Any(f => f.OwnerId == userId && !f.IsDeleted && s.FileId.StartsWith(f.Id)))
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        // 内存端精确验证（处理误匹配，如 ID 前缀重叠）
        var userShares = candidateShares.Where(s =>
        {
            var firstFileId = s.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()?.Trim();
            return !string.IsNullOrEmpty(firstFileId) && userFileIds.Contains(firstFileId);
        }).ToList();

        var total = userShares.Count;

        var items = userShares
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return (items, total);
    }

    /// <summary>
    /// 获取文件的分享列表
    /// </summary>
    public async Task<IEnumerable<ShareLink>> GetByFileIdAsync(string fileId)
    {
        return await _context.ShareLinks
            .AsNoTracking()
            .Where(s => s.FileId == fileId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 创建分享链接
    /// </summary>
    public async Task<ShareLink> CreateAsync(ShareLink shareLink)
    {
        _context.ShareLinks.Add(shareLink);
        await _context.SaveChangesAsync();
        return shareLink;
    }

    /// <summary>
    /// 更新分享链接
    /// </summary>
    public async Task UpdateAsync(ShareLink shareLink)
    {
        _context.ShareLinks.Update(shareLink);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 删除分享链接
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        var shareLink = await _context.ShareLinks.FindAsync(id);
        if (shareLink != null)
        {
            _context.ShareLinks.Remove(shareLink);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 增加访问计数
    /// </summary>
    public async Task IncrementAccessCountAsync(string id)
    {
        var shareLink = await _context.ShareLinks.FindAsync(id);
        if (shareLink != null)
        {
            shareLink.AccessCount++;
            await _context.SaveChangesAsync();
        }
    }
}
