using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using System.Runtime.CompilerServices;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Benchmarks;

/// <summary>
/// 确定性基准种子数据生成。所有 Id 与时间戳由固定随机种子推导，
/// 保证 R1（net10+SqlSugar）/R2（net11+SqlSugar）/R3（net11+PalORM）三次运行数据完全一致。
/// PalORM 迁移收尾：schema 与灌数据均走 DbInitializerPalorm + BulkInsertAsync，
/// 与生产初始化同路径（enum 经 EnumStoredAsIntConverter 存整数，索引集 53 个，
/// 已与旧 SqlSugar 模板库逐一比对一致）。
/// </summary>
public static class SeedData
{
    private const string BenchPassword = "bench-pass-123";
    private static readonly DateTime BaseTime = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly string[] AuditActions =
        ["login", "logout", "upload", "download", "delete", "create", "update", "share"];

    private static readonly string[] AuditEntityTypes =
        ["user", "file", "folder", "share", "system"];

    public static async Task RunAsync(string dbPath)
    {
        var dir = Path.GetDirectoryName(dbPath)!;
        Directory.CreateDirectory(dir);
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = dbPath + suffix;
            if (File.Exists(path)) File.Delete(path);
        }

        var pool = await BenchmarkDb.CreateAsync(dbPath);
        await using var session = await pool.RentAsync();
        var startedAt = DateTime.UtcNow;

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(BenchPassword);
        var users = BuildUsers(passwordHash);
        var quotas = users.Select(u => new UserQuota
        {
            Id = $"bench-quota-{u.Id}",
            UserId = u.Id,
            StorageLimit = u.StorageQuota,
            SingleFileLimit = 2147483648,
            CreatedAt = BaseTime,
            UpdatedAt = BaseTime
        }).ToList();

        var (folders, files) = BuildFolderTrees(users);
        var media = BuildMediaMetadata(files);
        var settings = BuildSettings();
        var audits = BuildAuditLogs(users, files);
        var shares = BuildShareLinks(users, files);
        var downloads = BuildDownloadTasks(users);
        var loadUser = BuildLoadUser(passwordHash, out var loadFolders, out var loadFiles, out var loadMedia);

        users.Add(loadUser);
        quotas.Add(new UserQuota
        {
            Id = $"bench-quota-{loadUser.Id}",
            UserId = loadUser.Id,
            StorageLimit = -1,
            SingleFileLimit = -1,
            UnlimitedStorage = true,
            CreatedAt = BaseTime,
            UpdatedAt = BaseTime
        });
        folders.AddRange(loadFolders);
        files.AddRange(loadFiles);
        media.AddRange(loadMedia);

        await session.BulkInsertAsync(users, 500, CancellationToken.None);
        await session.BulkInsertAsync(quotas, 500, CancellationToken.None);
        await session.BulkInsertAsync(folders, 500, CancellationToken.None);
        await session.BulkInsertAsync(files, 500, CancellationToken.None);
        await session.BulkInsertAsync(media, 500, CancellationToken.None);
        await session.BulkInsertAsync(settings, 500, CancellationToken.None);
        await session.BulkInsertAsync(audits, 500, CancellationToken.None);
        await session.BulkInsertAsync(shares, 500, CancellationToken.None);
        await session.BulkInsertAsync(downloads, 500, CancellationToken.None);

        var counts = new (string Table, int Count)[]
        {
            ("Users", users.Count),
            ("FileItems", files.Count + folders.Count),
            ("MediaMetadata", media.Count),
            ("AuditLogs", audits.Count),
            ("ShareLinks", shares.Count),
            ("DownloadTasks", downloads.Count),
            ("SystemSettings", settings.Count)
        };

        // 灌数后 ANALYZE：生成 sqlite_stat1 查询规划统计，与旧 SqlSugar 种子库行为对齐
        // （旧库种子过程触发 optimize/ANALYZE，缺它查询规划器退化为默认启发式，基准读数失真）
        await session.ExecuteAsync(FormattableStringFactory.Create("ANALYZE;", Array.Empty<object?>()));

