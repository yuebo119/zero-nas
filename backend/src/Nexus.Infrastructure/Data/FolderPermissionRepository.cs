using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件夹权限仓储实现
/// 提供文件夹权限数据的持久化操作，支持缓存
/// </summary>
public class FolderPermissionRepository : IFolderPermissionRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IMemoryCache _cache;
    private readonly ILogger<FolderPermissionRepository> _logger;

    // 缓存键前缀
    private const string PermissionByFolderCacheKeyPrefix = "repo:folderperm:folder:";
    private const string PermissionByUserCacheKeyPrefix = "repo:folderperm:user:";
    private const string PermissionByFolderUserCacheKeyPrefix = "repo:folderperm:folderuser:";

    // 缓存过期时间
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    public FolderPermissionRepository(
        AppDbContext dbContext,
        IMemoryCache cache,
        ILogger<FolderPermissionRepository> logger)
    {
        _dbContext = dbContext;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// 根据 ID 获取文件夹权限
    /// </summary>
    public async Task<FolderPermission?> GetByIdAsync(string id)
    {
        return await _dbContext.FolderPermissions
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Grantor)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    /// <summary>
    /// 获取文件夹的所有权限
    /// </summary>
    public async Task<IEnumerable<FolderPermission>> GetByFolderIdAsync(string folderId)
    {
        var cacheKey = $"{PermissionByFolderCacheKeyPrefix}{folderId}";

        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cachedPermissions) && cachedPermissions != null)
        {
            _logger.LogDebug("从缓存获取文件夹权限: FolderId={FolderId}", folderId);
            return cachedPermissions;
        }

        var permissions = await _dbContext.FolderPermissions
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Grantor)
            .Where(p => p.FolderId == folderId)
            .ToListAsync();

        _cache.Set(cacheKey, permissions, CacheExpiration);
        _logger.LogDebug("从数据库获取文件夹权限: FolderId={FolderId}, Count={Count}", folderId, permissions.Count);

        return permissions;
    }

    /// <summary>
    /// 获取用户在指定文件夹的权限
    /// </summary>
    public async Task<FolderPermission?> GetByFolderAndUserAsync(string folderId, string userId)
    {
        var cacheKey = $"{PermissionByFolderUserCacheKeyPrefix}{folderId}:{userId}";

        if (_cache.TryGetValue(cacheKey, out FolderPermission? cachedPermission))
        {
            _logger.LogDebug("从缓存获取文件夹用户权限: FolderId={FolderId}, UserId={UserId}", folderId, userId);
            return cachedPermission;
        }

        var permission = await _dbContext.FolderPermissions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.FolderId == folderId && p.UserId == userId);

        if (permission != null)
        {
            _cache.Set(cacheKey, permission, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取文件夹用户权限: FolderId={FolderId}, UserId={UserId}, Found={Found}",
            folderId, userId, permission != null);

        return permission;
    }

    /// <summary>
    /// 获取用户的所有文件夹权限
    /// </summary>
    public async Task<IEnumerable<FolderPermission>> GetByUserIdAsync(string userId)
    {
        var cacheKey = $"{PermissionByUserCacheKeyPrefix}{userId}";

        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cachedPermissions) && cachedPermissions != null)
        {
            _logger.LogDebug("从缓存获取用户文件夹权限: UserId={UserId}", userId);
            return cachedPermissions;
        }

        var permissions = await _dbContext.FolderPermissions
            .AsNoTracking()
            .Include(p => p.Folder)
            .Where(p => p.UserId == userId)
            .ToListAsync();

        _cache.Set(cacheKey, permissions, CacheExpiration);
        _logger.LogDebug("从数据库获取用户文件夹权限: UserId={UserId}, Count={Count}", userId, permissions.Count);

        return permissions;
    }

    /// <summary>
    /// 创建文件夹权限
    /// </summary>
    public async Task<FolderPermission> CreateAsync(FolderPermission permission)
    {
        permission.Id = string.IsNullOrEmpty(permission.Id) ? Guid.NewGuid().ToString() : permission.Id;
        permission.CreatedAt = DateTime.UtcNow;
        permission.UpdatedAt = DateTime.UtcNow;

        _dbContext.FolderPermissions.Add(permission);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
        _logger.LogInformation("创建文件夹权限: FolderId={FolderId}, UserId={UserId}, Permission={Permission}",
            permission.FolderId, permission.UserId, permission.Permission);

        return permission;
    }

    /// <summary>
    /// 更新文件夹权限
    /// </summary>
    public async Task UpdateAsync(FolderPermission permission)
    {
        permission.UpdatedAt = DateTime.UtcNow;

        _dbContext.FolderPermissions.Update(permission);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
        _logger.LogInformation("更新文件夹权限: FolderId={FolderId}, UserId={UserId}, Permission={Permission}",
            permission.FolderId, permission.UserId, permission.Permission);
    }

    /// <summary>
    /// 删除文件夹权限
    /// </summary>
    public async Task<bool> DeleteAsync(string id)
    {
        var permission = await _dbContext.FolderPermissions.FindAsync(id);
        if (permission == null)
        {
            _logger.LogWarning("删除文件夹权限失败，权限不存在: Id={Id}", id);
            return false;
        }

        _dbContext.FolderPermissions.Remove(permission);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
        _logger.LogInformation("删除文件夹权限: Id={Id}, FolderId={FolderId}, UserId={UserId}",
            id, permission.FolderId, permission.UserId);

        return true;
    }

    /// <summary>
    /// 删除文件夹的所有权限
    /// </summary>
    public async Task<int> DeleteByFolderIdAsync(string folderId)
    {
        var permissions = await _dbContext.FolderPermissions
            .Where(p => p.FolderId == folderId)
            .ToListAsync();

        if (permissions.Count == 0)
        {
            return 0;
        }

        _dbContext.FolderPermissions.RemoveRange(permissions);
        await _dbContext.SaveChangesAsync();

        // 清除所有相关缓存
        foreach (var permission in permissions)
        {
            InvalidateCache(permission.FolderId, permission.UserId);
        }

        _logger.LogInformation("删除文件夹所有权限: FolderId={FolderId}, Count={Count}", folderId, permissions.Count);

        return permissions.Count;
    }

    /// <summary>
    /// 删除用户在指定文件夹的权限
    /// </summary>
    public async Task<bool> DeleteByFolderAndUserAsync(string folderId, string userId)
    {
        var permission = await _dbContext.FolderPermissions
            .FirstOrDefaultAsync(p => p.FolderId == folderId && p.UserId == userId);

        if (permission == null)
        {
            _logger.LogWarning("删除文件夹用户权限失败，权限不存在: FolderId={FolderId}, UserId={UserId}",
                folderId, userId);
            return false;
        }

        _dbContext.FolderPermissions.Remove(permission);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(folderId, userId);
        _logger.LogInformation("删除文件夹用户权限: FolderId={FolderId}, UserId={UserId}", folderId, userId);

        return true;
    }

    /// <summary>
    /// 删除用户的所有文件夹权限
    /// </summary>
    public async Task<int> DeleteByUserIdAsync(string userId)
    {
        var permissions = await _dbContext.FolderPermissions
            .Where(p => p.UserId == userId)
            .ToListAsync();

        if (permissions.Count == 0)
        {
            return 0;
        }

        _dbContext.FolderPermissions.RemoveRange(permissions);
        await _dbContext.SaveChangesAsync();

        // 清除所有相关缓存
        foreach (var permission in permissions)
        {
            InvalidateCache(permission.FolderId, permission.UserId);
        }

        _logger.LogInformation("删除用户所有文件夹权限: UserId={UserId}, Count={Count}", userId, permissions.Count);

        return permissions.Count;
    }

    /// <summary>
    /// 检查权限是否存在
    /// </summary>
    public async Task<bool> ExistsAsync(string folderId, string userId)
    {
        return await _dbContext.FolderPermissions
            .AnyAsync(p => p.FolderId == folderId && p.UserId == userId);
    }

    /// <summary>
    /// 批量创建文件夹权限
    /// </summary>
    public async Task CreateBatchAsync(IEnumerable<FolderPermission> permissions)
    {
        var permissionList = permissions.ToList();
        var now = DateTime.UtcNow;

        foreach (var permission in permissionList)
        {
            permission.Id = string.IsNullOrEmpty(permission.Id) ? Guid.NewGuid().ToString() : permission.Id;
            permission.CreatedAt = now;
            permission.UpdatedAt = now;
        }

        _dbContext.FolderPermissions.AddRange(permissionList);
        await _dbContext.SaveChangesAsync();

        // 清除所有相关缓存
        foreach (var permission in permissionList)
        {
            InvalidateCache(permission.FolderId, permission.UserId);
        }

        _logger.LogInformation("批量创建文件夹权限: Count={Count}", permissionList.Count);
    }

    /// <summary>
    /// 批量更新文件夹权限
    /// </summary>
    public async Task UpdateBatchAsync(IEnumerable<FolderPermission> permissions)
    {
        var permissionList = permissions.ToList();
        var now = DateTime.UtcNow;

        foreach (var permission in permissionList)
        {
            permission.UpdatedAt = now;
        }

        _dbContext.FolderPermissions.UpdateRange(permissionList);
        await _dbContext.SaveChangesAsync();

        // 清除所有相关缓存
        foreach (var permission in permissionList)
        {
            InvalidateCache(permission.FolderId, permission.UserId);
        }

        _logger.LogInformation("批量更新文件夹权限: Count={Count}", permissionList.Count);
    }

    /// <summary>
    /// 批量删除文件夹权限
    /// </summary>
    public async Task<int> DeleteBatchAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        var permissions = await _dbContext.FolderPermissions
            .Where(p => idList.Contains(p.Id))
            .ToListAsync();

        if (permissions.Count == 0)
        {
            return 0;
        }

        _dbContext.FolderPermissions.RemoveRange(permissions);
        await _dbContext.SaveChangesAsync();

        // 清除所有相关缓存
        foreach (var permission in permissions)
        {
            InvalidateCache(permission.FolderId, permission.UserId);
        }

        _logger.LogInformation("批量删除文件夹权限: Count={Count}", permissions.Count);

        return permissions.Count;
    }

    /// <summary>
    /// 获取授予指定用户权限的所有记录
    /// </summary>
    public async Task<IEnumerable<FolderPermission>> GetByGrantorAsync(string grantedBy)
    {
        return await _dbContext.FolderPermissions
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Folder)
            .Where(p => p.GrantedBy == grantedBy)
            .ToListAsync();
    }

    /// <summary>
    /// 获取文件夹权限统计
    /// </summary>
    public async Task<FolderPermissionStats> GetFolderPermissionStatsAsync(string folderId)
    {
        var permissions = await _dbContext.FolderPermissions
            .AsNoTracking()
            .Where(p => p.FolderId == folderId)
            .ToListAsync();

        var readOnlyCount = permissions.Count(p => p.Permission == ResourcePermission.ReadOnly);
        var readWriteCount = permissions.Count(p => p.Permission == ResourcePermission.ReadWrite);
        var fullAccessCount = permissions.Count(p => p.Permission == ResourcePermission.Full);
        var adminCount = permissions.Count(p => p.Permission.HasFlag(ResourcePermission.Admin));

        return new FolderPermissionStats(
            FolderId: folderId,
            TotalPermissions: permissions.Count,
            ReadOnlyCount: readOnlyCount,
            ReadWriteCount: readWriteCount,
            FullAccessCount: fullAccessCount,
            AdminCount: adminCount
        );
    }

    #region 私有方法

    /// <summary>
    /// 使缓存失效
    /// </summary>
    private void InvalidateCache(string folderId, string userId)
    {
        _cache.Remove($"{PermissionByFolderCacheKeyPrefix}{folderId}");
        _cache.Remove($"{PermissionByUserCacheKeyPrefix}{userId}");
        _cache.Remove($"{PermissionByFolderUserCacheKeyPrefix}{folderId}:{userId}");

        _logger.LogDebug("文件夹权限缓存已清除: FolderId={FolderId}, UserId={UserId}", folderId, userId);
    }

    #endregion
}
