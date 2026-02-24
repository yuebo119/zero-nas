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
        var file = await _db.Queryable<FileItem>()
            .FirstAsync(f => f.Id == id);

        if (file != null)
        {
            file.Owner = await _db.Queryable<User>()
                .FirstAsync(u => u.Id == file.OwnerId);
        }

        return file;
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
            var searchLower = search.ToLower();
            query = query.Where(f => f.Name.ToLower().Contains(searchLower));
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

        // 排序（文件夹优先）
        var isDescending = sortOrder.ToLower() == "desc";

        query = sortBy.ToLower() switch
        {
            "name" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).OrderByDescending(f => f.Name)
                : query.OrderByDescending(f => f.IsDirectory).OrderBy(f => f.Name),
            "size" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).OrderByDescending(f => f.Size)
                : query.OrderByDescending(f => f.IsDirectory).OrderBy(f => f.Size),
            "createdat" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).OrderByDescending(f => f.CreatedAt)
                : query.OrderByDescending(f => f.IsDirectory).OrderBy(f => f.CreatedAt),
            "updatedat" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).OrderByDescending(f => f.UpdatedAt)
                : query.OrderByDescending(f => f.IsDirectory).OrderBy(f => f.UpdatedAt),
            _ => query.OrderByDescending(f => f.IsDirectory).OrderBy(f => f.Name)
        };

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
            .Where(f => f.Name.ToLower() == name.ToLower()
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
        // 获取所有已删除的文件
        var allDeleted = await _db.Queryable<FileItem>()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .ToListAsync();

        var deletedIds = allDeleted.Select(f => f.Id).ToHashSet();

        // 只获取顶层删除的项目
        var topLevel = allDeleted
            .Where(f => f.ParentId == null || !deletedIds.Contains(f.ParentId))
            .OrderByDescending(f => f.DeletedAt)
            .ToList();

        var total = topLevel.Count;

        var items = topLevel
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // 加载 Owner
        if (items.Count > 0)
        {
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
        var files = await _db.Queryable<FileItem>()
            .Where(f => !f.IsDeleted)
            .Select(f => new { f.IsDirectory, f.MimeType })
            .ToListAsync();

        var totalFiles = files.Count(f => !f.IsDirectory);
        var totalFolders = files.Count(f => f.IsDirectory);
        var images = files.Count(f => !f.IsDirectory && f.MimeType != null && f.MimeType.StartsWith("image/"));
        var videos = files.Count(f => !f.IsDirectory && f.MimeType != null && f.MimeType.StartsWith("video/"));
        var documents = files.Count(f => !f.IsDirectory && f.MimeType != null && (
            f.MimeType.StartsWith("application/pdf") ||
            f.MimeType.StartsWith("application/msword") ||
            f.MimeType.StartsWith("application/vnd.openxmlformats") ||
            f.MimeType.StartsWith("text/")));
        var others = totalFiles - images - videos - documents;

        return new FileStats(totalFiles, totalFolders, images, videos, documents, others);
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

        var items = await query.ToListAsync();
        await LoadOwners(items);
        return items;
    }

    /// <summary>
    /// 获取存储分布统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetStorageDistributionAsync()
    {
        var files = await _db.Queryable<FileItem>()
            .Where(f => !f.IsDirectory && !f.IsDeleted)
            .Select(f => new { f.MimeType, f.Size })
            .ToListAsync();

        var result = new Dictionary<string, long>
        {
            { "images", 0 },
            { "videos", 0 },
            { "documents", 0 },
            { "others", 0 }
        };

        foreach (var file in files)
        {
            var category = GetFileCategory(file.MimeType);
            result[category] += file.Size;
        }

        return result;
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

    /// <summary>
    /// 清除变更跟踪器（SqlSugar 无需此操作）
    /// </summary>
    public Task ClearChangeTrackerAsync()
    {
        return Task.CompletedTask;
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

    private static string GetFileCategory(string? mimeType)
    {
        if (string.IsNullOrEmpty(mimeType)) return "others";
        if (mimeType.StartsWith("image/")) return "images";
        if (mimeType.StartsWith("video/")) return "videos";
        if (mimeType.StartsWith("application/pdf") ||
            mimeType.StartsWith("application/msword") ||
            mimeType.StartsWith("application/vnd.openxmlformats") ||
            mimeType.StartsWith("text/")) return "documents";
        return "others";
    }

    #endregion
}
