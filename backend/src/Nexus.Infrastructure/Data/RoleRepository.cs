using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 角色仓储实现
/// 提供角色数据的持久化操作，支持缓存
/// </summary>
public class RoleRepository : IRoleRepository
{
    private readonly ISqlSugarClient _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<RoleRepository> _logger;

    // 缓存键
    private const string AllRolesCacheKey = "repo:roles:all";
    private const string RoleByIdCacheKeyPrefix = "repo:roles:id:";
    private const string RoleByNameCacheKeyPrefix = "repo:roles:name:";
    private const string RoleByEnumCacheKeyPrefix = "repo:roles:enum:";

    // 缓存过期时间
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(30);

    // 存储单位常量
    private const long KB = 1024L;
    private const long MB = KB * 1024;
    private const long GB = MB * 1024;

    public RoleRepository(
        ISqlSugarClient db,
        IMemoryCache cache,
        ILogger<RoleRepository> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    public async Task<IEnumerable<Role>> GetAllAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(AllRolesCacheKey, out IEnumerable<Role>? cachedRoles) && cachedRoles != null)
        {
            _logger.LogTrace("从缓存获取所有角色");
            return cachedRoles;
        }

        var roles = await _db.Queryable<Role>()
            .OrderBy(r => r.Name)
            .ToListAsync();

        _cache.Set(AllRolesCacheKey, roles, CacheExpiration);
        _logger.LogDebug("从数据库获取所有角色: Count={Count}", roles.Count);

