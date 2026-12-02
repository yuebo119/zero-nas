using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 历史文件迁移：旧布局为「配置根 + 虚拟路径」（多用户共享），
/// 新布局为「配置根 / users/{ownerId} / 虚拟路径」。
///
/// 迁移是幂等的：完成的部署写一个标记文件，后续启动直接跳过。
/// 单条记录冲突（目标已存在、跨卷移动失败）只记录并保留原路径，
/// 该记录仍可通过 DB 中的 PhysicalPath 正常访问，后续重命名/移动时会自动落入新布局。
/// </summary>
public class StorageLayoutMigrator(
    PalSessionPool pool,
    ISettingsService settingsService,
    ILogger<StorageLayoutMigrator> logger) : IStorageLayoutMigrator
{
    private const int PageSize = 500;

    public async Task<int> MigrateAsync(CancellationToken ct = default)
    {
        var markerPath = GetMarkerPath();
        if (File.Exists(markerPath))
        {
            return 0;
        }

        var rootConfig = await settingsService.GetRootDirectoryAsync();
        var configuredRoot = string.IsNullOrWhiteSpace(rootConfig.Path)
            ? PathHelper.StorageRoot
            : rootConfig.Path;

        var migrated = 0;
        var skipped = 0;
        var offset = 0;

        await using var session = await pool.RentAsync(ct);

        // 旧布局允许多个所有者指向同一物理文件。共享源必须复制而非移动，
        // 否则第一条记录搬走文件后，后续所有者只会得到不存在的目标路径。
        var allPaths = await session.QueryAsync<FilePathProjection>(
            FormattableStringFactory.Create("SELECT Id AS Id, OwnerId AS OwnerId, Path AS Path, PhysicalPath AS PhysicalPath, IsDirectory AS IsDirectory FROM FileItems"));
        var sharedSourcePaths = allPaths
            .Where(f => !string.IsNullOrWhiteSpace(f.PhysicalPath))
            .GroupBy(f => Path.GetFullPath(f.PhysicalPath!), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(f => f.OwnerId).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var rows = await session.QueryAsync<FilePathProjection>(
                FormattableStringFactory.Create(
                    "SELECT Id AS Id, OwnerId AS OwnerId, Path AS Path, PhysicalPath AS PhysicalPath, IsDirectory AS IsDirectory "
                    + "FROM FileItems ORDER BY Id LIMIT {0}, {1}",
                    offset, PageSize));

            if (rows.Count == 0)
            {
                break;
            }

            var updates = new List<(string Id, string NewPath)>();

            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.Path))
                {
                    skipped++;
                    continue;
                }

                string desiredPath;
                try
                {
                    var userRoot = PathHelper.ResolveUserRoot(configuredRoot, row.OwnerId);
                    desiredPath = PathHelper.CombineUnderUserRoot(userRoot, row.Path);
                }
                catch (Exception ex)
                {
                    skipped++;
                    logger.LogWarning(ex, "存储迁移跳过非法路径: FileId={FileId}, Path={Path}", row.Id, row.Path);
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(row.PhysicalPath)
                    && string.Equals(Path.GetFullPath(row.PhysicalPath), desiredPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    var parent = System.IO.Path.GetDirectoryName(desiredPath);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }

                    if (row.IsDirectory)
                    {
                        Directory.CreateDirectory(desiredPath);
                    }
                    else if (!string.IsNullOrWhiteSpace(row.PhysicalPath) && File.Exists(row.PhysicalPath))
                    {
                        if (File.Exists(desiredPath))
                        {
                            // 同用户已有同名物理文件：保留现状，避免覆盖
                            skipped++;
                            logger.LogWarning(
                                "存储迁移目标已存在，保留原路径: FileId={FileId}, From={From}, To={To}",
                                row.Id, row.PhysicalPath, desiredPath);
                            continue;
                        }

                        if (sharedSourcePaths.Contains(Path.GetFullPath(row.PhysicalPath)))
                        {
                            File.Copy(row.PhysicalPath, desiredPath);
                        }
                        else
                        {
                            File.Move(row.PhysicalPath, desiredPath);
                        }
                    }
                    else if (!row.IsDirectory)
                    {
                        skipped++;
                        logger.LogWarning("存储迁移源文件不存在，保留数据库路径: FileId={FileId}, From={From}", row.Id, row.PhysicalPath);
                        continue;
                    }

                    updates.Add((row.Id, desiredPath));
                    migrated++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    logger.LogWarning(ex,
                        "存储迁移单条失败: FileId={FileId}, From={From}, To={To}",
                        row.Id, row.PhysicalPath, desiredPath);
                }
            }

            if (updates.Count > 0)
            {
                await session.WithTransaction(async _ =>
                {
                    foreach (var (id, newPath) in updates)
                    {
                        await session.ExecuteAsync(FormattableStringFactory.Create(
                            "UPDATE FileItems SET PhysicalPath = {0} WHERE Id = {1}", newPath, id));
                    }
                }, null, ct);
            }

            if (rows.Count < PageSize)
            {
                break;
            }

            offset += PageSize;
        }

        try
        {
            var markerDir = System.IO.Path.GetDirectoryName(markerPath);
            if (!string.IsNullOrEmpty(markerDir))
            {
                Directory.CreateDirectory(markerDir);
            }
            await File.WriteAllTextAsync(markerPath,
                $"migrated={migrated}; skipped={skipped}; completedAt={DateTime.UtcNow:O}", ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "写入存储迁移标记失败，下次启动会重试（迁移本身幂等）");
        }

        logger.LogInformation(
            "存储布局迁移完成: 迁移={Migrated}, 跳过={Skipped}, 根={Root}", migrated, skipped, configuredRoot);
        return migrated;
    }

    private static string GetMarkerPath() =>
        System.IO.Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "storage-layout-v2.done");
}

/// <summary>迁移用的文件路径投影（PalORM 需要 [Projection] 注册行工厂）</summary>
[Projection]
public partial class FilePathProjection
{
    public string Id { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string? PhysicalPath { get; set; }
    public bool IsDirectory { get; set; }
}
