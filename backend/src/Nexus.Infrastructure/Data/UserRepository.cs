using Microsoft.Extensions.Caching.Memory;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 用户仓储实现
/// 提供用户数据的 CRUD 操作，带内存缓存优化
/// </summary>
public class UserRepository : IUserRepository
{
    private readonly ISqlSugarClient _db;
    private readonly IMemoryCache _cache;

    // 缓存配置
    private const string UserCacheKeyPrefix = "user:id:";
    private static readonly TimeSpan UserCacheExpiration = TimeSpan.FromMinutes(5);

    public UserRepository(ISqlSugarClient db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    /// <summary>
    /// 根据 ID 获取用户（带缓存）
    /// </summary>
    public async Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"{UserCacheKeyPrefix}{id}";
        
        if (_cache.TryGetValue(cacheKey, out User? cached))
        {
            return cached;
        }

        var user = await _db.Queryable<User>()
            .FirstAsync(u => u.Id == id);

        if (user != null)
        {
            _cache.Set(cacheKey, user, UserCacheExpiration);
        }

        return user;
    }

    /// <summary>
    /// 根据用户名获取用户
    /// </summary>
    public async Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>()
            .FirstAsync(u => u.Username == username);
    }

    /// <summary>
    /// 根据邮箱获取用户
    /// </summary>
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>()
            .FirstAsync(u => u.Email == email);
    }

    /// <summary>
    /// 根据 Refresh Token 获取用户（已废弃，RefreshToken 字段已从 User 表移除）
    /// </summary>
    [Obsolete("RefreshToken 字段已从 User 表移除，请通过 RefreshTokenRepository 查询")]
    public async Task<User?> GetByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        // RefreshToken 字段已移除，返回 null
        return null;
    }

    /// <summary>
    /// 检查用户名是否存在
    /// </summary>
    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>()
            .AnyAsync(u => u.Username == username);
    }

    /// <summary>
    /// 检查邮箱是否存在
    /// </summary>
    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>()
            .AnyAsync(u => u.Email == email);
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        await _db.Insertable(user).ExecuteCommandAsync();
        return user;
    }

    /// <summary>
    /// 更新用户（同时清除缓存）
    /// </summary>
    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).ExecuteCommandAsync();
        
        // 清除用户缓存
        _cache.Remove($"{UserCacheKeyPrefix}{user.Id}");
    }

    /// <summary>
    /// 删除用户（同时清除缓存）
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await _db.Deleteable<User>().In(id).ExecuteCommandAsync();
        
        // 清除用户缓存
        _cache.Remove($"{UserCacheKeyPrefix}{id}");
    }

    /// <summary>
    /// 获取所有用户（分页）
    /// </summary>
    public async Task<(IEnumerable<User> Users, int Total)> GetAllAsync(int page, int pageSize, string? search = null, UserRole? role = null, bool? isActive = null, CancellationToken cancellationToken = default)
    {
        var query = _db.Queryable<User>();

        // 搜索过滤
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(u => u.Username.Contains(search) || u.Email.Contains(search));
        }

        // 角色过滤
        if (role.HasValue)
        {
            query = query.Where(u => u.Role == role.Value);
        }

        // 状态过滤
        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        // 获取总数
        var total = new RefAsync<int>();
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .ToPageListAsync(page, pageSize, total);

        return (users, total.Value);
    }

    /// <summary>
    /// 获取用户总数
    /// </summary>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>().CountAsync();
    }

    /// <summary>
    /// 获取活跃用户数
    /// </summary>
    public async Task<int> CountActiveAsync(TimeSpan period, CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow - period;
        return await _db.Queryable<User>()
            .Where(u => u.LastLoginAt != null && u.LastLoginAt >= since)
            .CountAsync();
    }

    /// <summary>
    /// 按角色获取用户数
    /// </summary>
    public async Task<int> CountByRoleAsync(string role, CancellationToken cancellationToken = default)
    {
        if (Enum.TryParse<UserRole>(role, ignoreCase: true, out var userRole))
        {
            return await _db.Queryable<User>()
                .Where(u => u.Role == userRole)
                .CountAsync();
        }
        return 0;
    }

    /// <summary>
    /// 获取所有活跃用户
    /// </summary>
    public async Task<IEnumerable<User>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<User>()
            .Where(u => u.IsActive)
            .ToListAsync();
    }

    /// <summary>
    /// 根据 ID 获取用户（包含 Quota）
    /// </summary>
    public async Task<User?> GetByIdWithQuotaAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await _db.Queryable<User>()
            .FirstAsync(u => u.Id == id);
        if (user != null)
        {
            user.Quota = await _db.Queryable<UserQuota>()
                .FirstAsync(q => q.UserId == user.Id);
        }
        return user;
    }

    /// <summary>
    /// 获取所有活跃用户（包含 Quota）
    /// </summary>
    public async Task<List<User>> GetAllActiveWithQuotaAsync(CancellationToken cancellationToken = default)
    {
        var users = await _db.Queryable<User>()
            .Where(u => u.IsActive)
            .ToListAsync();

        if (users.Count > 0)
        {
            var userIds = users.Select(u => u.Id).ToList();
            var quotas = await _db.Queryable<UserQuota>()
                .Where(q => userIds.Contains(q.UserId))
                .ToListAsync();

            var quotaDict = quotas.ToDictionary(q => q.UserId);
            foreach (var user in users)
            {
                if (quotaDict.TryGetValue(user.Id, out var quota))
                    user.Quota = quota;
            }
        }

        return users;
    }

    /// <summary>
    /// 根据多个 ID 批量获取用户
    /// </summary>
    public async Task<List<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return new List<User>();
        return await _db.Queryable<User>()
            .Where(u => idList.Contains(u.Id))
            .ToListAsync();
    }

    /// <summary>
    /// 直接更新用户存储使用量（单字段更新，避免全量 UPDATE）
    /// </summary>
    public async Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await _db.Updateable<User>()
            .SetColumns(u => u.StorageUsed == storageUsed)
            .SetColumns(u => u.UpdatedAt == now)
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
    }
}