        return roles;
    }

    /// <summary>
    /// 根据 ID 获取角色
    /// </summary>
    public async Task<Role?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var cacheKey = $"{RoleByIdCacheKeyPrefix}{id}";

        if (_cache.TryGetValue(cacheKey, out Role? cachedRole))
        {
            _logger.LogTrace("从缓存获取角色: Id={Id}", id);
            return cachedRole;
        }

        var role = await _db.Queryable<Role>()
            .FirstAsync(r => r.Id == id);

        if (role != null)
        {
            _cache.Set(cacheKey, role, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取角色: Id={Id}, Found={Found}", id, role != null);
        return role;
    }

    /// <summary>
    /// 根据名称获取角色
    /// </summary>
    public async Task<Role?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        var cacheKey = $"{RoleByNameCacheKeyPrefix}{name.ToLower()}";

        if (_cache.TryGetValue(cacheKey, out Role? cachedRole))
        {
            _logger.LogTrace("从缓存获取角色: Name={Name}", name);
            return cachedRole;
        }

        var role = await _db.Queryable<Role>()
            .FirstAsync(r => r.Name.ToLower() == name.ToLower());

        if (role != null)
        {
            _cache.Set(cacheKey, role, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取角色: Name={Name}, Found={Found}", name, role != null);
        return role;
    }

    /// <summary>
    /// 根据枚举获取角色
    /// </summary>
    public async Task<Role?> GetByEnumAsync(UserRole role, CancellationToken ct = default)
    {
        var cacheKey = $"{RoleByEnumCacheKeyPrefix}{role}";

        if (_cache.TryGetValue(cacheKey, out Role? cachedRole))
        {
            _logger.LogTrace("从缓存获取角色: Enum={Enum}", role);
            return cachedRole;
        }

        var roleName = role.ToString();
        var roleEntity = await _db.Queryable<Role>()
            .FirstAsync(r => r.Name == roleName);

        if (roleEntity != null)
        {
            _cache.Set(cacheKey, roleEntity, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取角色: Enum={Enum}, Found={Found}", role, roleEntity != null);
        return roleEntity;
    }

    /// <summary>
    /// 创建角色
    /// </summary>
    public async Task<Role> CreateAsync(Role role, CancellationToken ct = default)
    {
        role.CreatedAt = DateTime.UtcNow;
        role.UpdatedAt = DateTime.UtcNow;

        await _db.Insertable(role).ExecuteCommandAsync();

        InvalidateCache();
        _logger.LogInformation("创建角色: Id={Id}, Name={Name}", role.Id, role.Name);

        return role;
    }

    /// <summary>
    /// 更新角色
    /// </summary>
    public async Task UpdateAsync(Role role, CancellationToken ct = default)
    {
        role.UpdatedAt = DateTime.UtcNow;

        await _db.Updateable(role).ExecuteCommandAsync();

        InvalidateCache();
        _logger.LogInformation("更新角色: Id={Id}, Name={Name}", role.Id, role.Name);
    }

    /// <summary>
    /// 删除角色
    /// </summary>
    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        var role = await _db.Queryable<Role>()
            .FirstAsync(r => r.Id == id);

        if (role == null)
        {
            _logger.LogWarning("删除角色失败，角色不存在: Id={Id}", id);
            return false;
        }

        if (role.IsSystem)
        {
            _logger.LogWarning("删除角色失败，不能删除系统角色: Id={Id}, Name={Name}", id, role.Name);
            return false;
        }

        await _db.Deleteable<Role>().In(id).ExecuteCommandAsync();

        InvalidateCache();
        _logger.LogInformation("删除角色: Id={Id}, Name={Name}", id, role.Name);

        return true;
    }

    /// <summary>
    /// 检查角色是否存在
    /// </summary>
    public async Task<bool> ExistsAsync(string id, CancellationToken ct = default)
    {
        return await _db.Queryable<Role>().AnyAsync(r => r.Id == id);
    }

    /// <summary>
    /// 检查角色名称是否已存在
    /// </summary>
    public async Task<bool> NameExistsAsync(string name, string? excludeId = null, CancellationToken ct = default)
    {
        var query = _db.Queryable<Role>().Where(r => r.Name.ToLower() == name.ToLower());

        if (!string.IsNullOrEmpty(excludeId))
        {
            query = query.Where(r => r.Id != excludeId);
        }

        return await query.AnyAsync();
    }

    /// <summary>
    /// 获取系统角色列表
    /// </summary>
    public async Task<IEnumerable<Role>> GetSystemRolesAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<Role>()
            .Where(r => r.IsSystem)
            .OrderBy(r => r.Name)
            .ToListAsync();
    }

    /// <summary>
    /// 初始化系统角色（如果不存在则创建）
    /// </summary>
    public async Task InitializeSystemRolesAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("开始初始化系统角色");

        var systemRoles = GetDefaultSystemRoles();

        foreach (var role in systemRoles)
        {
            var existingRole = await _db.Queryable<Role>().FirstAsync(r => r.Name == role.Name);
            if (existingRole == null)
            {
                await _db.Insertable(role).ExecuteCommandAsync();
                _logger.LogInformation("创建系统角色: Name={Name}", role.Name);
            }
            else
            {
                _logger.LogDebug("系统角色已存在: Name={Name}", role.Name);
            }
        }

        InvalidateCache();
        _logger.LogInformation("系统角色初始化完成");
    }

    #region 私有方法

    /// <summary>
    /// 获取默认系统角色定义
    /// </summary>
    private static List<Role> GetDefaultSystemRoles()
    {
        return new List<Role>
        {
            new Role
            {
                Id = "role-admin",
                Name = "Admin",
                DisplayName = "管理员",
                Description = "系统管理员，拥有所有权限",
                Permissions = FeaturePermission.AdminAll,
                DefaultStorageLimit = -1,
                DefaultSingleFileLimit = -1,
                IsSystem = true
            },
            new Role
            {
                Id = "role-power",
                Name = "Power",
                DisplayName = "高级用户",
                Description = "高级用户，拥有大部分功能权限",
                Permissions = FeaturePermission.PowerUser,
                DefaultStorageLimit = 500 * GB,
                DefaultSingleFileLimit = 10 * GB,
                IsSystem = true
            },
            new Role
            {
                Id = "role-user",
                Name = "User",
                DisplayName = "普通用户",
                Description = "普通用户，基本功能权限",
                Permissions = FeaturePermission.StandardUser,
                DefaultStorageLimit = 100 * GB,
                DefaultSingleFileLimit = 2 * GB,
                IsSystem = true
            },
            new Role
            {
                Id = "role-guest",
                Name = "Guest",
                DisplayName = "访客",
                Description = "访客用户，只读权限",
                Permissions = FeaturePermission.GuestUser,
                DefaultStorageLimit = 1 * GB,
                DefaultSingleFileLimit = 100 * MB,
                IsSystem = true
            }
        };
    }

    /// <summary>
    /// 使缓存失效
    /// </summary>
    private void InvalidateCache()
    {
        _cache.Remove(AllRolesCacheKey);

        foreach (var role in Enum.GetValues<UserRole>())
        {
            _cache.Remove($"{RoleByEnumCacheKeyPrefix}{role}");
            _cache.Remove($"{RoleByNameCacheKeyPrefix}{role.ToString().ToLower()}");
        }

        _logger.LogDebug("角色缓存已清除");
    }

    #endregion
}
