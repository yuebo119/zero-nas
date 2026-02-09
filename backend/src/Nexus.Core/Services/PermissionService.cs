using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 权限服务实现
/// 提供功能权限和资源权限的检查与管理
/// 使用内存缓存提高性能
/// </summary>
public class PermissionService : IPermissionService
{
    private readonly DbContext _dbContext;
    private readonly IRoleService _roleService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<PermissionService> _logger;

    // 缓存键前缀
    private const string UserFeaturePermissionCacheKeyPrefix = "permission:feature:user:";
    private const string UserResourcePermissionCacheKeyPrefix = "permission:resource:user:";
    private const string FolderPermissionsCacheKeyPrefix = "permission:folder:";

    // 缓存过期时间
    private static readonly TimeSpan FeaturePermissionCacheExpiration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResourcePermissionCacheExpiration = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FolderPermissionsCacheExpiration = TimeSpan.FromMinutes(10);

    /// <summary>
    /// 构造函数
    /// </summary>
    public PermissionService(
        DbContext dbContext,
        IRoleService roleService,
        IMemoryCache cache,
        ILogger<PermissionService> logger)
    {
        _dbContext = dbContext;
        _roleService = roleService;
        _cache = cache;
        _logger = logger;
    }


    #region 功能权限检查

    /// <summary>
    /// 检查用户是否拥有指定的功能权限
    /// </summary>
    public async Task<bool> HasFeaturePermissionAsync(string userId, FeaturePermission permission)
    {
        _logger.LogDebug("检查功能权限: UserId={UserId}, Permission={Permission}", userId, permission);

        var userPermissions = await GetUserFeaturePermissionsAsync(userId);
        
        // 如果是 AdminAll，拥有所有权限
        if (userPermissions == FeaturePermission.AdminAll)
        {
            return true;
        }

        // 检查是否包含指定权限
        var hasPermission = userPermissions.HasFlag(permission);
        
        _logger.LogDebug("功能权限检查结果: UserId={UserId}, Permission={Permission}, HasPermission={HasPermission}",
            userId, permission, hasPermission);

        return hasPermission;
    }

    /// <summary>
    /// 检查用户是否拥有任意一个指定的功能权限
    /// </summary>
    public async Task<bool> HasAnyFeaturePermissionAsync(string userId, params FeaturePermission[] permissions)
    {
        if (permissions.Length == 0)
        {
            return true;
        }

        var userPermissions = await GetUserFeaturePermissionsAsync(userId);
        
        // 如果是 AdminAll，拥有所有权限
        if (userPermissions == FeaturePermission.AdminAll)
        {
            return true;
        }

        return permissions.Any(p => userPermissions.HasFlag(p));
    }

    /// <summary>
    /// 检查用户是否拥有所有指定的功能权限
    /// </summary>
    public async Task<bool> HasAllFeaturePermissionsAsync(string userId, params FeaturePermission[] permissions)
    {
        if (permissions.Length == 0)
        {
            return true;
        }

        var userPermissions = await GetUserFeaturePermissionsAsync(userId);
        
        // 如果是 AdminAll，拥有所有权限
        if (userPermissions == FeaturePermission.AdminAll)
        {
            return true;
        }

        return permissions.All(p => userPermissions.HasFlag(p));
    }


    /// <summary>
    /// 获取用户的所有功能权限
    /// </summary>
    public async Task<FeaturePermission> GetUserFeaturePermissionsAsync(string userId)
    {
        var cacheKey = $"{UserFeaturePermissionCacheKeyPrefix}{userId}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out FeaturePermission cachedPermissions))
        {
            _logger.LogDebug("从缓存获取用户功能权限: UserId={UserId}", userId);
            return cachedPermissions;
        }

        // 从数据库获取用户角色
        var user = await _dbContext.Set<User>()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            _logger.LogWarning("用户不存在: UserId={UserId}", userId);
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        // 根据角色获取默认权限
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(user.Role);

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(FeaturePermissionCacheExpiration);
        _cache.Set(cacheKey, permissions, cacheOptions);

        _logger.LogDebug("获取用户功能权限: UserId={UserId}, Role={Role}, Permissions={Permissions}",
            userId, user.Role, permissions);

        return permissions;
    }

