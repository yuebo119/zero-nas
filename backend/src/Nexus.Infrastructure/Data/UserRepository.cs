using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 用户仓储实现（PalORM）
/// 提供用户数据的 CRUD 操作，带内存缓存优化
/// </summary>
public class UserRepository : IUserRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool;
    private readonly IMemoryCache _cache;

    // 缓存配置
    private const string UserCacheKeyPrefix = "user:id:";
    private static readonly TimeSpan UserCacheExpiration = TimeSpan.FromMinutes(5);

    public UserRepository(DataSessionPool<SqliteProvider> pool, IMemoryCache cache)
    {
        _pool = pool;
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

        await using var db = await _pool.RentAsync(cancellationToken);
        var rows = await db.From<User>().Where($"Id = {id}").ToListAsync(cancellationToken);
        var user = rows.FirstOrDefault();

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
        await using var db = await _pool.RentAsync(cancellationToken);
        var rows = await db.From<User>().Where($"Username = {username}").ToListAsync(cancellationToken);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 根据邮箱获取用户
    /// </summary>
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var rows = await db.From<User>().Where($"Email = {email}").ToListAsync(cancellationToken);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 检查用户名是否存在
    /// </summary>
    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.CountAsync<User>($"Username = {username}", cancellationToken) > 0;
    }

    /// <summary>
    /// 检查邮箱是否存在
    /// </summary>
    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.CountAsync<User>($"Email = {email}", cancellationToken) > 0;
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.InsertAsync(user, cancellationToken);
        return user;
    }

    /// <summary>
    /// 更新用户（同时清除缓存）
    /// </summary>
    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.UpdateAsync(user, cancellationToken);

        // 清除用户缓存
        _cache.Remove($"{UserCacheKeyPrefix}{user.Id}");
    }

    /// <summary>
    /// 删除用户（同时清除缓存）
    /// </summary>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.DeleteAsync<User>(id, cancellationToken);

        // 清除用户缓存
        _cache.Remove($"{UserCacheKeyPrefix}{id}");
    }

    /// <summary>
    /// 获取所有用户（分页）
    /// </summary>
    public async Task<(IEnumerable<User> Users, int Total)> GetAllAsync(int page, int pageSize, string? search = null, UserRole? role = null, bool? isActive = null, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var query = db.From<User>();

        // 搜索过滤
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where($"Username LIKE {'%' + search + '%'} OR Email LIKE {'%' + search + '%'}");
        }

        // 角色过滤
        if (role.HasValue)
        {
            query = query.Where($"Role = {(int)role.Value}");
        }

        // 状态过滤
        if (isActive.HasValue)
        {
            query = query.Where($"IsActive = {isActive.Value}");
        }

        // 获取总数（与原实现一致：先 Count 后分页）
        var (countFormat, countArgs) = BuildCountFilter(search, role, isActive);
        var total = await db.CountAsync<User>(
            FormattableStringFactory.Create(countFormat, countArgs), cancellationToken);

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (users, (int)total);
    }

    /// <summary>
    /// 获取用户总数
    /// </summary>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<User>($"1 = 1", cancellationToken);
    }

    /// <summary>
    /// 获取活跃用户数
    /// </summary>
    public async Task<int> CountActiveAsync(TimeSpan period, CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow - period;
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<User>(
            $"LastLoginAt IS NOT NULL AND LastLoginAt >= {since}", cancellationToken);
    }

    /// <summary>
    /// 按角色获取用户数
    /// </summary>
    public async Task<int> CountByRoleAsync(string role, CancellationToken cancellationToken = default)
    {
        if (Enum.TryParse<UserRole>(role, ignoreCase: true, out var userRole))
        {
            await using var db = await _pool.RentAsync(cancellationToken);
            return (int)await db.CountAsync<User>($"Role = {(int)userRole}", cancellationToken);
        }
        return 0;
    }

    /// <summary>
    /// 获取所有活跃用户
    /// </summary>
    public async Task<IEnumerable<User>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<User>().Where($"IsActive = {true}").ToListAsync(cancellationToken);
    }

    /// <summary>
    /// 根据 ID 获取用户（包含 Quota）
    /// </summary>
    public async Task<User?> GetByIdWithQuotaAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var rows = await db.From<User>().Where($"Id = {id}").ToListAsync(cancellationToken);
        var user = rows.FirstOrDefault();
        if (user != null)
        {
            var quotas = await db.From<UserQuota>().Where($"UserId = {user.Id}").ToListAsync(cancellationToken);
            user.Quota = quotas.FirstOrDefault();
        }
        return user;
    }

    /// <summary>
    /// 获取所有活跃用户（包含 Quota）
    /// </summary>
    public async Task<List<User>> GetAllActiveWithQuotaAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var users = await db.From<User>().Where($"IsActive = {true}").ToListAsync(cancellationToken);

        if (users.Count > 0)
        {
            var quotas = await db.From<UserQuota>().ToListAsync(cancellationToken);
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

        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<User>().WhereIn(u => u.Id, idList).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// 直接更新用户存储使用量（单字段更新，避免全量 UPDATE）
    /// </summary>
    public async Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.ExecuteAsync(
            $"UPDATE Users SET StorageUsed = {storageUsed}, UpdatedAt = {now} WHERE Id = {userId}",
            cancellationToken);
    }

    /// <summary>
    /// 构造 Count 查询的过滤条件（与 GetAllAsync 的过滤保持一致）。
    /// 返回 format + 参数数组，经 FormattableStringFactory 包装后全部值走参数化，
    /// 避免把用户输入拼进 SQL。
    /// </summary>
    private static (string Format, object?[] Args) BuildCountFilter(string? search, UserRole? role, bool? isActive)
    {
        var formats = new List<string> { "1 = 1" };
        var args = new List<object?>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            formats.Add($"(Username LIKE {{{args.Count}}} OR Email LIKE {{{args.Count + 1}}})");
            args.Add($"%{search}%");
            args.Add($"%{search}%");
        }
        if (role.HasValue)
        {
            formats.Add($"Role = {{{args.Count}}}");
            args.Add((int)role.Value);
        }
        if (isActive.HasValue)
        {
            formats.Add($"IsActive = {{{args.Count}}}");
            args.Add(isActive.Value);
        }
        return (string.Join(" AND ", formats), args.ToArray());
    }
}
