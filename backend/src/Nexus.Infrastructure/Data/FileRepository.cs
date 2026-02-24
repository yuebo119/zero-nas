using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件仓储实现
/// 提供文件数据的 CRUD 操作
/// </summary>
public class FileRepository : IFileRepository
{
    private readonly ISqlSugarClient _db;

    public FileRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    public async Task<FileItem?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        return await _db.Queryable<FileItem>()
            .FirstAsync(f => f.Id == id);
    }

    /// <summary>
    /// 根据 ID 获取文件（包含 Owner）
    /// </summary>
    public async Task<FileItem?> GetByIdWithDetailsAsync(string id)
    {
        return await _db.Queryable<FileItem>()
            .Mapper(f => f.Owner, f => f.OwnerId, f => f.Owner.Id)
            .FirstAsync(f => f.Id == id);
    }

    /// <summary>
    /// 根据多个 ID 批量获取文件
    /// </summary>
    public async Task<List<FileItem>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return new List<FileItem>();

        return await _db.Queryable<FileItem>()
            .Where(f => idList.Contains(f.Id))
            .ToListAsync();
    }

    /// <summary>
    /// 根据路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPathAsync(string path, string ownerId)
    {
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        return await _db.Queryable<FileItem>()
            .FirstAsync(f => f.Path == normalizedPath && f.OwnerId == ownerId && !f.IsDeleted);
    }

    /// <summary>
    /// 获取文件列表（分页、排序、筛选）
    /// </summary>
    public async Task<(IEnumerable<FileItem> Items, int Total)> GetFilesAsync(
        string ownerId,
        string? parentId,
        string? search,
        string? type,
        string sortBy,
        string sortOrder,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken ct = default)
    {
        var query = _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId);

        if (!includeDeleted)
        {
            query = query.Where(f => !f.IsDeleted);
        }

        // 父文件夹筛选
        if (parentId == null)
        {
            query = query.Where(f => f.ParentId == null);
        }
        else
        {
            query = query.Where(f => f.ParentId == parentId);
        }

        // 搜索筛选
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(f => f.Name.Contains(search));
        }

        // 类型筛选
        if (!string.IsNullOrWhiteSpace(type))
        {
            query = type.ToLower() switch
            {
                "folder" => query.Where(f => f.IsDirectory),
                "file" => query.Where(f => !f.IsDirectory),
                "image" => query.Where(f => f.MimeType != null && f.MimeType.StartsWith("image/")),
                "video" => query.Where(f => f.MimeType != null && f.MimeType.StartsWith("video/")),
                "audio" => query.Where(f => f.MimeType != null && f.MimeType.StartsWith("audio/")),
                "document" => query.Where(f => f.MimeType != null && (
                    f.MimeType.StartsWith("application/pdf") ||
                    f.MimeType.StartsWith("application/msword") ||
                    f.MimeType.StartsWith("application/vnd.openxmlformats") ||
                    f.MimeType.StartsWith("text/"))),
                _ => query
            };
        }

        var total = await query.CountAsync();

        // 排序（文件夹优先 + 动态字段）
        var sortColumn = sortBy.ToLower() switch
        {
            "size" => "Size",
            "createdat" => "CreatedAt",
            "updatedat" => "UpdatedAt",
            _ => "Name"
        };
        var direction = sortOrder.Equals("desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
        query = query.OrderByDescending(f => f.IsDirectory).OrderBy($"{sortColumn} {direction}");

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>
    /// 获取文件夹的子项数量
    /// </summary>
    public async Task<int> GetChildrenCountAsync(string folderId)
    {
        return await _db.Queryable<FileItem>()
            .Where(f => f.ParentId == folderId && !f.IsDeleted)
            .CountAsync();
    }

    /// <summary>
    /// 获取文件夹的直接子项
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetChildrenAsync(string folderId, string ownerId)
    {
        return await _db.Queryable<FileItem>()
            .Where(f => f.ParentId == folderId && f.OwnerId == ownerId && !f.IsDeleted)
            .OrderByDescending(f => f.IsDirectory)
            .OrderBy(f => f.Name)
            .ToListAsync();
    }

    /// <summary>
    /// 获取文件夹的所有子项（递归 CTE）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllChildrenAsync(string folderId)
    {
        var sql = @"
            WITH RECURSIVE descendants AS (
                SELECT * FROM FileItems WHERE ParentId = @folderId
                UNION ALL
                SELECT fi.* FROM FileItems fi
                INNER JOIN descendants d ON fi.ParentId = d.Id
            )
            SELECT * FROM descendants";

        return await _db.Ado.SqlQueryAsync<FileItem>(sql, new SugarParameter("@folderId", folderId));
    }

    /// <summary>
    /// 获取面包屑路径（递归 CTE）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetBreadcrumbsAsync(string? fileId)
    {
        if (fileId == null) return new List<FileItem>();

        var sql = @"
            WITH RECURSIVE ancestors AS (
                SELECT * FROM FileItems WHERE Id = @fileId
                UNION ALL
                SELECT fi.* FROM FileItems fi
                INNER JOIN ancestors a ON fi.Id = a.ParentId
            )
            SELECT * FROM ancestors";

        var breadcrumbs = await _db.Ado.SqlQueryAsync<FileItem>(sql, new SugarParameter("@fileId", fileId));
        breadcrumbs.Reverse();
        return breadcrumbs;
    }

    /// <summary>
    /// 检查路径是否存在
    /// </summary>
    public async Task<bool> ExistsByPathAsync(string path, string ownerId)
    {
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        return await _db.Queryable<FileItem>()
            .AnyAsync(f => f.Path == normalizedPath && f.OwnerId == ownerId && !f.IsDeleted);
    }

    /// <summary>
    /// 检查名称在父文件夹中是否存在
    /// </summary>
    public async Task<bool> ExistsByNameInParentAsync(string name, string? parentId, string ownerId, string? excludeId = null)
    {
        var query = _db.Queryable<FileItem>()
            .Where(f => f.Name == name
                && f.OwnerId == ownerId
                && !f.IsDeleted);

        if (parentId == null)
        {
            query = query.Where(f => f.ParentId == null);
        }
        else
        {
            query = query.Where(f => f.ParentId == parentId);
        }

        if (excludeId != null)
        {
            query = query.Where(f => f.Id != excludeId);
        }

        return await query.AnyAsync();
    }

    /// <summary>
    /// 创建文件/文件夹
    /// </summary>
    public async Task<FileItem> CreateAsync(FileItem item)
    {
        await _db.Insertable(item).ExecuteCommandAsync();
        return item;
    }

    /// <summary>
    /// 批量创建文件/文件夹
    /// </summary>
    public async Task<IEnumerable<FileItem>> CreateManyAsync(IEnumerable<FileItem> items)
    {
        var itemList = items.ToList();
        await _db.Insertable(itemList).ExecuteCommandAsync();
        return itemList;
    }

    /// <summary>
    /// 更新文件/文件夹
    /// </summary>
    public async Task UpdateAsync(FileItem item)
    {
        item.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(item).ExecuteCommandAsync();
    }

    /// <summary>
    /// 批量更新文件/文件夹
    /// </summary>
    public async Task UpdateManyAsync(IEnumerable<FileItem> items)
    {
        var itemList = items.ToList();
        foreach (var item in itemList)
        {
            item.UpdatedAt = DateTime.UtcNow;
        }
        await _db.Updateable(itemList).ExecuteCommandAsync();
    }

    /// <summary>
    /// 删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        await _db.Deleteable<FileItem>().In(id).ExecuteCommandAsync();
    }

    /// <summary>
    /// 批量删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteManyAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count > 0)
        {
            await _db.Deleteable<FileItem>().In(idList).ExecuteCommandAsync();
        }
    }

    /// <summary>
    /// 删除用户的所有文件记录
    /// </summary>
    public async Task DeleteAllByOwnerAsync(string ownerId)
    {
        // 1. 删除 ImageEmbeddings
        await _db.Ado.ExecuteCommandAsync(
            "DELETE FROM ImageEmbeddings WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = @ownerId)",
            new SugarParameter("@ownerId", ownerId));

        // 2. 删除 Faces
        await _db.Ado.ExecuteCommandAsync(
            "DELETE FROM Faces WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = @ownerId)",
            new SugarParameter("@ownerId", ownerId));

        // 3. 删除 ShareLinks
        await _db.Ado.ExecuteCommandAsync(
            "DELETE FROM ShareLinks WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = @ownerId)",
            new SugarParameter("@ownerId", ownerId));

        // 4. 删除 MediaMetadata
        await _db.Ado.ExecuteCommandAsync(
            "DELETE FROM MediaMetadata WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = @ownerId)",
            new SugarParameter("@ownerId", ownerId));

        // 5. 解除自引用外键
        await _db.Ado.ExecuteCommandAsync(
            "UPDATE FileItems SET ParentId = NULL WHERE OwnerId = @ownerId",
            new SugarParameter("@ownerId", ownerId));

        // 6. 删除 FileItems
        await _db.Ado.ExecuteCommandAsync(
            "DELETE FROM FileItems WHERE OwnerId = @ownerId",
            new SugarParameter("@ownerId", ownerId));
    }

    /// <summary>
    /// 获取回收站中的文件
    /// </summary>
    public async Task<(IEnumerable<FileItem> Items, int Total)> GetRecycledFilesAsync(
        string ownerId,
        int page,
        int pageSize)
    {
        // SQL 子查询：只获取顶层已删除项目（父节点不在已删除集合中）
        var topLevelQuery = _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .Where(f => f.ParentId == null ||
                SqlFunc.Subqueryable<FileItem>().Where(p => p.Id == f.ParentId && p.IsDeleted).NotAny());

        var total = await topLevelQuery.CountAsync();

        var items = await topLevelQuery
            .OrderByDescending(f => f.DeletedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // 加载 Owner（单用户查询，通常只有一个 ownerId）
        if (items.Count > 0)
        {
            var owner = await _db.Queryable<User>().InSingleAsync(ownerId);
            if (owner != null)
            {
                foreach (var item in items)
                    item.Owner = owner;
            }
        }

        return (items, total);
    }

    /// <summary>
    /// 计算用户已使用的存储空间
    /// </summary>
    public async Task<long> CalculateStorageUsedAsync(string ownerId)
    {
        return await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && !f.IsDirectory && !f.IsDeleted)
            .SumAsync(f => f.Size);
    }

    /// <summary>
    /// 获取文件统计信息
    /// </summary>
    public async Task<FileStats> GetFileStatsAsync()
    {
        var sql = @"
            SELECT
                CASE
                    WHEN IsDirectory = 1 THEN 'folders'
                    WHEN MimeType LIKE 'image/%' THEN 'images'
                    WHEN MimeType LIKE 'video/%' THEN 'videos'
                    WHEN MimeType LIKE 'application/pdf%'
                      OR MimeType LIKE 'application/msword%'
                      OR MimeType LIKE 'application/vnd.openxmlformats%'
                      OR MimeType LIKE 'text/%' THEN 'documents'
                    ELSE 'others'
                END AS Category,
                COUNT(*) AS Cnt
            FROM FileItems
            WHERE IsDeleted = 0
            GROUP BY Category";

        var rows = await _db.Ado.SqlQueryAsync<FileStatRow>(sql);
        var dict = rows.ToDictionary(r => r.Category, r => r.Cnt);

        dict.TryGetValue("folders", out var totalFolders);
        dict.TryGetValue("images", out var images);
        dict.TryGetValue("videos", out var videos);
        dict.TryGetValue("documents", out var documents);
        dict.TryGetValue("others", out var others);
        var totalFiles = images + videos + documents + others;

        return new FileStats(totalFiles, totalFolders, images, videos, documents, others);
    }

    private class FileStatRow
    {
        public string Category { get; set; } = "";
        public int Cnt { get; set; }
    }

    /// <summary>
    /// 获取最近的文件
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetRecentFilesAsync(int count)
    {
        return await _db.Queryable<FileItem>()
            .Where(f => !f.IsDeleted)
            .OrderByDescending(f => f.CreatedAt)
            .Take(count)
            .ToListAsync();
    }

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetLargeFilesAsync(long minSize, int limit, string? userId = null)
    {
        var query = _db.Queryable<FileItem>()
            .Where(f => !f.IsDirectory && !f.IsDeleted && f.Size >= minSize);

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(f => f.OwnerId == userId);
        }

        var items = await query
            .OrderByDescending(f => f.Size)
            .Take(limit)
            .ToListAsync();

        await LoadOwners(items);
        return items;
    }

    /// <summary>
    /// 获取所有文件用于重复检测
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllFilesForDuplicateCheckAsync(string? userId = null)
    {
        var query = _db.Queryable<FileItem>()
            .Where(f => !f.IsDirectory && !f.IsDeleted && f.Size > 0);

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(f => f.OwnerId == userId);
        }

        var items = await query
            .OrderBy(f => f.OwnerId)
            .Take(50000)
            .ToListAsync();
        await LoadOwners(items);
        return items;
    }

    /// <summary>
    /// 获取存储分布统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetStorageDistributionAsync()
    {
        var sql = @"
            SELECT
                CASE
                    WHEN MimeType LIKE 'image/%' THEN 'images'
                    WHEN MimeType LIKE 'video/%' THEN 'videos'
                    WHEN MimeType LIKE 'application/pdf%'
                      OR MimeType LIKE 'application/msword%'
                      OR MimeType LIKE 'application/vnd.openxmlformats%'
                      OR MimeType LIKE 'text/%' THEN 'documents'
                    ELSE 'others'
                END AS Category,
                COALESCE(SUM(Size), 0) AS TotalSize
            FROM FileItems
            WHERE IsDirectory = 0 AND IsDeleted = 0
            GROUP BY Category";

        var rows = await _db.Ado.SqlQueryAsync<StorageDistributionRow>(sql);

        var result = new Dictionary<string, long>
        {
            { "images", 0 },
            { "videos", 0 },
            { "documents", 0 },
            { "others", 0 }
        };

        foreach (var row in rows)
        {
            if (result.ContainsKey(row.Category))
                result[row.Category] = row.TotalSize;
        }

        return result;
    }

    private class StorageDistributionRow
    {
        public string Category { get; set; } = "";
        public long TotalSize { get; set; }
    }

    /// <summary>
    /// 根据物理路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPhysicalPathAsync(string physicalPath)
    {
        return await _db.Queryable<FileItem>()
            .FirstAsync(f => f.PhysicalPath == physicalPath);
    }

    /// <summary>
    /// 获取用户的所有文件
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllByOwnerAsync(string ownerId, bool includeDeleted = false)
    {
        var query = _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId);

        if (!includeDeleted)
        {
            query = query.Where(f => !f.IsDeleted);
        }

        return await query.ToListAsync();
    }

    #region 辅助方法

    private async Task LoadOwners(List<FileItem> items)
    {
        if (items.Count == 0) return;

        var ownerIds = items.Select(f => f.OwnerId).Distinct().ToList();
        var owners = await _db.Queryable<User>()
            .Where(u => ownerIds.Contains(u.Id))
            .ToListAsync();
        var ownerDict = owners.ToDictionary(u => u.Id);

        foreach (var item in items)
        {
            if (ownerDict.TryGetValue(item.OwnerId, out var owner))
                item.Owner = owner;
        }
    }

    #endregion
}