    #endregion


    #region 资源权限检查

    /// <summary>
    /// 检查用户是否拥有指定资源的操作权限
    /// </summary>
    public async Task<bool> HasResourcePermissionAsync(string userId, string resourceId, ResourcePermission permission)
    {
        _logger.LogDebug("检查资源权限: UserId={UserId}, ResourceId={ResourceId}, Permission={Permission}",
            userId, resourceId, permission);

        var userPermission = await GetResourcePermissionAsync(userId, resourceId);
        
        // 如果是 Owner 权限，拥有所有资源权限
        if (userPermission.HasFlag(ResourcePermission.Owner))
        {
            return true;
        }

        var hasPermission = userPermission.HasFlag(permission);

        _logger.LogDebug("资源权限检查结果: UserId={UserId}, ResourceId={ResourceId}, Permission={Permission}, HasPermission={HasPermission}",
            userId, resourceId, permission, hasPermission);

        return hasPermission;
    }

    /// <summary>
    /// 获取用户对指定资源的权限
    /// </summary>
    public async Task<ResourcePermission> GetResourcePermissionAsync(string userId, string resourceId)
    {
        var cacheKey = $"{UserResourcePermissionCacheKeyPrefix}{userId}:{resourceId}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out ResourcePermission cachedPermission))
        {
            _logger.LogDebug("从缓存获取资源权限: UserId={UserId}, ResourceId={ResourceId}", userId, resourceId);
            return cachedPermission;
        }

        // 获取资源信息
        var resource = await _dbContext.Set<FileItem>()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == resourceId);

        if (resource == null)
        {
            _logger.LogWarning("资源不存在: ResourceId={ResourceId}", resourceId);
            return ResourcePermission.None;
        }

        ResourcePermission permission;

        // 如果是资源所有者，自动获得 Owner 权限
        if (resource.OwnerId == userId)
        {
            permission = ResourcePermission.Owner;
        }
        else
        {
            // 获取有效的文件夹权限（考虑继承）
            permission = await GetEffectiveFolderPermissionAsync(userId, resourceId);
        }

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(ResourcePermissionCacheExpiration);
        _cache.Set(cacheKey, permission, cacheOptions);

        _logger.LogDebug("获取资源权限: UserId={UserId}, ResourceId={ResourceId}, Permission={Permission}",
            userId, resourceId, permission);

