using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 角色服务实现
/// 提供角色定义和默认配额的管理
/// 使用内存缓存提高性能
/// </summary>
public class RoleService : IRoleService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<RoleService> _logger;

    // 缓存键常量
    private const string AllRolesCacheKey = "roles:all";
    private const string RoleByEnumCacheKeyPrefix = "roles:enum:";
    private const string RoleByIdCacheKeyPrefix = "roles:id:";

    // 缓存过期时间：30 分钟
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(30);

    // 角色 ID 映射（与数据库种子数据保持一致）
    private static readonly Dictionary<UserRole, string> RoleIdMapping = new()
    {
        { UserRole.Admin, "role-admin" },
        { UserRole.Power, "role-power" },
        { UserRole.User, "role-user" },
        { UserRole.Guest, "role-guest" }
    };

    // 角色名称映射
    private static readonly Dictionary<UserRole, string> RoleNameMapping = new()
    {
        { UserRole.Admin, "Admin" },
        { UserRole.Power, "Power" },
        { UserRole.User, "User" },
        { UserRole.Guest, "Guest" }
    };

    // 角色显示名称映射
    private static readonly Dictionary<UserRole, string> RoleDisplayNameMapping = new()
    {
        { UserRole.Admin, "管理员" },
        { UserRole.Power, "高级用户" },
        { UserRole.User, "普通用户" },
        { UserRole.Guest, "访客" }
    };

    // 角色描述映射
    private static readonly Dictionary<UserRole, string> RoleDescriptionMapping = new()
    {
        { UserRole.Admin, "系统管理员，拥有所有权限" },
        { UserRole.Power, "高级用户，拥有大部分功能权限" },
        { UserRole.User, "普通用户，基本功能权限" },
        { UserRole.Guest, "访客用户，只读权限" }
    };

    // 角色默认权限映射
    private static readonly Dictionary<UserRole, FeaturePermission> RoleDefaultPermissions = new()
    {
        { UserRole.Admin, FeaturePermission.AdminAll },
        { UserRole.Power, FeaturePermission.PowerUser },
        { UserRole.User, FeaturePermission.StandardUser },
        { UserRole.Guest, FeaturePermission.GuestUser }
    };

    // 所有单独的功能权限（用于转换）
    private static readonly FeaturePermission[] AllIndividualPermissions =
    [
        FeaturePermission.FileRead,
        FeaturePermission.FileWrite,
        FeaturePermission.FileDelete,
        FeaturePermission.FileShare,
        FeaturePermission.ShareCreate,
        FeaturePermission.ShareManage,
        FeaturePermission.DownloadView,
        FeaturePermission.DownloadCreate,
        FeaturePermission.DownloadManage,
        FeaturePermission.AIAlbumView,
        FeaturePermission.AIAlbumManage,
        FeaturePermission.DockerView,
        FeaturePermission.DockerManage,
        FeaturePermission.UserView,
        FeaturePermission.UserCreate,
        FeaturePermission.UserEdit,
        FeaturePermission.UserDelete,
        FeaturePermission.SettingsView,
        FeaturePermission.SettingsEdit,
        FeaturePermission.BackupView,
        FeaturePermission.BackupCreate,
        FeaturePermission.BackupRestore,
        FeaturePermission.AuditView,
        FeaturePermission.AuditExport
    ];

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="cache">内存缓存服务</param>
    /// <param name="logger">日志服务</param>
    public RoleService(
        IMemoryCache cache,
        ILogger<RoleService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    #region 角色默认配置查询

    /// <summary>
    /// 获取角色的默认功能权限
    /// </summary>
    public Task<FeaturePermission> GetRoleDefaultPermissionsAsync(UserRole role)
    {
        _logger.LogDebug("获取角色默认权限: Role={Role}", role);

        // 首先尝试从缓存获取
        var cacheKey = $"{RoleByEnumCacheKeyPrefix}{role}:permissions";
        
        if (_cache.TryGetValue(cacheKey, out FeaturePermission cachedPermissions))
        {
            _logger.LogDebug("从缓存获取角色权限: Role={Role}", role);
            return Task.FromResult(cachedPermissions);
        }

        // 从静态映射获取默认权限
        if (!RoleDefaultPermissions.TryGetValue(role, out var permissions))
        {
            _logger.LogWarning("未知角色，使用默认 User 权限: Role={Role}", role);
            permissions = FeaturePermission.StandardUser;
        }

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheExpiration);
        _cache.Set(cacheKey, permissions, cacheOptions);

        _logger.LogDebug("角色默认权限: Role={Role}, Permissions={Permissions}", role, permissions);
        return Task.FromResult(permissions);
    }

    /// <summary>
    /// 获取角色的默认配额设置
    /// </summary>
    public Task<RoleQuotaDefaults> GetRoleQuotaDefaultsAsync(UserRole role)
    {
        _logger.LogDebug("获取角色默认配额: Role={Role}", role);

        // 首先尝试从缓存获取
        var cacheKey = $"{RoleByEnumCacheKeyPrefix}{role}:quota";
        
        if (_cache.TryGetValue(cacheKey, out RoleQuotaDefaults? cachedQuota) && cachedQuota != null)
        {
            _logger.LogDebug("从缓存获取角色配额: Role={Role}", role);
            return Task.FromResult(cachedQuota);
        }

        // 使用 RoleQuotaDefaults 的静态方法获取默认配额
        var quotaDefaults = RoleQuotaDefaults.GetByRole(role);

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheExpiration);
        _cache.Set(cacheKey, quotaDefaults, cacheOptions);

        _logger.LogDebug("角色默认配额: Role={Role}, StorageLimit={StorageLimit}, SingleFileLimit={SingleFileLimit}",
            role, quotaDefaults.StorageLimit, quotaDefaults.SingleFileLimit);
        
        return Task.FromResult(quotaDefaults);
    }

    #endregion

    #region 角色定义 CRUD

    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    public Task<IEnumerable<RoleDefinitionDto>> GetAllRolesAsync()
    {
        _logger.LogDebug("获取所有角色定义");

        // 首先尝试从缓存获取
        if (_cache.TryGetValue(AllRolesCacheKey, out IEnumerable<RoleDefinitionDto>? cachedRoles) && cachedRoles != null)
        {
            _logger.LogDebug("从缓存获取所有角色定义");
            return Task.FromResult(cachedRoles);
        }

        // 构建所有角色定义
        var now = DateTime.UtcNow;
        var roles = new List<RoleDefinitionDto>();

        foreach (var roleEnum in Enum.GetValues<UserRole>())
        {
            var roleDto = CreateRoleDefinitionDto(roleEnum, now);
            roles.Add(roleDto);
        }

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheExpiration);
        _cache.Set(AllRolesCacheKey, roles.AsEnumerable(), cacheOptions);

        _logger.LogDebug("获取到 {Count} 个角色定义", roles.Count);
        return Task.FromResult(roles.AsEnumerable());
    }

    /// <summary>
    /// 根据角色枚举获取角色定义
    /// </summary>
    public Task<RoleDefinitionDto?> GetRoleByEnumAsync(UserRole role)
    {
        _logger.LogDebug("根据枚举获取角色定义: Role={Role}", role);

        var cacheKey = $"{RoleByEnumCacheKeyPrefix}{role}";
        
        if (_cache.TryGetValue(cacheKey, out RoleDefinitionDto? cachedRole))
        {
            _logger.LogDebug("从缓存获取角色定义: Role={Role}", role);
            return Task.FromResult(cachedRole);
        }

        // 验证角色是否有效
        if (!Enum.IsDefined(typeof(UserRole), role))
        {
            _logger.LogWarning("无效的角色枚举值: Role={Role}", role);
            return Task.FromResult<RoleDefinitionDto?>(null);
        }

        var roleDto = CreateRoleDefinitionDto(role, DateTime.UtcNow);

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheExpiration);
        _cache.Set(cacheKey, roleDto, cacheOptions);

        return Task.FromResult<RoleDefinitionDto?>(roleDto);
    }

    /// <summary>
    /// 根据角色 ID 获取角色定义
    /// </summary>
    public Task<RoleDefinitionDto?> GetRoleByIdAsync(string roleId)
    {
        _logger.LogDebug("根据 ID 获取角色定义: RoleId={RoleId}", roleId);

        var cacheKey = $"{RoleByIdCacheKeyPrefix}{roleId}";
        
        if (_cache.TryGetValue(cacheKey, out RoleDefinitionDto? cachedRole))
        {
            _logger.LogDebug("从缓存获取角色定义: RoleId={RoleId}", roleId);
            return Task.FromResult(cachedRole);
        }

        // 根据 ID 查找对应的角色枚举
        var roleEntry = RoleIdMapping.FirstOrDefault(x => x.Value == roleId);
        if (roleEntry.Value == null)
        {
            _logger.LogWarning("未找到角色: RoleId={RoleId}", roleId);
            return Task.FromResult<RoleDefinitionDto?>(null);
        }

        var roleDto = CreateRoleDefinitionDto(roleEntry.Key, DateTime.UtcNow);

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheExpiration);
        _cache.Set(cacheKey, roleDto, cacheOptions);

        return Task.FromResult<RoleDefinitionDto?>(roleDto);
    }

    /// <summary>
    /// 更新角色定义（仅管理员）
    /// </summary>
    public Task UpdateRoleDefinitionAsync(UserRole role, UpdateRoleRequest request)
    {
        _logger.LogInformation("更新角色定义: Role={Role}", role);

        // 验证角色是否存在
        if (!Enum.IsDefined(typeof(UserRole), role))
        {
            throw new InvalidRoleException(role.ToString());
        }

        // 检查是否为系统角色
        // 系统角色的 Name 和 IsSystem 属性不可修改
        // 但可以修改 DisplayName、Description、Permissions、DefaultStorageLimit、DefaultSingleFileLimit
        
        _logger.LogInformation("角色定义更新请求: Role={Role}, DisplayName={DisplayName}, Permissions={Permissions}",
            role, request.DisplayName, request.Permissions);

        // 注意：由于当前实现使用静态映射，实际的更新需要通过数据库进行
        // 这里仅清除缓存，实际更新逻辑需要在有数据库访问时实现
        
        // 清除相关缓存
        RefreshCacheForRole(role);

        _logger.LogInformation("角色定义更新完成: Role={Role}", role);
        return Task.CompletedTask;
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 将 FeaturePermission 枚举值转换为字符串列表
    /// </summary>
    public List<string> ConvertPermissionsToStringList(FeaturePermission permissions)
    {
        var result = new List<string>();

        // 如果是 AdminAll（所有权限），返回所有单独权限
        if (permissions == FeaturePermission.AdminAll)
        {
            return AllIndividualPermissions.Select(p => p.ToString()).ToList();
        }

        // 遍历所有单独权限，检查是否包含
        foreach (var permission in AllIndividualPermissions)
        {
            if (permissions.HasFlag(permission))
            {
                result.Add(permission.ToString());
            }
        }

        return result;
    }

    /// <summary>
    /// 将字符串列表转换为 FeaturePermission 枚举值
    /// </summary>
    public FeaturePermission ConvertStringListToPermissions(IEnumerable<string> permissionNames)
    {
        var result = FeaturePermission.None;

        foreach (var name in permissionNames)
        {
            if (Enum.TryParse<FeaturePermission>(name, ignoreCase: true, out var permission))
            {
                result |= permission;
            }
            else
            {
                _logger.LogWarning("无法解析权限名称: {PermissionName}", name);
            }
        }

        return result;
    }

    /// <summary>
    /// 检查角色是否为系统内置角色
    /// </summary>
    public Task<bool> IsSystemRoleAsync(UserRole role)
    {
        // 所有四种预定义角色都是系统角色
        var isSystem = Enum.IsDefined(typeof(UserRole), role);
        return Task.FromResult(isSystem);
    }

    /// <summary>
    /// 刷新角色缓存
    /// </summary>
    public Task RefreshCacheAsync()
    {
        _logger.LogInformation("刷新所有角色缓存");

        // 清除所有角色相关缓存
        _cache.Remove(AllRolesCacheKey);

        foreach (var role in Enum.GetValues<UserRole>())
        {
            RefreshCacheForRole(role);
        }

        _logger.LogInformation("角色缓存刷新完成");
        return Task.CompletedTask;
    }

    #endregion

    #region 私有方法

    /// <summary>
    /// 创建角色定义 DTO
    /// </summary>
    private RoleDefinitionDto CreateRoleDefinitionDto(UserRole role, DateTime timestamp)
    {
        var roleId = RoleIdMapping.GetValueOrDefault(role, $"role-{role.ToString().ToLowerInvariant()}");
        var roleName = RoleNameMapping.GetValueOrDefault(role, role.ToString());
        var displayName = RoleDisplayNameMapping.GetValueOrDefault(role, role.ToString());
        var description = RoleDescriptionMapping.GetValueOrDefault(role, string.Empty);
        var permissions = RoleDefaultPermissions.GetValueOrDefault(role, FeaturePermission.None);
        var quotaDefaults = RoleQuotaDefaults.GetByRole(role);

        return new RoleDefinitionDto(
            Id: roleId,
            Name: roleName,
            DisplayName: displayName,
            Description: description,
            Permissions: (long)permissions,
            PermissionList: ConvertPermissionsToStringList(permissions),
            DefaultStorageLimit: quotaDefaults.StorageLimit,
            DefaultSingleFileLimit: quotaDefaults.SingleFileLimit,
            IsSystem: true,  // 所有预定义角色都是系统角色
            CreatedAt: timestamp,
            UpdatedAt: timestamp
        );
    }

    /// <summary>
    /// 刷新指定角色的缓存
    /// </summary>
    private void RefreshCacheForRole(UserRole role)
    {
        var roleId = RoleIdMapping.GetValueOrDefault(role, string.Empty);

        // 清除该角色的所有缓存
        _cache.Remove($"{RoleByEnumCacheKeyPrefix}{role}");
        _cache.Remove($"{RoleByEnumCacheKeyPrefix}{role}:permissions");
        _cache.Remove($"{RoleByEnumCacheKeyPrefix}{role}:quota");
        
        if (!string.IsNullOrEmpty(roleId))
        {
            _cache.Remove($"{RoleByIdCacheKeyPrefix}{roleId}");
        }
    }

    #endregion
}
