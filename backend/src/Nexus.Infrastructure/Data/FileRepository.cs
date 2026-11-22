using System.Runtime.CompilerServices;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 文件仓储实现（PalORM）
/// 动态筛选与排序走 {N} 占位符 + FormattableStringFactory；
/// 递归 CTE（面包屑/后代）与统计查询走原生 SQL + 实体/投影映射。
/// </summary>
public class FileRepository(DataSessionPool<SqliteProvider> pool) : IFileRepository
{
    /// <summary>IN 列表分片大小，避开 SQLite 变量上限（与 ShareRepository 同口径）</summary>
    private const int FileIdChunkSize = 2000;

    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    public async Task<FileItem?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FileItem>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 根据 ID 获取文件（包含 Owner）
    /// </summary>
    public async Task<FileItem?> GetByIdWithDetailsAsync(string id)
    {
        await using var db = await _pool.RentAsync();
        var rows = await db.From<FileItem>().Where($"Id = {id}").ToListAsync();
        var file = rows.FirstOrDefault();
        if (file != null)
        {
            var owners = await db.From<User>().Where($"Id = {file.OwnerId}").ToListAsync();
            file.Owner = owners.FirstOrDefault()!;
        }
        return file;
    }

    /// <summary>
    /// 根据多个 ID 批量获取文件
    /// </summary>
    public async Task<List<FileItem>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return [];

