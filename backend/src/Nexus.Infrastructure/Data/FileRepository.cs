using Microsoft.EntityFrameworkCore;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件仓储实现
/// 提供文件数据的 CRUD 操作
/// </summary>
public class FileRepository : IFileRepository
{
    private readonly AppDbContext _context;

    public FileRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    public async Task<FileItem?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        return await _context.FileItems
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id, ct);
    }

    /// <summary>
    /// 根据 ID 获取文件（包含导航属性）
    /// </summary>
    public async Task<FileItem?> GetByIdWithDetailsAsync(string id)
    {
        return await _context.FileItems
            .AsNoTracking()
            .Include(f => f.Owner)
            .FirstOrDefaultAsync(f => f.Id == id);
    }

    /// <summary>
    /// 根据多个 ID 批量获取文件
    /// </summary>
    public async Task<List<FileItem>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0)
        {
            return new List<FileItem>();
        }

        return await _context.FileItems
            .AsNoTracking()
            .Where(f => idList.Contains(f.Id))
            .ToListAsync();
    }

    /// <summary>
    /// 根据路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPathAsync(string path, string ownerId)
    {
        // 规范化路径进行查询
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        return await _context.FileItems
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Path == normalizedPath && f.OwnerId == ownerId && !f.IsDeleted);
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
        var query = _context.FileItems
            .AsNoTracking()
            .Include(f => f.Owner)
            .Where(f => f.OwnerId == ownerId);

        // 排除已删除的文件（除非明确要求包含）
        if (!includeDeleted)
        {
            query = query.Where(f => !f.IsDeleted);
        }

        // 父文件夹筛选
        query = query.Where(f => f.ParentId == parentId);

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

        // 获取总数
        var total = await query.CountAsync(ct);

        // 排序（文件夹优先）
        var isDescending = sortOrder.ToLower() == "desc";
        
        query = sortBy.ToLower() switch
        {
            "name" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).ThenByDescending(f => f.Name)
                : query.OrderByDescending(f => f.IsDirectory).ThenBy(f => f.Name),
            "size" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).ThenByDescending(f => f.Size)
                : query.OrderByDescending(f => f.IsDirectory).ThenBy(f => f.Size),
            "createdat" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).ThenByDescending(f => f.CreatedAt)
                : query.OrderByDescending(f => f.IsDirectory).ThenBy(f => f.CreatedAt),
            "updatedat" => isDescending
                ? query.OrderByDescending(f => f.IsDirectory).ThenByDescending(f => f.UpdatedAt)
                : query.OrderByDescending(f => f.IsDirectory).ThenBy(f => f.UpdatedAt),
            _ => query.OrderByDescending(f => f.IsDirectory).ThenBy(f => f.Name)
        };

        // 分页
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }


    /// <summary>
    /// 获取文件夹的子项数量
    /// </summary>
    public async Task<int> GetChildrenCountAsync(string folderId)
    {
        return await _context.FileItems
            .AsNoTracking()
            .CountAsync(f => f.ParentId == folderId && !f.IsDeleted);
    }

    /// <summary>
    /// 获取文件夹的直接子项（不递归）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetChildrenAsync(string folderId, string ownerId)
    {
        return await _context.FileItems
            .AsNoTracking()
            .Where(f => f.ParentId == folderId && f.OwnerId == ownerId && !f.IsDeleted)
            .OrderByDescending(f => f.IsDirectory)
            .ThenBy(f => f.Name)
            .ToListAsync();
    }

    /// <summary>
    /// 获取文件夹的所有子项（递归，使用递归 CTE，1 次查询替代 N 次循环）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllChildrenAsync(string folderId)
    {
        return await _context.FileItems
            .FromSqlRaw(@"
                WITH RECURSIVE descendants AS (
                    SELECT * FROM FileItems WHERE ParentId = {0}
                    UNION ALL
                    SELECT fi.* FROM FileItems fi
                    INNER JOIN descendants d ON fi.ParentId = d.Id
                )
                SELECT * FROM descendants", folderId)
            .AsNoTracking()
            .ToListAsync();
    }

    /// <summary>
    /// 获取面包屑路径（使用递归 CTE，1 次查询替代 N 次循环）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetBreadcrumbsAsync(string? fileId)
    {
        if (fileId == null)
        {
            return new List<FileItem>();
        }

        var breadcrumbs = await _context.FileItems
            .FromSqlRaw(@"
                WITH RECURSIVE ancestors AS (
                    SELECT * FROM FileItems WHERE Id = {0}
                    UNION ALL
                    SELECT fi.* FROM FileItems fi
                    INNER JOIN ancestors a ON fi.Id = a.ParentId
                )
                SELECT * FROM ancestors", fileId)
            .AsNoTracking()
            .ToListAsync();

        // CTE 结果是从子到根，需要反转为从根到子
        breadcrumbs.Reverse();
        return breadcrumbs;
    }

    /// <summary>
    /// 检查路径是否存在
    /// </summary>
    public async Task<bool> ExistsByPathAsync(string path, string ownerId)
    {
        // 规范化路径进行查询
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        return await _context.FileItems
            .AnyAsync(f => f.Path == normalizedPath && f.OwnerId == ownerId && !f.IsDeleted);
    }

    /// <summary>
    /// 检查名称在父文件夹中是否存在
    /// </summary>
    public async Task<bool> ExistsByNameInParentAsync(string name, string? parentId, string ownerId, string? excludeId = null)
    {
        var query = _context.FileItems
            .Where(f => f.Name.ToLower() == name.ToLower() 
                && f.ParentId == parentId 
                && f.OwnerId == ownerId 
                && !f.IsDeleted);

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
        _context.FileItems.Add(item);
        await _context.SaveChangesAsync();
        return item;
    }

    /// <summary>
    /// 批量创建文件/文件夹
    /// </summary>
    public async Task<IEnumerable<FileItem>> CreateManyAsync(IEnumerable<FileItem> items)
    {
        var itemList = items.ToList();
        _context.FileItems.AddRange(itemList);
        await _context.SaveChangesAsync();
        return itemList;
    }

    /// <summary>
    /// 更新文件/文件夹
    /// </summary>
    public async Task UpdateAsync(FileItem item)
    {
        item.UpdatedAt = DateTime.UtcNow;
        _context.FileItems.Update(item);
        await _context.SaveChangesAsync();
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
        _context.FileItems.UpdateRange(itemList);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        var item = await _context.FileItems.FindAsync(id);
        if (item != null)
        {
            _context.FileItems.Remove(item);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 批量删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteManyAsync(IEnumerable<string> ids)
    {
        var items = await _context.FileItems
            .Where(f => ids.Contains(f.Id))
            .ToListAsync();
        
        if (items.Count > 0)
        {
            _context.FileItems.RemoveRange(items);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 删除用户的所有文件记录（使用原生 SQL，绕过 EF Core 跟踪）
    /// 需要先删除相关表的外键引用
    /// </summary>
    public async Task DeleteAllByOwnerAsync(string ownerId)
    {
        // 获取用户的所有文件 ID
        var fileIds = await _context.FileItems
            .Where(f => f.OwnerId == ownerId)
            .Select(f => f.Id)
            .ToListAsync();
        
        if (fileIds.Count == 0)
        {
            return;
        }

        // 1. 删除 ImageEmbeddings（引用 FileId）
        await _context.Database.ExecuteSqlRawAsync(
            "DELETE FROM ImageEmbeddings WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId);
        
        // 2. 删除 Faces（引用 PhotoId，即 FileId）
        await _context.Database.ExecuteSqlRawAsync(
            "DELETE FROM Faces WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId);
        
        // 3. 删除 ShareLinks（引用 FileId）
        await _context.Database.ExecuteSqlRawAsync(
            "DELETE FROM ShareLinks WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId);
        
        // 4. 删除 MediaMetadata（引用 FileId）
        await _context.Database.ExecuteSqlRawAsync(
            "DELETE FROM MediaMetadata WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId);
        
        // 5. 先将所有 ParentId 设为 NULL（解除自引用外键）
        await _context.Database.ExecuteSqlRawAsync(
            "UPDATE FileItems SET ParentId = NULL WHERE OwnerId = {0}", ownerId);
        
        // 6. 最后删除 FileItems
        await _context.Database.ExecuteSqlRawAsync(
            "DELETE FROM FileItems WHERE OwnerId = {0}", ownerId);
        
        // 清除变更跟踪器
        _context.ChangeTracker.Clear();
    }

    /// <summary>
    /// 获取回收站中的文件
    /// </summary>
    public async Task<(IEnumerable<FileItem> Items, int Total)> GetRecycledFilesAsync(
        string ownerId,
        int page,
        int pageSize)
    {
        var query = _context.FileItems
            .Include(f => f.Owner)
            .Where(f => f.OwnerId == ownerId && f.IsDeleted);

        // 只获取顶层删除的项目（父项未删除或父项也在回收站中但是是顶层）
        query = query.Where(f => f.ParentId == null || 
            !_context.FileItems.Any(p => p.Id == f.ParentId && p.IsDeleted));

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(f => f.DeletedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>
    /// 计算用户已使用的存储空间
    /// </summary>
    public async Task<long> CalculateStorageUsedAsync(string ownerId)
    {
        return await _context.FileItems
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId && !f.IsDirectory && !f.IsDeleted)
            .SumAsync(f => f.Size);
    }

    /// <summary>
    /// 获取文件统计信息（单次查询替代 5 次 COUNT）
    /// </summary>
    public async Task<FileStats> GetFileStatsAsync()
    {
        var stats = await _context.FileItems
            .AsNoTracking()
            .Where(f => !f.IsDeleted)
            .GroupBy(f => 1)
            .Select(g => new
            {
                TotalFiles = g.Count(f => !f.IsDirectory),
                TotalFolders = g.Count(f => f.IsDirectory),
                Images = g.Count(f => !f.IsDirectory && f.MimeType != null && f.MimeType.StartsWith("image/")),
                Videos = g.Count(f => !f.IsDirectory && f.MimeType != null && f.MimeType.StartsWith("video/")),
                Documents = g.Count(f => !f.IsDirectory && f.MimeType != null && (
                    f.MimeType.StartsWith("application/pdf") ||
                    f.MimeType.StartsWith("application/msword") ||
                    f.MimeType.StartsWith("application/vnd.openxmlformats") ||
                    f.MimeType.StartsWith("text/")))
            })
            .FirstOrDefaultAsync();

        if (stats == null)
        {
            return new FileStats(0, 0, 0, 0, 0, 0);
        }

        var others = stats.TotalFiles - stats.Images - stats.Videos - stats.Documents;
        return new FileStats(stats.TotalFiles, stats.TotalFolders, stats.Images, stats.Videos, stats.Documents, others);
    }

    /// <summary>
    /// 获取最近的文件
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetRecentFilesAsync(int count)
    {
        return await _context.FileItems
            .AsNoTracking()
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
        var query = _context.FileItems
            .AsNoTracking()
            .Include(f => f.Owner)
            .Where(f => !f.IsDirectory && !f.IsDeleted && f.Size >= minSize);

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(f => f.OwnerId == userId);
        }

        return await query
            .OrderByDescending(f => f.Size)
            .Take(limit)
            .ToListAsync();
    }

    /// <summary>
    /// 获取所有文件用于重复检测
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllFilesForDuplicateCheckAsync(string? userId = null)
    {
        var query = _context.FileItems
            .AsNoTracking()
            .Include(f => f.Owner)
            .Where(f => !f.IsDirectory && !f.IsDeleted && f.Size > 0);

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(f => f.OwnerId == userId);
        }

        return await query.ToListAsync();
    }

    /// <summary>
    /// 获取存储分布统计（按文件类型分组）
    /// </summary>
    public async Task<Dictionary<string, long>> GetStorageDistributionAsync()
    {
        // 查询所有非目录、未删除的文件
        var files = await _context.FileItems
            .AsNoTracking()
            .Where(f => !f.IsDirectory && !f.IsDeleted)
            .Select(f => new { f.MimeType, f.Size })
            .ToListAsync();

        // 按类型分组统计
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
    /// 根据 MIME 类型判断文件分类
    /// </summary>
    private static string GetFileCategory(string? mimeType)
    {
        if (string.IsNullOrEmpty(mimeType))
        {
            return "others";
        }

        if (mimeType.StartsWith("image/"))
        {
            return "images";
        }

        if (mimeType.StartsWith("video/"))
        {
            return "videos";
        }

        if (mimeType.StartsWith("application/pdf") ||
            mimeType.StartsWith("application/msword") ||
            mimeType.StartsWith("application/vnd.openxmlformats") ||
            mimeType.StartsWith("text/"))
        {
            return "documents";
        }

        return "others";
    }

    /// <summary>
    /// 根据物理路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPhysicalPathAsync(string physicalPath)
    {
        return await _context.FileItems
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.PhysicalPath == physicalPath);
    }

    /// <summary>
    /// 获取用户的所有文件（用于同步）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllByOwnerAsync(string ownerId, bool includeDeleted = false)
    {
        var query = _context.FileItems
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId);

        if (!includeDeleted)
        {
            query = query.Where(f => !f.IsDeleted);
        }

        return await query.ToListAsync();
    }

    /// <summary>
    /// 清除 DbContext 的变更跟踪器
    /// </summary>
    public Task ClearChangeTrackerAsync()
    {
        _context.ChangeTracker.Clear();
        return Task.CompletedTask;
    }
}