        // WAL 检查点回主库，再释放连接；连接池（Pooling=True）会延迟释放文件句柄，清池后带重试删除
        await session.ExecuteAsync(FormattableStringFactory.Create("PRAGMA wal_checkpoint(TRUNCATE);", Array.Empty<object?>()));
        await session.DisposeAsync();
        if (pool is IAsyncDisposable poolDisposable) await poolDisposable.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var cleaned = false;
        for (var attempt = 0; attempt < 10 && !cleaned; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            try
            {
                foreach (var suffix in new[] { "-wal", "-shm" })
                {
                    var path = dbPath + suffix;
                    if (File.Exists(path)) File.Delete(path);
                }
                cleaned = true;
            }
            catch (IOException)
            {
                Thread.Sleep(200);
            }
        }
        if (!cleaned)
        {
            Console.WriteLine("警告: WAL/SHM 附属文件未能删除（句柄仍被占用）。模板库已检查点为 0 字节 WAL，拷贝流程不受影响。");
        }

        Console.WriteLine($"基准库已生成: {dbPath}");
        Console.WriteLine($"耗时: {(DateTime.UtcNow - startedAt).TotalSeconds:F1}s");
        foreach (var (table, count) in counts)
        {
            Console.WriteLine($"  {table}: {count}");
        }
        await Task.CompletedTask;
    }

    private static List<User> BuildUsers(string passwordHash)
    {
        var rng = new Random(BenchmarkDb.SeedRandomValue);
        var users = new List<User>(2000);
        for (var i = 0; i < 2000; i++)
        {
            users.Add(new User
            {
                Id = $"bench-user-{i:D4}",
                Username = $"benchuser{i:D4}",
                Email = $"benchuser{i:D4}@bench.local",
                PasswordHash = passwordHash,
                Role = (UserRole)(i % 4),
                StorageQuota = 107374182400,
                StorageUsed = rng.NextInt64(0, 1073741824),
                IsActive = i % 10 != 0,
                LastLoginAt = i % 3 == 0 ? BaseTime.AddDays(i % 30) : null,
                CreatedAt = BaseTime.AddDays(-(i % 60)),
                UpdatedAt = BaseTime.AddDays(-(i % 30))
            });
        }
        return users;
    }

    /// <summary>
    /// 负载测试专用账号：拥有 500 个文件（其中 50 个照片），登录后文件/搜索/媒体场景均有真实数据
    /// </summary>
    private static User BuildLoadUser(string passwordHash, out List<FileItem> folders, out List<FileItem> files, out List<MediaMetadata> media)
    {
        folders = new List<FileItem>();
        files = new List<FileItem>();
        media = new List<MediaMetadata>();
        var userId = "bench-user-load";

        for (var t = 0; t < 20; t++)
        {
            var folderId = $"bench-load-folder-{t:D2}";
            folders.Add(new FileItem
            {
                Id = folderId,
                Name = $"load-folder-{t:D2}",
                Path = $"/load-folder-{t:D2}",
                PhysicalPath = $"/storage/bench/{folderId}",
                IsDirectory = true,
                ParentId = null,
                OwnerId = userId,
                CreatedAt = BaseTime,
                UpdatedAt = BaseTime
            });

            for (var f = 0; f < 25; f++)
            {
                var fileId = $"bench-load-file-{t:D2}-{f:D2}";
                var isPhoto = f < 3;
                files.Add(new FileItem
                {
                    Id = fileId,
                    Name = $"load-file-{f:D2}{(isPhoto ? ".jpg" : ".bin")}",
                    Path = $"/load-folder-{t:D2}/load-file-{f:D2}",
                    PhysicalPath = $"/storage/bench/{fileId}",
                    Size = 1024L * (f + 1),
                    MimeType = isPhoto ? "image/jpeg" : "application/octet-stream",
                    Extension = isPhoto ? ".jpg" : ".bin",
                    Hash = $"benchhash{t:D2}{f:D2}",
                    IsDirectory = false,
                    ParentId = folderId,
                    OwnerId = userId,
                    CreatedAt = BaseTime.AddMinutes(f),
                    UpdatedAt = BaseTime.AddMinutes(f)
                });

                if (isPhoto)
                {
                    media.Add(new MediaMetadata
                    {
                        Id = $"bench-load-media-{t:D2}-{f:D2}",
                        FileId = fileId,
                        Type = MediaType.Photo,
                        Width = 1920,
                        Height = 1080,
                        TakenAt = BaseTime.AddDays(-(t % 30)),
                        IsProcessed = true,
                        CreatedAt = BaseTime
                    });
                }
            }
        }

        return new User
        {
            Id = userId,
            Username = "benchload",
            Email = "benchload@bench.local",
            PasswordHash = passwordHash,
            Role = UserRole.User,
            StorageQuota = -1,
            IsActive = true,
            CreatedAt = BaseTime,
            UpdatedAt = BaseTime
        };
    }

    /// <summary>
    /// 前 100 个用户各拥有 5 个一级文件夹 × 4 个二级文件夹，二级文件夹各 5 个文件。
    /// 产出 2,000 文件夹 + 10,000 文件；其中 f=0 的文件为图片（前 50 个用户覆盖 1,000 张照片）。
    /// </summary>
    private static (List<FileItem> Folders, List<FileItem> Files) BuildFolderTrees(List<User> users)
    {
        var folders = new List<FileItem>(2000);
        var files = new List<FileItem>(10000);

        for (var u = 0; u < 100; u++)
        {
            var ownerId = users[u].Id;
            for (var t = 0; t < 5; t++)
            {
                var topId = $"bench-folder-{u:D3}-{t:D2}";
                folders.Add(new FileItem
                {
                    Id = topId,
                    Name = $"folder-{t:D2}",
                    Path = $"/folder-{t:D2}",
                    PhysicalPath = $"/storage/bench/{topId}",
                    IsDirectory = true,
                    ParentId = null,
                    OwnerId = ownerId,
                    CreatedAt = BaseTime,
                    UpdatedAt = BaseTime
                });

                for (var s = 0; s < 4; s++)
                {
                    var subId = $"{topId}-{s:D2}";
                    folders.Add(new FileItem
                    {
                        Id = subId,
                        Name = $"sub-{s:D2}",
                        Path = $"/folder-{t:D2}/sub-{s:D2}",
                        PhysicalPath = $"/storage/bench/{subId}",
                        IsDirectory = true,
                        ParentId = topId,
                        OwnerId = ownerId,
                        CreatedAt = BaseTime,
                        UpdatedAt = BaseTime
                    });

                    for (var f = 0; f < 5; f++)
                    {
                        var isPhoto = f == 0 && u < 50;
                        files.Add(new FileItem
                        {
                            Id = $"bench-file-{u:D3}-{t:D2}-{s:D2}-{f:D2}",
                            Name = $"file-{f:D2}{(isPhoto ? ".jpg" : ".bin")}",
                            Path = $"/folder-{t:D2}/sub-{s:D2}/file-{f:D2}",
                            PhysicalPath = $"/storage/bench/file-{u:D3}-{t:D2}-{s:D2}-{f:D2}",
                            Size = 1024L * (f + 1),
                            MimeType = isPhoto ? "image/jpeg" : "application/octet-stream",
                            Extension = isPhoto ? ".jpg" : ".bin",
                            Hash = $"benchhash{u:D3}{t:D2}{s:D2}{f:D2}",
                            IsDirectory = false,
                            ParentId = subId,
                            OwnerId = ownerId,
                            CreatedAt = BaseTime.AddMinutes(f),
                            UpdatedAt = BaseTime.AddMinutes(f)
                        });
                    }
                }
            }
        }
        return (folders, files);
    }

    private static List<MediaMetadata> BuildMediaMetadata(List<FileItem> files)
    {
        var media = new List<MediaMetadata>(1000);
        var photos = files.Where(f => f.MimeType == "image/jpeg").Take(1000).ToList();
        foreach (var file in photos)
        {
            media.Add(new MediaMetadata
            {
                Id = $"bench-media-{file.Id}",
                FileId = file.Id,
                Type = MediaType.Photo,
                Width = 1920,
                Height = 1080,
                TakenAt = BaseTime.AddDays(-media.Count % 30),
                IsProcessed = true,
                CreatedAt = BaseTime
            });
        }
        return media;
    }

    private static List<SystemSetting> BuildSettings()
    {
        var settings = new List<SystemSetting>(100);
        var categories = new[] { "general", "storage", "security", "notification" };
        for (var i = 0; i < 100; i++)
        {
            var category = categories[i % categories.Length];
            settings.Add(new SystemSetting
            {
                Id = $"bench-setting-{i:D4}",
                Key = $"bench.{category}.key{i:D3}",
                Value = $"{{\"value\":{i}}}",
                ValueType = "json",
                Description = $"基准设置 {i}",
                Category = category,
                CreatedAt = BaseTime,
                UpdatedAt = BaseTime
            });
        }
        return settings;
    }

    private static List<AuditLog> BuildAuditLogs(List<User> users, List<FileItem> files)
    {
        var rng = new Random(BenchmarkDb.SeedRandomValue + 1);
        var logs = new List<AuditLog>(20000);
        for (var i = 0; i < 20000; i++)
        {
            logs.Add(new AuditLog
            {
                Id = $"bench-audit-{i:D5}",
                UserId = users[rng.Next(users.Count)].Id,
                Action = AuditActions[rng.Next(AuditActions.Length)],
                EntityType = AuditEntityTypes[rng.Next(AuditEntityTypes.Length)],
                EntityId = files[rng.Next(files.Count)].Id,
                Details = "{\"bench\":true}",
                IpAddress = $"10.0.0.{rng.Next(1, 255)}",
                UserAgent = "nexus-bench/1.0",
                CreatedAt = BaseTime.AddSeconds(rng.Next(0, 30 * 86400))
            });
        }
        return logs;
    }

    private static List<ShareLink> BuildShareLinks(List<User> users, List<FileItem> files)
    {
        var rng = new Random(BenchmarkDb.SeedRandomValue + 2);
        var shares = new List<ShareLink>(500);
        for (var i = 0; i < 500; i++)
        {
            shares.Add(new ShareLink
            {
                Id = $"bench-share-{i:D4}",
                FileId = files[rng.Next(files.Count)].Id,
                Token = $"bench-token-{i:D5}",
                Password = i % 3 == 0 ? "1234" : null,
                ExpiresAt = BaseTime.AddDays(30),
                MaxDownloads = 100,
                AccessCount = rng.Next(0, 100),
                IsBatch = false,
                CreatedBy = users[rng.Next(users.Count)].Id,
                CreatedAt = BaseTime.AddDays(-(i % 30))
            });
        }
        return shares;
    }

    private static List<DownloadTask> BuildDownloadTasks(List<User> users)
    {
        var rng = new Random(BenchmarkDb.SeedRandomValue + 3);
        var tasks = new List<DownloadTask>(200);
        for (var i = 0; i < 200; i++)
        {
            var completed = i % 2 == 0;
            tasks.Add(new DownloadTask
            {
                Id = $"bench-download-{i:D4}",
                Name = $"bench-download-{i:D4}.bin",
                Url = "https://example.com/bench.bin",
                Type = DownloadType.Http,
                Status = completed ? DownloadStatus.Completed : DownloadStatus.Pending,
                TotalSize = 104857600,
                DownloadedSize = completed ? 104857600 : rng.NextInt64(0, 104857600),
                SavePath = "/storage/downloads",
                OwnerId = users[rng.Next(users.Count)].Id,
                CreatedAt = BaseTime.AddDays(-(i % 30)),
                CompletedAt = completed ? BaseTime.AddDays(-(i % 30) + 1) : null,
                UpdatedAt = BaseTime.AddDays(-(i % 30))
            });
        }
        return tasks;
    }
}