        return permission;
    }


    /// <summary>
    /// 检查用户是否为资源的所有者
    /// </summary>
    public async Task<bool> IsResourceOwnerAsync(string userId, string resourceId)
    {
        var resource = await _dbContext.Set<FileItem>()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == resourceId);

        return resource?.OwnerId == userId;
    }

    #endregion

    #region 文件夹权限管理

    /// <summary>
    /// 设置用户对指定文件夹的权限
    /// </summary>
    public async Task SetFolderPermissionAsync(string ownerId, string folderId, string targetUserId, ResourcePermission permission)
    {
        _logger.LogInformation("设置文件夹权限: OwnerId={OwnerId}, FolderId={FolderId}, TargetUserId={TargetUserId}, Permission={Permission}",
            ownerId, folderId, targetUserId, permission);

        // 验证文件夹存在且是目录
        var folder = await _dbContext.Set<FileItem>()
            .FirstOrDefaultAsync(f => f.Id == folderId && f.IsDirectory);

        if (folder == null)
        {
            throw new FolderNotFoundException(folderId);
        }

        // 验证操作者是否有权限管理该文件夹
        await ValidateFolderManagementPermissionAsync(ownerId, folder);

        // 不能为自己设置权限
        if (ownerId == targetUserId)
        {
            throw new CannotSetPermissionForSelfException();
        }

        // 验证目标用户存在
        var targetUserExists = await _dbContext.Set<User>()
            .AnyAsync(u => u.Id == targetUserId);

        if (!targetUserExists)
        {
            throw new UserNotFoundException($"目标用户不存在: {targetUserId}");
        }

        // 查找现有权限记录
        var existingPermission = await _dbContext.Set<FolderPermission>()
            .FirstOrDefaultAsync(fp => fp.FolderId == folderId && fp.UserId == targetUserId);

        if (existingPermission != null)
        {
            // 更新现有权限
            existingPermission.Permission = permission;
            existingPermission.GrantedBy = ownerId;
            existingPermission.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            // 创建新权限记录
            var newPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = folderId,
                UserId = targetUserId,
                Permission = permission,
                GrantedBy = ownerId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _dbContext.Set<FolderPermission>().Add(newPermission);
        }

        await _dbContext.SaveChangesAsync();

        // 清除相关缓存
        await RefreshFolderPermissionCacheAsync(folderId);
        InvalidateUserResourcePermissionCache(targetUserId, folderId);

        _logger.LogInformation("文件夹权限设置成功: FolderId={FolderId}, TargetUserId={TargetUserId}, Permission={Permission}",
            folderId, targetUserId, permission);
    }


    /// <summary>
    /// 移除用户对指定文件夹的权限
    /// </summary>
    public async Task RemoveFolderPermissionAsync(string ownerId, string folderId, string targetUserId)
    {
        _logger.LogInformation("移除文件夹权限: OwnerId={OwnerId}, FolderId={FolderId}, TargetUserId={TargetUserId}",
            ownerId, folderId, targetUserId);

        // 验证文件夹存在且是目录
        var folder = await _dbContext.Set<FileItem>()
            .FirstOrDefaultAsync(f => f.Id == folderId && f.IsDirectory);

        if (folder == null)
        {
            throw new FolderNotFoundException(folderId);
        }

        // 验证操作者是否有权限管理该文件夹
        await ValidateFolderManagementPermissionAsync(ownerId, folder);

        // 不能撤销所有者的权限
        if (folder.OwnerId == targetUserId)
        {
            throw new CannotRevokeOwnerPermissionException(folderId);
        }

        // 查找并删除权限记录
        var permission = await _dbContext.Set<FolderPermission>()
            .FirstOrDefaultAsync(fp => fp.FolderId == folderId && fp.UserId == targetUserId);

        if (permission != null)
        {
            _dbContext.Set<FolderPermission>().Remove(permission);
            await _dbContext.SaveChangesAsync();

            // 清除相关缓存
            await RefreshFolderPermissionCacheAsync(folderId);
            InvalidateUserResourcePermissionCache(targetUserId, folderId);

            _logger.LogInformation("文件夹权限移除成功: FolderId={FolderId}, TargetUserId={TargetUserId}",
                folderId, targetUserId);
        }
        else
        {
            _logger.LogDebug("文件夹权限不存在，无需移除: FolderId={FolderId}, TargetUserId={TargetUserId}",
                folderId, targetUserId);
        }
    }

    /// <summary>
    /// 获取文件夹的所有权限设置
    /// </summary>
    public async Task<IEnumerable<FolderPermissionDto>> GetFolderPermissionsAsync(string folderId)
    {
        var cacheKey = $"{FolderPermissionsCacheKeyPrefix}{folderId}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermissionDto>? cachedPermissions) && cachedPermissions != null)
        {
            _logger.LogDebug("从缓存获取文件夹权限列表: FolderId={FolderId}", folderId);
            return cachedPermissions;
        }

        // 从数据库获取
        var permissions = await _dbContext.Set<FolderPermission>()
            .AsNoTracking()
            .Include(fp => fp.Folder)
            .Include(fp => fp.User)
            .Include(fp => fp.Grantor)
            .Where(fp => fp.FolderId == folderId)
            .Select(fp => new FolderPermissionDto(
                fp.FolderId,
                fp.Folder.Name,
                fp.UserId,
                fp.User.Username,
                fp.Permission,
                fp.GrantedBy,
                fp.Grantor.Username,
                fp.CreatedAt
            ))
            .ToListAsync();

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(FolderPermissionsCacheExpiration);
        _cache.Set(cacheKey, permissions.AsEnumerable(), cacheOptions);

        _logger.LogDebug("获取文件夹权限列表: FolderId={FolderId}, Count={Count}", folderId, permissions.Count);

        return permissions;
    }


    /// <summary>
    /// 批量设置文件夹权限
    /// </summary>
    public async Task BatchSetFolderPermissionsAsync(string ownerId, IEnumerable<FolderPermissionRequest> requests)
    {
        var requestList = requests.ToList();
        
        if (requestList.Count == 0)
        {
            return;
        }

        _logger.LogInformation("批量设置文件夹权限: OwnerId={OwnerId}, Count={Count}", ownerId, requestList.Count);

        // 获取所有涉及的文件夹 ID
        var folderIds = requestList.Select(r => r.FolderId).Distinct().ToList();
        var targetUserIds = requestList.Select(r => r.UserId).Distinct().ToList();

        // 批量验证文件夹存在
        var folders = await _dbContext.Set<FileItem>()
            .Where(f => folderIds.Contains(f.Id) && f.IsDirectory)
            .ToDictionaryAsync(f => f.Id);

        // 检查是否有不存在的文件夹
        var missingFolders = folderIds.Except(folders.Keys).ToList();
        if (missingFolders.Count > 0)
        {
            throw new FolderNotFoundException(missingFolders.First());
        }

        // 验证操作者对所有文件夹都有管理权限
        foreach (var folder in folders.Values)
        {
            await ValidateFolderManagementPermissionAsync(ownerId, folder);
        }

        // 验证所有目标用户存在
        var existingUserIds = await _dbContext.Set<User>()
            .Where(u => targetUserIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync();

        var missingUsers = targetUserIds.Except(existingUserIds).ToList();
        if (missingUsers.Count > 0)
        {
            throw new UserNotFoundException($"目标用户不存在: {missingUsers.First()}");
        }

        // 获取现有权限记录
        var existingPermissions = await _dbContext.Set<FolderPermission>()
            .Where(fp => folderIds.Contains(fp.FolderId) && targetUserIds.Contains(fp.UserId))
            .ToDictionaryAsync(fp => (fp.FolderId, fp.UserId));

        var now = DateTime.UtcNow;

        foreach (var request in requestList)
        {
            // 不能为自己设置权限
            if (ownerId == request.UserId)
            {
                continue;
            }

            var key = (request.FolderId, request.UserId);
            if (existingPermissions.TryGetValue(key, out var existing))
            {
                // 更新现有权限
                existing.Permission = request.Permission;
                existing.GrantedBy = ownerId;
                existing.UpdatedAt = now;
            }
            else
            {
                // 创建新权限
                var newPermission = new FolderPermission
                {
                    Id = Guid.NewGuid().ToString(),
                    FolderId = request.FolderId,
                    UserId = request.UserId,
                    Permission = request.Permission,
                    GrantedBy = ownerId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _dbContext.Set<FolderPermission>().Add(newPermission);
            }
        }

        await _dbContext.SaveChangesAsync();

        // 清除相关缓存
        foreach (var folderId in folderIds)
        {
            await RefreshFolderPermissionCacheAsync(folderId);
        }
        foreach (var userId in targetUserIds)
        {
            foreach (var folderId in folderIds)
            {
                InvalidateUserResourcePermissionCache(userId, folderId);
            }
        }

        _logger.LogInformation("批量设置文件夹权限完成: Count={Count}", requestList.Count);
    }


    /// <summary>
    /// 批量移除文件夹权限
    /// </summary>
    public async Task BatchRemoveFolderPermissionsAsync(string ownerId, IEnumerable<(string FolderId, string UserId)> requests)
    {
        var requestList = requests.ToList();
        
        if (requestList.Count == 0)
        {
            return;
        }

        _logger.LogInformation("批量移除文件夹权限: OwnerId={OwnerId}, Count={Count}", ownerId, requestList.Count);

        // 获取所有涉及的文件夹 ID
        var folderIds = requestList.Select(r => r.FolderId).Distinct().ToList();

        // 批量验证文件夹存在
        var folders = await _dbContext.Set<FileItem>()
            .Where(f => folderIds.Contains(f.Id) && f.IsDirectory)
            .ToDictionaryAsync(f => f.Id);

        // 验证操作者对所有文件夹都有管理权限
        foreach (var folder in folders.Values)
        {
            await ValidateFolderManagementPermissionAsync(ownerId, folder);
        }

        // 检查是否尝试撤销所有者权限
        foreach (var request in requestList)
        {
            if (folders.TryGetValue(request.FolderId, out var folder) && folder.OwnerId == request.UserId)
            {
                throw new CannotRevokeOwnerPermissionException(request.FolderId);
            }
        }

        // 批量删除权限记录
        var permissionsToRemove = await _dbContext.Set<FolderPermission>()
            .Where(fp => requestList.Any(r => r.FolderId == fp.FolderId && r.UserId == fp.UserId))
            .ToListAsync();

        if (permissionsToRemove.Count > 0)
        {
            _dbContext.Set<FolderPermission>().RemoveRange(permissionsToRemove);
            await _dbContext.SaveChangesAsync();
        }

        // 清除相关缓存
        foreach (var request in requestList)
        {
            await RefreshFolderPermissionCacheAsync(request.FolderId);
            InvalidateUserResourcePermissionCache(request.UserId, request.FolderId);
        }

        _logger.LogInformation("批量移除文件夹权限完成: Count={Count}", permissionsToRemove.Count);
    }

    #endregion


    #region 权限继承

    /// <summary>
    /// 获取文件夹的有效权限（考虑继承）
    /// 如果文件夹没有设置独立权限，则继承父文件夹的权限
    /// </summary>
    public async Task<ResourcePermission> GetEffectiveFolderPermissionAsync(string userId, string folderId)
    {
        _logger.LogDebug("获取有效文件夹权限: UserId={UserId}, FolderId={FolderId}", userId, folderId);

        // 首先检查当前文件夹是否有直接权限设置
        var directPermission = await _dbContext.Set<FolderPermission>()
            .AsNoTracking()
            .FirstOrDefaultAsync(fp => fp.FolderId == folderId && fp.UserId == userId);

        if (directPermission != null)
        {
            _logger.LogDebug("找到直接权限设置: FolderId={FolderId}, Permission={Permission}",
                folderId, directPermission.Permission);
            return directPermission.Permission;
        }

        // 如果没有直接权限，向上查找父文件夹的权限
        var folder = await _dbContext.Set<FileItem>()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == folderId);

        if (folder == null)
        {
            return ResourcePermission.None;
        }

        // 如果是所有者，返回 Owner 权限
        if (folder.OwnerId == userId)
        {
            return ResourcePermission.Owner;
        }

        // 递归查找父文件夹权限
        if (!string.IsNullOrEmpty(folder.ParentId))
        {
            var parentPermission = await GetEffectiveFolderPermissionAsync(userId, folder.ParentId);
            if (parentPermission != ResourcePermission.None)
            {
                _logger.LogDebug("继承父文件夹权限: FolderId={FolderId}, ParentId={ParentId}, Permission={Permission}",
                    folderId, folder.ParentId, parentPermission);
                return parentPermission;
            }
        }

        return ResourcePermission.None;
    }

    /// <summary>
    /// 检查文件夹是否有独立的权限设置（非继承）
    /// </summary>
    public async Task<bool> HasIndependentPermissionAsync(string folderId)
    {
        return await _dbContext.Set<FolderPermission>()
            .AsNoTracking()
            .AnyAsync(fp => fp.FolderId == folderId);
    }

    #endregion


    #region 用户权限信息

    /// <summary>
    /// 获取用户的完整权限信息
    /// 用于登录响应
    /// </summary>
    public async Task<UserPermissionInfoDto> GetUserPermissionInfoAsync(string userId)
    {
        _logger.LogDebug("获取用户完整权限信息: UserId={UserId}", userId);

        // 获取用户信息
        var user = await _dbContext.Set<User>()
            .AsNoTracking()
            .Include(u => u.Quota)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        // 获取功能权限
        var featurePermissions = await GetUserFeaturePermissionsAsync(userId);
        var permissionList = _roleService.ConvertPermissionsToStringList(featurePermissions);

        // 构建配额信息
        UserQuotaDto quotaDto;
        if (user.Quota != null)
        {
            quotaDto = new UserQuotaDto(
                UserId: userId,
                StorageLimit: user.Quota.StorageLimit,
                StorageUsed: user.Quota.StorageUsed,
                StorageAvailable: user.Quota.StorageAvailable,
                UsagePercent: user.Quota.UsagePercent,
                SingleFileLimit: user.Quota.SingleFileLimit,
                FileCountLimit: user.Quota.FileCountLimit,
                UnlimitedStorage: user.Quota.UnlimitedStorage,
                LastCalculatedAt: user.Quota.LastCalculatedAt
            );
        }
        else
        {
            // 如果没有配额记录，使用角色默认配额
            var roleQuota = await _roleService.GetRoleQuotaDefaultsAsync(user.Role);
            quotaDto = new UserQuotaDto(
                UserId: userId,
                StorageLimit: roleQuota.StorageLimit,
                StorageUsed: 0,
                StorageAvailable: roleQuota.StorageLimit,
                UsagePercent: 0,
                SingleFileLimit: roleQuota.SingleFileLimit,
                FileCountLimit: roleQuota.FileCountLimit,
                UnlimitedStorage: roleQuota.UnlimitedStorage,
                LastCalculatedAt: null
            );
        }

        return new UserPermissionInfoDto(
            UserId: userId,
            Role: user.Role,
            FeaturePermissions: (long)featurePermissions,
            FeaturePermissionList: permissionList,
            Quota: quotaDto
        );
    }

    #endregion


    #region 缓存管理

    /// <summary>
    /// 刷新用户权限缓存
    /// 当用户角色变更时调用
    /// </summary>
    public Task RefreshUserPermissionCacheAsync(string userId)
    {
        _logger.LogDebug("刷新用户权限缓存: UserId={UserId}", userId);

        // 清除用户功能权限缓存
        var featureCacheKey = $"{UserFeaturePermissionCacheKeyPrefix}{userId}";
        _cache.Remove(featureCacheKey);

        // 注意：资源权限缓存会在下次访问时自动重新加载
        // 这里不需要主动清除所有资源权限缓存，因为数量可能很大

        return Task.CompletedTask;
    }

    /// <summary>
    /// 刷新文件夹权限缓存
    /// 当文件夹权限变更时调用
    /// </summary>
    public Task RefreshFolderPermissionCacheAsync(string folderId)
    {
        _logger.LogDebug("刷新文件夹权限缓存: FolderId={FolderId}", folderId);

        var cacheKey = $"{FolderPermissionsCacheKeyPrefix}{folderId}";
        _cache.Remove(cacheKey);

        return Task.CompletedTask;
    }

    /// <summary>
    /// 清除所有权限缓存
    /// </summary>
    public Task ClearAllPermissionCacheAsync()
    {
        _logger.LogInformation("清除所有权限缓存");

        // 由于 IMemoryCache 不支持按前缀清除，
        // 这里我们只能等待缓存自然过期
        // 在生产环境中，可以考虑使用 Redis 等支持按前缀删除的缓存

        // 如果使用的是 MemoryCache，可以通过重新创建缓存实例来清除
        // 但这需要在 DI 容器中进行特殊处理

        _logger.LogWarning("MemoryCache 不支持按前缀清除，缓存将在过期后自动清除");

        return Task.CompletedTask;
    }

    #endregion


    #region 私有辅助方法

    /// <summary>
    /// 验证操作者是否有权限管理指定文件夹
    /// </summary>
    /// <param name="operatorId">操作者 ID</param>
    /// <param name="folder">文件夹实体</param>
    private async Task ValidateFolderManagementPermissionAsync(string operatorId, FileItem folder)
    {
        // 如果是文件夹所有者，直接允许
        if (folder.OwnerId == operatorId)
        {
            return;
        }

        // 检查操作者是否有该文件夹的 Admin 权限
        var operatorPermission = await GetEffectiveFolderPermissionAsync(operatorId, folder.Id);
        if (!operatorPermission.HasFlag(ResourcePermission.Admin))
        {
            throw new NotFolderOwnerException(folder.Id);
        }
    }

    /// <summary>
    /// 使用户对特定资源的权限缓存失效
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="resourceId">资源 ID</param>
    private void InvalidateUserResourcePermissionCache(string userId, string resourceId)
    {
        var cacheKey = $"{UserResourcePermissionCacheKeyPrefix}{userId}:{resourceId}";
        _cache.Remove(cacheKey);
    }

    #endregion
}
