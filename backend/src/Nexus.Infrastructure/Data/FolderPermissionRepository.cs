using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件夹权限仓储实现（PalORM）
/// 提供文件夹权限数据的持久化操作，支持缓存。
/// 导航属性（User/Grantor/Folder）与原实现一致，用批量查询手工装配。
/// </summary>
public class FolderPermissionRepository(
    DataSessionPool<SqliteProvider> pool,
    IMemoryCache cache,
    ILogger<FolderPermissionRepository> logger) : IFolderPermissionRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;
    private readonly IMemoryCache _cache = cache;
    private readonly ILogger<FolderPermissionRepository> _logger = logger;

    private const string PermissionByFolderCacheKeyPrefix = "repo:folderperm:folder:";
    private const string PermissionByUserCacheKeyPrefix = "repo:folderperm:user:";
    private const string PermissionByFolderUserCacheKeyPrefix = "repo:folderperm:folderuser:";
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    public async Task<FolderPermission?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FolderPermission>().Where($"Id = {id}").ToListAsync(ct);
        var perm = rows.FirstOrDefault();
        if (perm != null) await LoadNavigationPropertiesBatch(db, [perm]);
        return perm;
    }

    public async Task<IEnumerable<FolderPermission>> GetByFolderIdAsync(string folderId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByFolderCacheKeyPrefix}{folderId}";
        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cached) && cached != null)
            return cached;

        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"FolderId = {folderId}")
            .ToListAsync(ct);

        await LoadNavigationPropertiesBatch(db, permissions);

        _cache.Set(cacheKey, (IEnumerable<FolderPermission>)permissions, CacheExpiration);
        return permissions;
    }

    public async Task<FolderPermission?> GetByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByFolderUserCacheKeyPrefix}{folderId}:{userId}";
        if (_cache.TryGetValue(cacheKey, out FolderPermission? cached))
            return cached;

        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FolderPermission>()
            .Where($"FolderId = {folderId} AND UserId = {userId}")
            .ToListAsync(ct);
        var permission = rows.FirstOrDefault();

        if (permission != null)
            _cache.Set(cacheKey, permission, CacheExpiration);

        return permission;
    }

    public async Task<IEnumerable<FolderPermission>> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var cacheKey = $"{PermissionByUserCacheKeyPrefix}{userId}";
        if (_cache.TryGetValue(cacheKey, out IEnumerable<FolderPermission>? cached) && cached != null)
            return cached;

        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"UserId = {userId}")
            .ToListAsync(ct);

        // 加载 Folder（与原实现一致的批量加载）
        if (permissions.Count > 0)
        {
            var folderIds = permissions.Select(p => p.FolderId).Distinct().ToList();
            var folders = await db.From<FileItem>()
                .WhereIn(f => f.Id, folderIds)
                .ToListAsync(ct);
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

        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(permission, ct);

        InvalidateCache(permission.FolderId, permission.UserId);
        _logger.LogInformation("创建文件夹权限: FolderId={FolderId}, UserId={UserId}", permission.FolderId, permission.UserId);
        return permission;
    }

    public async Task UpdateAsync(FolderPermission permission, CancellationToken ct = default)
    {
        permission.UpdatedAt = DateTime.UtcNow;
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(permission, ct);

        InvalidateCache(permission.FolderId, permission.UserId);
    }

    public async Task<List<FolderPermission>> GetByFolderIdsAsync(IEnumerable<string> folderIds, CancellationToken ct = default)
    {
        var ids = folderIds.Distinct().ToArray();
        if (ids.Length == 0) return [];

        await using var db = await _pool.RentAsync(ct);
        var placeholders = string.Join(", ", ids.Select((_, i) => $"{{{i}}}"));
        // 显式列清单按实体声明序（非 SELECT *），列序漂移会被 PalORM 响亮拒绝而非静默错位
        return await db.QueryAsync<FolderPermission>(
            FormattableStringFactory.Create(
                $"SELECT Id, FolderId, UserId, Permission, GrantedBy, CreatedAt, UpdatedAt " +
                $"FROM FolderPermissions WHERE FolderId IN ({placeholders})", ids.Cast<object>().ToArray()));
    }

    public async Task<int> DeleteByPairsAsync(IEnumerable<(string FolderId, string UserId)> pairs, CancellationToken ct = default)
    {
        var distinct = pairs.Distinct().ToArray();
        if (distinct.Length == 0) return 0;

        // PalORM 只把 {N} 绑定为 @pN，无名 ? 不会被绑定（会抛参数数不匹配）。
        // 这里按行值生成 {0},{1} / {2},{3} 占位符。
        var values = string.Join(", ", distinct.Select((_, i) => $"({{{i * 2}}}, {{{i * 2 + 1}}})"));
        var args = new List<object?>();
        foreach (var (folderId, userId) in distinct)
        {
            args.Add(folderId);
            args.Add(userId);
        }

        await using var db = await _pool.RentAsync(ct);
        var count = await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"DELETE FROM FolderPermissions WHERE (FolderId, UserId) IN (VALUES {values})", [.. args]));

        foreach (var (folderId, userId) in distinct)
        {
            InvalidateCache(folderId, userId);
        }
        return count;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FolderPermission>().Where($"Id = {id}").ToListAsync(ct);
        var permission = rows.FirstOrDefault();
        if (permission == null) return false;

        await db.DeleteAsync<FolderPermission>(id, ct);

        InvalidateCache(permission.FolderId, permission.UserId);
        return true;
    }

    public async Task<int> DeleteByFolderIdAsync(string folderId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"FolderId = {folderId}").ToListAsync(ct);
        if (permissions.Count == 0) return 0;

        var count = await db.ExecuteAsync(
            $"DELETE FROM FolderPermissions WHERE FolderId = {folderId}", ct);

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return count;
    }

    public async Task<bool> DeleteByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var count = await db.ExecuteAsync(
            $"DELETE FROM FolderPermissions WHERE FolderId = {folderId} AND UserId = {userId}", ct);
        if (count == 0) return false;

        InvalidateCache(folderId, userId);
        return true;
    }

    public async Task<int> DeleteByUserIdAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"UserId = {userId}").ToListAsync(ct);
        if (permissions.Count == 0) return 0;

        var count = await db.ExecuteAsync(
            $"DELETE FROM FolderPermissions WHERE UserId = {userId}", ct);

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return count;
    }

    public async Task<bool> ExistsAsync(string folderId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.CountAsync<FolderPermission>(
            $"FolderId = {folderId} AND UserId = {userId}", ct) > 0;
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

        await using var db = await _pool.RentAsync(ct);
        await db.BulkInsertAsync(list, 500, ct);

        foreach (var p in list) InvalidateCache(p.FolderId, p.UserId);
    }

    public async Task UpdateBatchAsync(IEnumerable<FolderPermission> permissions, CancellationToken ct = default)
    {
        var list = permissions.ToList();
        var now = DateTime.UtcNow;
        foreach (var p in list) p.UpdatedAt = now;

        await using var db = await _pool.RentAsync(ct);
        // PalORM 无批量更新实体列表的入口，逐条 UpdateAsync；包进事务避免
        // 逐条自动提交的 WAL 往返，并保证批内要么全成功要么全回滚
        await db.WithTransaction(async token =>
        {
            foreach (var p in list)
            {
                await db.UpdateAsync(p, token);
            }
        }, null, ct);

        foreach (var p in list) InvalidateCache(p.FolderId, p.UserId);
    }

    public async Task<int> DeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return 0;

        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .WhereIn(p => p.Id, idList)
            .ToListAsync(ct);
        if (permissions.Count == 0) return 0;

        var placeholders = new List<string>();
        var args = new List<object?>();
        foreach (var id in idList)
        {
            placeholders.Add($"{{{args.Count}}}");
            args.Add(id);
        }
        var count = await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"DELETE FROM FolderPermissions WHERE Id IN ({string.Join(",", placeholders)})", [.. args]),
            ct);

        foreach (var p in permissions) InvalidateCache(p.FolderId, p.UserId);
        return count;
    }

    public async Task<IEnumerable<FolderPermission>> GetByGrantorAsync(string grantedBy, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"GrantedBy = {grantedBy}")
            .ToListAsync(ct);

        await LoadNavigationPropertiesBatch(db, permissions);
        return permissions;
    }

    public async Task<FolderPermissionStats> GetFolderPermissionStatsAsync(string folderId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var permissions = await db.From<FolderPermission>()
            .Where($"FolderId = {folderId}")
            .ToListAsync(ct);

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

    /// <summary>
    /// 批量加载 User/Grantor 导航（与原实现一致）
    /// </summary>
    private static async Task LoadNavigationPropertiesBatch(DataSession<SqliteProvider> db, List<FolderPermission> permissions)
    {
        if (permissions.Count == 0) return;

        var userIds = permissions.SelectMany(p => new[] { p.UserId, p.GrantedBy }).Distinct().ToList();
        var users = await db.From<User>()
            .WhereIn(u => u.Id, userIds)
            .ToListAsync();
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