        await using var db = await _pool.RentAsync();
        return await db.From<FileItem>().WhereIn(f => f.Id, idList).ToListAsync();
    }

    /// <summary>
    /// 根据路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPathAsync(string path, string ownerId)
    {
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        await using var db = await _pool.RentAsync();
        var rows = await db.From<FileItem>()
            .Where($"Path = {normalizedPath} AND OwnerId = {ownerId} AND IsDeleted = 0")
            .ToListAsync();
        return rows.FirstOrDefault();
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
        await using var db = await _pool.RentAsync(ct);
        var (where, args) = BuildFileFilter(ownerId, parentId, search, type, includeDeleted);

        var total = await db.CountAsync<FileItem>(
            FormattableStringFactory.Create(where, args));

        // 排序（文件夹优先 + 动态字段）；列名与方向来自白名单映射，非用户原文，可安全内联
        var sortColumn = sortBy.ToLower() switch
        {
            "size" => "Size",
            "createdat" => "CreatedAt",
            "updatedat" => "UpdatedAt",
            _ => "Name"
        };
        var direction = sortOrder.Equals("desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

        // 列清单显式按实体声明序（SqlFragments），兼容存量库 ALTER 补列后的列序漂移
        var items = await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                $"SELECT {SqlFragments.FileItemColumns("f")} FROM FileItems f WHERE {where} " +
                $"ORDER BY f.IsDirectory DESC, {sortColumn} {direction} " +
                $"LIMIT {{{args.Length}}}, {{{args.Length + 1}}}",
                [.. args, (page - 1) * pageSize, pageSize]));

        return (items, (int)total);
    }

    /// <inheritdoc />
    public async Task<(IEnumerable<FileItem> Items, int Total)> GetAllForIndexingAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);

        var total = await db.CountAsync<FileItem>(
            FormattableStringFactory.Create("IsDeleted = 0"));

        // 列清单显式按实体声明序（SqlFragments），与 GetFilesAsync 同口径
        var items = await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                $"SELECT {SqlFragments.FileItemColumns("f")} FROM FileItems f WHERE f.IsDeleted = 0 " +
                $"ORDER BY f.CreatedAt LIMIT {{0}}, {{1}}",
                (page - 1) * pageSize, pageSize));

        return (items, (int)total);
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, string>> GetOcrTextsAsync(
        IEnumerable<string> fileIds, CancellationToken ct = default)
    {
        var ids = fileIds.ToList();
        if (ids.Count == 0) return [];

        await using var db = await _pool.RentAsync(ct);

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        // 按片查询，避开 SQLite 变量上限；只取非空 OCR 文字
        foreach (var chunk in ids.Chunk(FileIdChunkSize))
        {
            var placeholders = string.Join(", ", chunk.Select((_, i) => $"{{{i}}}"));
            var rows = await db.QueryAsync<OcrTextProjection>(
                FormattableStringFactory.Create(
                    $"SELECT m.FileId AS FileId, m.OcrText AS OcrText FROM MediaMetadata m " +
                    $"WHERE m.OcrText IS NOT NULL AND m.OcrText <> '' AND m.FileId IN ({placeholders})",
                    chunk.Cast<object>().ToArray()));

            foreach (var row in rows)
            {
                if (!string.IsNullOrEmpty(row.OcrText))
                {
                    result[row.FileId] = row.OcrText;
                }
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task TouchAccessAsync(string fileId, DateTime accessedAt, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE FileItems SET LastAccessAt = {0} WHERE Id = {1}", accessedAt, fileId),
            ct);
    }

    /// <inheritdoc />
    public async Task<StorageTemperatureResponse> GetTemperatureAggregatesAsync(
        DateTime hotSince, DateTime coldBefore, string? userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);

        // 动态条件一律 {N} 占位符 + args（userId/日期绝不 C# 插值进 SQL）
        var ownerArgs = new List<object?>();
        var ownerFilter = string.IsNullOrEmpty(userId) ? "" : $" AND OwnerId = {{{ownerArgs.Count}}}";
        if (!string.IsNullOrEmpty(userId)) ownerArgs.Add(userId);

        async Task<TemperatureBucket> BucketAsync(string accessTemplate, object?[] accessArgs)
        {
            var where = $"IsDeleted = 0 AND IsDirectory = 0{ownerFilter} AND {accessTemplate}";

            var allArgs = new object?[ownerArgs.Count + accessArgs.Length];
            ownerArgs.CopyTo(allArgs, 0);
            accessArgs.CopyTo(allArgs, ownerArgs.Count);

            var count = await db.ScalarAsync<long>(
                FormattableStringFactory.Create($"SELECT COUNT(*) FROM FileItems WHERE {where}", allArgs),
                false, ct);
            var size = await db.ScalarAsync<long>(
                FormattableStringFactory.Create($"SELECT COALESCE(SUM(Size), 0) FROM FileItems WHERE {where}", allArgs),
                false, ct);

            return new TemperatureBucket(count, size);
        }

        // COALESCE(LastAccessAt, CreatedAt)：从未访问的文件按创建时间归桶
        var hot = await BucketAsync(
            $"COALESCE(LastAccessAt, CreatedAt) >= {{{ownerArgs.Count}}}",
            [hotSince]);
        var warm = await BucketAsync(
            $"COALESCE(LastAccessAt, CreatedAt) < {{{ownerArgs.Count}}} AND COALESCE(LastAccessAt, CreatedAt) >= {{{ownerArgs.Count + 1}}}",
            [hotSince, coldBefore]);
        var cold = await BucketAsync(
            $"COALESCE(LastAccessAt, CreatedAt) < {{{ownerArgs.Count}}}",
            [coldBefore]);

        return new StorageTemperatureResponse(hot, warm, cold, hot.TotalSize + warm.TotalSize + cold.TotalSize);
    }

    /// <summary>
    /// 获取文件夹的直接子项
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetChildrenAsync(string folderId, string ownerId)
    {
        await using var db = await _pool.RentAsync();
        return await db.From<FileItem>()
            .Where($"ParentId = {folderId} AND OwnerId = {ownerId} AND IsDeleted = 0")
            .OrderByDescending(f => f.IsDirectory)
            .OrderBy(f => f.Name)
            .ToListAsync();
    }

    /// <summary>
    /// 获取文件夹的子项数量
    /// </summary>
    public async Task<int> GetChildrenCountAsync(string folderId)
    {
        await using var db = await _pool.RentAsync();
        return (int)await db.CountAsync<FileItem>(
            $"ParentId = {folderId} AND IsDeleted = 0");
    }

    /// <summary>
    /// 获取文件夹的所有子项（递归 CTE）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllChildrenAsync(string folderId)
    {
        await using var db = await _pool.RentAsync();
        // 递归 CTE 走原生 SQL（与原 SQL 一致，folderId 参数化）。
        // 列清单以拼接进格式串（非插值洞）的方式内联：插值洞会被 PalORM
        // 参数化，列清单不能出现在参数位置；CTE 显式列名声明消解递归项列引用歧义
        return await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                "WITH RECURSIVE descendants(" + SqlFragments.FileItemCteColumnNames() + ") AS (" +
                "SELECT " + SqlFragments.FileItemColumns("f") + " FROM FileItems f WHERE f.ParentId = {0} " +
                "UNION ALL " +
                "SELECT " + SqlFragments.FileItemColumns("fi") + " FROM FileItems fi " +
                "INNER JOIN descendants d ON fi.ParentId = d.Id) " +
                "SELECT * FROM descendants",
                folderId));
    }

    /// <summary>
    /// 获取面包屑路径（递归 CTE）
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetBreadcrumbsAsync(string? fileId, string ownerId)
    {
        if (fileId == null) return [];

        await using var db = await _pool.RentAsync();
        // 递归 CTE 走原生 SQL，fileId/ownerId 参数化；列清单内联方式同 GetAllChildrenAsync。
        // 归属条件写在锚点与递归两处：只限锚点的话，跨用户的 ParentId 链仍会被带出来。
        var breadcrumbs = await db.QueryAsync<FileItem>(
            FormattableStringFactory.Create(
                "WITH RECURSIVE ancestors(" + SqlFragments.FileItemCteColumnNames() + ") AS (" +
                "SELECT " + SqlFragments.FileItemColumns("f") + " FROM FileItems f WHERE f.Id = {0} AND f.OwnerId = {1} " +
                "UNION ALL " +
                "SELECT " + SqlFragments.FileItemColumns("fi") + " FROM FileItems fi " +
                "INNER JOIN ancestors a ON fi.Id = a.ParentId AND fi.OwnerId = {1}) " +
                "SELECT * FROM ancestors",
                fileId, ownerId));
        breadcrumbs.Reverse();
        return breadcrumbs;
    }

    /// <summary>
    /// 检查路径是否存在
    /// </summary>
    public async Task<bool> ExistsByPathAsync(string path, string ownerId)
    {
        var normalizedPath = PathHelper.NormalizeForDatabase(path);
        await using var db = await _pool.RentAsync();
        return await db.CountAsync<FileItem>(
            $"Path = {normalizedPath} AND OwnerId = {ownerId} AND IsDeleted = 0") > 0;
    }

    /// <summary>
    /// 检查物理路径是否已被该用户的活跃记录占用
    /// </summary>
    public async Task<bool> ExistsByPhysicalPathAsync(
        string physicalPath, string ownerId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.CountAsync<FileItem>(
            $"PhysicalPath = {physicalPath} AND OwnerId = {ownerId} AND IsDeleted = 0") > 0;
    }

    /// <summary>
    /// 检查名称在父文件夹中是否存在
    /// </summary>
    public async Task<bool> ExistsByNameInParentAsync(string name, string? parentId, string ownerId, string? excludeId = null)
    {
        await using var db = await _pool.RentAsync();
        // COLLATE NOCASE：Windows 文件系统不区分大小写，按 BINARY 比较会让
        // "Report.txt" 与 "report.txt" 同时通过检查，最终落到同一物理文件互相覆盖。
        var conditions = new List<string> { "Name COLLATE NOCASE = {0}", $"OwnerId = {{1}}", "IsDeleted = 0" };
        var args = new List<object?> { name, ownerId };

        if (parentId == null)
        {
            conditions.Add("ParentId IS NULL");
        }
        else
        {
            conditions.Add($"ParentId = {{{args.Count}}}");
            args.Add(parentId);
        }

        if (excludeId != null)
        {
            conditions.Add($"Id != {{{args.Count}}}");
            args.Add(excludeId);
        }

        return await db.CountAsync<FileItem>(
            FormattableStringFactory.Create(string.Join(" AND ", conditions), [.. args])) > 0;
    }

    /// <summary>
    /// 创建文件/文件夹
    /// </summary>
    public async Task<FileItem> CreateAsync(FileItem item)
    {
        await using var db = await _pool.RentAsync();
        await db.InsertAsync(item);
        return item;
    }

    /// <summary>
    /// 批量创建文件/文件夹
    /// </summary>
    public async Task<IEnumerable<FileItem>> CreateManyAsync(IEnumerable<FileItem> items)
    {
        var itemList = items.ToList();
        if (itemList.Count == 0) return itemList;

        await using var db = await _pool.RentAsync();
        // 探针九实证：BulkInsertAsync 与多行 VALUES（50 行/批）持平（约 5.9ms/100 行），
        // 单条 100 行大语句因 SQL 解析开销反而 10.9ms；SqlSugar 同操作约 2-3ms，
        // 差距在库实现。批量创建在 NAS 场景（批量上传/拷贝）量级可接受，保持 idiomatic API。
        await db.BulkInsertAsync(itemList, 500);
        return itemList;
    }

    /// <summary>
    /// 更新文件/文件夹
    /// </summary>
    public async Task UpdateAsync(FileItem item)
    {
        item.UpdatedAt = DateTime.UtcNow;
        await using var db = await _pool.RentAsync();
        await db.UpdateAsync(item);
    }

    /// <summary>
    /// 批量更新文件/文件夹
    /// </summary>
    public async Task UpdateManyAsync(IEnumerable<FileItem> items)
    {
        var itemList = items.ToList();
        if (itemList.Count == 0) return;

        foreach (var item in itemList)
        {
            item.UpdatedAt = DateTime.UtcNow;
        }

        await using var db = await _pool.RentAsync();

        // PalORM 无按实体列表批量更新入口，逐条更新；但必须包在一个事务里：
        // 同步/批量操作可能涉及上千行，逐条自动提交会产生大量 WAL 往返，
        // 中途失败还会留下“一半已更新”的状态。
        await db.WithTransaction(async token =>
        {
            foreach (var item in itemList)
            {
                await db.UpdateAsync(item, token);
            }
        }, null, CancellationToken.None);
    }

    /// <summary>
    /// 删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        await using var db = await _pool.RentAsync();
        await db.DeleteAsync<FileItem>(id);
    }

    /// <summary>
    /// 批量删除文件/文件夹（物理删除）
    /// </summary>
    public async Task DeleteManyAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        var placeholders = new List<string>();
        var args = new List<object?>();
        foreach (var id in idList)
        {
            placeholders.Add($"{{{args.Count}}}");
            args.Add(id);
        }

        await using var db = await _pool.RentAsync();
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"DELETE FROM FileItems WHERE Id IN ({string.Join(",", placeholders)})", [.. args]));
    }

    /// <summary>
    /// 按文件 ID 级联删除全部子表记录。
    /// SQLite 除 UserPreferences 外无外键声明，永久删文件必须显式清子表，
    /// 否则相册幽灵照片、批量分享静默丢文件、AI 语义搜索命中失效向量。
    /// FolderPermissions 按 FolderId 清（文件 Id 不会命中权限行，无害）。
    /// </summary>
    public async Task DeleteCascadeByFileIdsAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToArray();
        if (idList.Length == 0) return;

        await using var db = await _pool.RentAsync(ct);
        foreach (var chunk in idList.Chunk(FileIdChunkSize))
        {
            var placeholders = string.Join(",", chunk.Select((_, i) => $"{{{i}}}"));
            var args = chunk.Cast<object>().ToArray();

            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM MediaMetadata WHERE FileId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM ShareLinkFiles WHERE FileId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM ShareLinks WHERE FileId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM AlbumPhotos WHERE PhotoId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM Faces WHERE PhotoId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM ImageEmbeddings WHERE FileId IN ({placeholders})", args));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                $"DELETE FROM FolderPermissions WHERE FolderId IN ({placeholders})", args));
        }
    }

    /// <summary>
    /// 删除用户的所有文件记录（单事务：六条语句要么全生效要么全不生效，
    /// 否则中途失败会留下子表已清、FileItems 还在的半途状态）
    /// </summary>
    public async Task DeleteAllByOwnerAsync(string ownerId)
    {
        await using var db = await _pool.RentAsync();
        await db.WithTransaction(async _ =>
        {
            // 1. 删除 ImageEmbeddings
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ImageEmbeddings WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));

            // 2. 删除 Faces（按照片与按人物两条线）
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM Faces WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM Faces WHERE PersonId IN (SELECT Id FROM Persons WHERE OwnerId = {0})", ownerId));

            // 3. 删除相册关联与相册（含用户文件被他人相册引用的情况）
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM AlbumPhotos WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM AlbumPhotos WHERE AlbumId IN (SELECT Id FROM Albums WHERE OwnerId = {0})", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM Albums WHERE OwnerId = {0}", ownerId));

            // 4. 删除人物
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM Persons WHERE OwnerId = {0}", ownerId));

            // 5. 删除分享（创建者 + 文件两条线，清理关联表）
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ShareLinkFiles WHERE ShareLinkId IN (SELECT Id FROM ShareLinks WHERE CreatedBy = {0})", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ShareLinkFiles WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ShareLinks WHERE CreatedBy = {0}", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ShareLinks WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));

            // 6. 删除文件夹权限（仅该用户拥有的文件夹）
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM FolderPermissions WHERE FolderId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));

            // 7. 删除 MediaMetadata
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM MediaMetadata WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", ownerId));

            // 8. 解除自引用外键并删除 FileItems
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "UPDATE FileItems SET ParentId = NULL WHERE OwnerId = {0}", ownerId));
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM FileItems WHERE OwnerId = {0}", ownerId));
        }, null);
    }

    /// <summary>
    /// 获取回收站中的文件
    /// </summary>
    public async Task<(IEnumerable<FileItem> Items, int Total)> GetRecycledFilesAsync(
        string ownerId,
        int page,
        int pageSize)
    {
        await using var db = await _pool.RentAsync();
        // 只取顶层已删除项：父节点不在已删除集合中（相关子查询，与原实现语义一致）
        const string Where = "OwnerId = {0} AND IsDeleted = 1 AND (ParentId IS NULL OR ParentId NOT IN " +
                             "(SELECT Id FROM FileItems WHERE IsDeleted = 1))";

        var total = await db.CountAsync<FileItem>(
            FormattableStringFactory.Create(Where, ownerId));

        var items = await db.From<FileItem>()
            .Where(FormattableStringFactory.Create(Where, ownerId))
            .OrderByDescending(f => f.DeletedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // 加载 Owner（单用户查询）
        if (items.Count > 0)
        {
            var owners = await db.From<User>().Where($"Id = {ownerId}").ToListAsync();
            var owner = owners.FirstOrDefault();
            if (owner != null)
            {
                foreach (var item in items)
                    item.Owner = owner;
            }
        }

        return (items, (int)total);
    }

    /// <summary>
    /// 获取回收站中删除时间早于 cutoff 的记录（保留期清理任务用）。
    /// 只取顶层项：子项随父项级联删除，避免重复处理。
    /// </summary>
    public async Task<List<FileItem>> GetExpiredRecycledAsync(
        DateTime cutoff, int limit, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var where = FormattableStringFactory.Create(
            "IsDeleted = 1 AND DeletedAt IS NOT NULL AND DeletedAt < {0} " +
            "AND (ParentId IS NULL OR ParentId NOT IN (SELECT Id FROM FileItems WHERE IsDeleted = 1))",
            cutoff);

        var rows = await db.From<FileItem>()
            .Where(where)
            .OrderBy(f => f.DeletedAt)
            .Take(limit)
            .ToListAsync(ct);

        return rows;
    }

    /// <summary>
    /// 计算用户已使用的存储空间
    /// </summary>
    public async Task<long> CalculateStorageUsedAsync(string ownerId)
    {
        await using var db = await _pool.RentAsync();
        return await db.ScalarAsync<long>(
            $"SELECT COALESCE(SUM(Size), 0) FROM FileItems WHERE OwnerId = {ownerId} AND IsDirectory = 0 AND IsDeleted = 0",
            false);
    }

    /// <summary>
    /// 获取文件统计信息
    /// </summary>
    public async Task<FileStats> GetFileStatsAsync()
    {
        await using var db = await _pool.RentAsync();
        const string FileStatsSql = @"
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
        var rows = await db.QueryAsync<FileStatProjection>(
            FormattableStringFactory.Create(FileStatsSql));

        var dict = rows.ToDictionary(r => r.Category, r => r.Cnt);

        dict.TryGetValue("folders", out var totalFolders);
        dict.TryGetValue("images", out var images);
        dict.TryGetValue("videos", out var videos);
        dict.TryGetValue("documents", out var documents);
        dict.TryGetValue("others", out var others);
        var totalFiles = images + videos + documents + others;

        return new FileStats(totalFiles, totalFolders, images, videos, documents, others);
    }

    /// <summary>
    /// 获取最近的文件
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetRecentFilesAsync(int count)
    {
        await using var db = await _pool.RentAsync();
        return await db.From<FileItem>()
            .Where($"IsDeleted = 0")
            .OrderByDescending(f => f.CreatedAt)
            .Take(count)
            .ToListAsync();
    }

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetLargeFilesAsync(long minSize, int limit, string? userId = null)
    {
        await using var db = await _pool.RentAsync();
        var conditions = new List<string> { "IsDirectory = 0", "IsDeleted = 0", $"Size >= {{{0}}}" };
        var args = new List<object?> { minSize };
        if (!string.IsNullOrEmpty(userId))
        {
            conditions.Add($"OwnerId = {{{args.Count}}}");
            args.Add(userId);
        }

        var items = await db.From<FileItem>()
            .Where(FormattableStringFactory.Create(string.Join(" AND ", conditions), [.. args]))
            .OrderByDescending(f => f.Size)
            .Take(limit)
            .ToListAsync();

        await LoadOwners(db, items);
        return items;
    }

    /// <summary>
    /// 获取所有文件用于重复检测
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllFilesForDuplicateCheckAsync(string? userId = null)
    {
        await using var db = await _pool.RentAsync();
        var conditions = new List<string> { "IsDirectory = 0", "IsDeleted = 0", "Size > 0" };
        var args = new List<object?>();
        if (!string.IsNullOrEmpty(userId))
        {
            conditions.Add($"OwnerId = {{{args.Count}}}");
            args.Add(userId);
        }

        var items = await db.From<FileItem>()
            .Where(FormattableStringFactory.Create(string.Join(" AND ", conditions), [.. args]))
            .OrderBy(f => f.OwnerId)
            .Take(50000)
            .ToListAsync();
        await LoadOwners(db, items);
        return items;
    }

    /// <summary>
    /// 获取存储分布统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetStorageDistributionAsync()
    {
        await using var db = await _pool.RentAsync();
        const string DistributionSql = @"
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
        var rows = await db.QueryAsync<StorageDistributionProjection>(
            FormattableStringFactory.Create(DistributionSql));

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

    /// <summary>
    /// 根据物理路径获取文件
    /// </summary>
    public async Task<FileItem?> GetByPhysicalPathAsync(string physicalPath)
    {
        await using var db = await _pool.RentAsync();
        var rows = await db.From<FileItem>().Where($"PhysicalPath = {physicalPath}").ToListAsync();
        return rows.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<bool> ExistsForeignPhysicalPathAsync(string ownerId, string physicalPath, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // COLLATE NOCASE：Windows 文件系统大小写不敏感，SQLite 默认 BINARY 比较
        // 会让 C:\Data\A.txt 与 c:\data\a.txt 通过"非他人占用"校验后被覆盖。
        var count = await db.CountAsync<FileItem>(
            $"PhysicalPath COLLATE NOCASE = {physicalPath} AND OwnerId <> {ownerId}", ct);
        return count > 0;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsForeignUnderPhysicalPathAsync(string ownerId, string physicalPath, CancellationToken ct = default)
    {
        var prefix = physicalPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        await using var db = await _pool.RentAsync(ct);
        var count = await db.CountAsync<FileItem>(
            $"substr(PhysicalPath, 1, {prefix.Length}) COLLATE NOCASE = {prefix} AND OwnerId <> {ownerId}", ct);
        return count > 0;
    }

    /// <summary>
    /// 获取用户的所有文件
    /// </summary>
    public async Task<IEnumerable<FileItem>> GetAllByOwnerAsync(string ownerId, bool includeDeleted = false)
    {
        await using var db = await _pool.RentAsync();
        var query = db.From<FileItem>().Where($"OwnerId = {ownerId}");
        if (!includeDeleted)
        {
            query = query.Where($"IsDeleted = 0");
        }
        return await query.ToListAsync();
    }

    #region 辅助方法

    /// <summary>
    /// 构造文件列表筛选条件（{N} 占位符 + args）
    /// </summary>
    private static (string Where, object?[] Args) BuildFileFilter(
        string ownerId, string? parentId, string? search, string? type, bool includeDeleted)
    {
        var conditions = new List<string>();
        var args = new List<object?>();

        conditions.Add($"OwnerId = {{{args.Count}}}");
        args.Add(ownerId);

        if (!includeDeleted)
        {
            conditions.Add("IsDeleted = 0");
        }

        // 父文件夹筛选
        if (parentId == null)
        {
            conditions.Add("ParentId IS NULL");
        }
        else
        {
            conditions.Add($"ParentId = {{{args.Count}}}");
            args.Add(parentId);
        }

        // 搜索筛选
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add($"Name LIKE {{{args.Count}}}");
            args.Add($"%{search}%");
        }

        // 类型筛选
        if (!string.IsNullOrWhiteSpace(type))
        {
            conditions.Add(type.ToLower() switch
            {
                "folder" => "IsDirectory = 1",
                "file" => "IsDirectory = 0",
                "image" => "MimeType LIKE 'image/%'",
                "video" => "MimeType LIKE 'video/%'",
                "audio" => "MimeType LIKE 'audio/%'",
                "document" => "(MimeType LIKE 'application/pdf%' OR MimeType LIKE 'application/msword%' " +
                              "OR MimeType LIKE 'application/vnd.openxmlformats%' OR MimeType LIKE 'text/%')",
                _ => "1 = 1"
            });
        }

        return (string.Join(" AND ", conditions), args.ToArray());
    }

    private static async Task LoadOwners(DataSession<SqliteProvider> db, List<FileItem> items)
    {
        if (items.Count == 0) return;

        var ownerIds = items.Select(f => f.OwnerId).Distinct().ToList();
        var owners = await db.From<User>()
            .WhereIn(u => u.Id, ownerIds)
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

/// <summary>
/// OCR 文字查询投影（全文索引重建用，只取 fileId 与文字，避免拉整行）
/// 必须在命名空间下、类外声明：PalORM 源生成器只收录这个作用域的 [Projection] 类型
/// </summary>
[Projection]
public partial class OcrTextProjection
{
    public string FileId { get; set; } = string.Empty;
    public string? OcrText { get; set; }
}

/// <summary>
/// 文件统计投影（原私有嵌套类改公共 [Projection] DTO）
/// </summary>
[Projection]
public partial class FileStatProjection
{
    public string Category { get; set; } = "";

    public int Cnt { get; set; }
}

/// <summary>
/// 存储分布统计投影
/// </summary>
[Projection]
public partial class StorageDistributionProjection
{
    public string Category { get; set; } = "";

    public long TotalSize { get; set; }
}
