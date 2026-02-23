using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 用户仓储实现
/// 提供用户数据的 CRUD 操作
/// </summary>
public class UserRepository : IUserRepository
{
    private readonly AppDbContext _context;

    public UserRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// 根据 ID 获取用户
    /// </summary>
    public async Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    /// <summary>
    /// 根据用户名获取用户
    /// </summary>
    public async Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower(), cancellationToken);
    }

    /// <summary>
    /// 根据邮箱获取用户
    /// </summary>
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);
    }

    /// <summary>
    /// 根据 Refresh Token 获取用户
    /// </summary>
    public async Task<User?> GetByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.RefreshToken == refreshToken, cancellationToken);
    }

    /// <summary>
    /// 检查用户名是否存在
    /// </summary>
    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AnyAsync(u => u.Username.ToLower() == username.ToLower(), cancellationToken);
    }

    /// <summary>
    /// 检查邮箱是否存在
    /// </summary>
    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AnyAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);
        return user;
    }

    /// <summary>
    /// 更新用户
    /// </summary>
    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;
        _context.Users.Update(user);
        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// 删除用户
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users.FindAsync([id], cancellationToken);
        if (user != null)
        {
            _context.Users.Remove(user);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// 获取所有用户（分页）
    /// </summary>
    public async Task<(IEnumerable<User> Users, int Total)> GetAllAsync(int page, int pageSize, string? search = null, UserRole? role = null, bool? isActive = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Users.AsNoTracking();

        // 搜索过滤（SQLite LIKE 本身大小写不敏感，无需 ToLower）
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(u => 
                EF.Functions.Like(u.Username, $"%{search}%") || 
                EF.Functions.Like(u.Email, $"%{search}%"));
        }

        // 角色过滤（DB 层，确保 total 准确）
        if (role.HasValue)
        {
            query = query.Where(u => u.Role == role.Value);
        }

        // 状态过滤（DB 层，确保 total 准确）
        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        // 获取总数
        var total = await query.CountAsync(cancellationToken);

        // 分页查询
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (users, total);
    }

    /// <summary>
    /// 获取用户总数
    /// </summary>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Users.CountAsync(cancellationToken);
    }

    /// <summary>
    /// 获取活跃用户数
    /// </summary>
    public async Task<int> CountActiveAsync(TimeSpan period, CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow - period;
        return await _context.Users
            .CountAsync(u => u.LastLoginAt != null && u.LastLoginAt >= since, cancellationToken);
    }

    /// <summary>
    /// 按角色获取用户数
    /// </summary>
    public async Task<int> CountByRoleAsync(string role, CancellationToken cancellationToken = default)
    {
        // 将字符串转换为枚举
        if (Enum.TryParse<UserRole>(role, ignoreCase: true, out var userRole))
        {
            return await _context.Users
                .CountAsync(u => u.Role == userRole, cancellationToken);
        }
        return 0;
    }

    /// <summary>
    /// 获取所有活跃用户
    /// </summary>
    public async Task<IEnumerable<User>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// 根据 ID 获取用户（包含 Quota 导航属性）
    /// </summary>
    public async Task<User?> GetByIdWithQuotaAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .Include(u => u.Quota)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    /// <summary>
    /// 获取所有活跃用户（包含 Quota 导航属性）
    /// </summary>
    public async Task<List<User>> GetAllActiveWithQuotaAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .Include(u => u.Quota)
            .Where(u => u.IsActive)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// 根据多个 ID 批量获取用户
    /// </summary>
    public async Task<List<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return new List<User>();
        return await _context.Users
            .AsNoTracking()
            .Where(u => idList.Contains(u.Id))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// 直接更新用户存储使用量（单字段 ExecuteUpdate，避免全量 UPDATE）
    /// </summary>
    public async Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await _context.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.StorageUsed, storageUsed)
                .SetProperty(u => u.UpdatedAt, now), cancellationToken);
    }
}
