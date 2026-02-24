using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件夹权限仓储实现
/// 提供文件夹权限数据的持久化操作，支持缓存
/// </summary>
public class FolderPermissionRepository : IFolderPermissionRepository
{
    private readonly ISqlSugarClient _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<FolderPermissionRepository> _logger;

    private const string PermissionByFolderCacheKeyPrefix = "repo:folderperm:folder:";
    private const string PermissionByUserCacheKeyPrefix = "repo:folderperm:user:";
    private const string PermissionByFolderUserCacheKeyPrefix = "repo:folderperm:folderuser:";
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    public FolderPermissionRepository(
        ISqlSugarClient db,
        IMemoryCache cache,
        ILogger<FolderPermissionRepository> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<FolderPermission?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var perm = await _db.Queryable<FolderPermission>().FirstAsync(p => p.Id == id);
        if (perm != null) await LoadNavigationProperties(perm);
        return perm;
    }

    public async Task<IEnumerable<FolderPermission>> GetByFolderIdAsync(string folderId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByFolderCacheKeyPrefix}{folderId}";
        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cached) && cached != null)
            return cached;

        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.FolderId == folderId)
            .ToListAsync();

        await LoadNavigationPropertiesBatch(permissions);

        _cache.Set(cacheKey, (IEnumerable<FolderPermission>)permissions, CacheExpiration);
        return permissions;
    }

    public async Task<FolderPermission?> GetByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByFolderUserCacheKeyPrefix}{folderId}:{userId}";
        if (_cache.TryGetValue(cacheKey, out FolderPermission? cached))
            return cached;

        var permission = await _db.Queryable<FolderPermission>()
            .FirstAsync(p => p.FolderId == folderId && p.UserId == userId);

        if (permission != null)
            _cache.Set(cacheKey, permission, CacheExpiration);

        return permission;
    }

    public async Task<IEnumerable<FolderPermission>> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByUserCacheKeyPrefix}{userId}";
        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cached) && cached != null)
            return cached;

        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.UserId == userId)
            .ToListAsync();

        // 加载 Folder
        if (permissions.Count > 0)
        {
            var folderIds = permissions.Select(p => p.FolderId).Distinct().ToList();
            var folders = await _db.Queryable<FileItem>()
                .Where(f => folderIds.Contains(f.Id))
                .ToListAsync();
            var folderDict = folders.ToDictionary(f => f.Id);
            foreach (var p in permissions)
                if (folderDict.TryGetValue(p.FolderId, out var folder))
                    p.Folder = folder;
        }

        _cache.Set(cacheKey, (IEnumerable<FolderPermission>)permissions, CacheExpiration);
        return permissions;
    }

    public async Task<FolderPermission> CreateAsync(FolderPermission permission, CancellationToken ct = default)
    {
        permission.Id = string.IsNullOrEmpty(permission.Id) ? Guid.NewGuid().ToString() : permission.Id;
        permission.CreatedAt = DateTime.UtcNow;
        permission.UpdatedAt = DateTime.UtcNow;

        await _db.Insertable(permission).ExecuteCommandAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
        _logger.LogInformation("创建文件夹权限: FolderId={FolderId}, UserId={UserId}", permission.FolderId, permission.UserId);
        return permission;
    }

    public async Task UpdateAsync(FolderPermission permission, CancellationToken ct = default)
    {
        permission.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(permission).ExecuteCommandAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        var permission = await _db.Queryable<FolderPermission>().FirstAsync(p => p.Id == id);
        if (permission == null) return false;

        await _db.Deleteable<FolderPermission>().In(id).ExecuteCommandAsync();

        InvalidateCache(permission.FolderId, permission.UserId);
        return true;
    }

    public async Task<int> DeleteByFolderIdAsync(string folderId, CancellationToken ct = default)
    {
        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.FolderId == folderId).ToListAsync();
        if (permissions.Count == 0) return 0;

        await _db.Deleteable<FolderPermission>()
            .Where(p => p.FolderId == folderId).ExecuteCommandAsync();

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return permissions.Count;
    }

    public async Task<bool> DeleteByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default)
    {
        var count = await _db.Deleteable<FolderPermission>()
            .Where(p => p.FolderId == folderId && p.UserId == userId)
            .ExecuteCommandAsync();
        if (count == 0) return false;

        InvalidateCache(folderId, userId);
        return true;
    }

    public async Task<int> DeleteByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.UserId == userId).ToListAsync();
        if (permissions.Count == 0) return 0;

        await _db.Deleteable<FolderPermission>()
            .Where(p => p.UserId == userId).ExecuteCommandAsync();

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return permissions.Count;
    }

    public async Task<bool> ExistsAsync(string folderId, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<FolderPermission>()
            .AnyAsync(p => p.FolderId == folderId && p.UserId == userId);
    }

    public async Task CreateBatchAsync(IEnumerable<FolderPermission> permissions, CancellationToken ct = default)
    {
        var list = permissions.ToList();
        var now = DateTime.UtcNow;
        foreach (var p in list)
        {
            p.Id = string.IsNullOrEmpty(p.Id) ? Guid.NewGuid().ToString() : p.Id;
            p.CreatedAt = now;
            p.UpdatedAt = now;
        }

        await _db.Insertable(list).ExecuteCommandAsync();

        foreach (var p in list) InvalidateCache(p.FolderId, p.UserId);
    }

    public async Task UpdateBatchAsync(IEnumerable<FolderPermission> permissions, CancellationToken ct = default)
    {
        var list = permissions.ToList();
        var now = DateTime.UtcNow;
        foreach (var p in list) p.UpdatedAt = now;

        await _db.Updateable(list).ExecuteCommandAsync();

        foreach (var p in list) InvalidateCache(p.FolderId, p.UserId);
    }

    public async Task<int> DeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => idList.Contains(p.Id)).ToListAsync();
        if (permissions.Count == 0) return 0;

        await _db.Deleteable<FolderPermission>()
            .Where(p => idList.Contains(p.Id)).ExecuteCommandAsync();

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return permissions.Count;
    }

    public async Task<IEnumerable<FolderPermission>> GetByGrantorAsync(string grantedBy, CancellationToken ct = default)
    {
        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.GrantedBy == grantedBy).ToListAsync();

        await LoadNavigationPropertiesBatch(permissions);
        return permissions;
    }

    public async Task<FolderPermissionStats> GetFolderPermissionStatsAsync(string folderId, CancellationToken ct = default)
    {
        var permissions = await _db.Queryable<FolderPermission>()
            .Where(p => p.FolderId == folderId).ToListAsync();

        return new FolderPermissionStats(
            FolderId: folderId,
            TotalPermissions: permissions.Count,
            ReadOnlyCount: permissions.Count(p => p.Permission == ResourcePermission.ReadOnly),
            ReadWriteCount: permissions.Count(p => p.Permission == ResourcePermission.ReadWrite),
            FullAccessCount: permissions.Count(p => p.Permission == ResourcePermission.Full),
            AdminCount: permissions.Count(p => p.Permission.HasFlag(ResourcePermission.Admin))
        );
    }

    #region 辅助方法

    private async Task LoadNavigationProperties(FolderPermission perm)
    {
        perm.User = await _db.Queryable<User>().FirstAsync(u => u.Id == perm.UserId);
        perm.Grantor = await _db.Queryable<User>().FirstAsync(u => u.Id == perm.GrantedBy);
    }

    private async Task LoadNavigationPropertiesBatch(List<FolderPermission> permissions)
    {
        if (permissions.Count == 0) return;

        var userIds = permissions.SelectMany(p => new[] { p.UserId, p.GrantedBy }).Distinct().ToList();
        var users = await _db.Queryable<User>()
            .Where(u => userIds.Contains(u.Id)).ToListAsync();
        var userDict = users.ToDictionary(u => u.Id);

        foreach (var p in permissions)
        {
            if (userDict.TryGetValue(p.UserId, out var user)) p.User = user;
            if (userDict.TryGetValue(p.GrantedBy, out var grantor)) p.Grantor = grantor;
        }
    }

    private void InvalidateCache(string folderId, string userId)
    {
        _cache.Remove($"{PermissionByFolderCacheKeyPrefix}{folderId}");
        _cache.Remove($"{PermissionByUserCacheKeyPrefix}{userId}");
        _cache.Remove($"{PermissionByFolderUserCacheKeyPrefix}{folderId}:{userId}");
    }

    #endregion
}
