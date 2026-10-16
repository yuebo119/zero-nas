using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Benchmarks;

/// <summary>
/// 写路径微基准：每轮迭代从模板库恢复全新工作库，写操作互不污染、迭代间起点一致。
/// </summary>
[MemoryDiagnoser]
public class WriteBenchmarks
{
    private const string UserId = "bench-user-0050";
    private const string FolderId = "bench-folder-050-02-03";
    private const string ExistingSettingKey = "bench.storage.key001";

    private int _counter;
    private ISqlSugarClient _db = null!;
    private DataSessionPool<PalSqliteProvider> _pool = null!;
    private UserRepository _userRepo = null!;
    private FileRepository _fileRepo = null!;
    private AuditRepository _auditRepo = null!;
    private SettingsRepository _settingsRepo = null!;

    [IterationSetup]
    public async Task Setup()
    {
        var workDb = BenchmarkPaths.WorkDb("write");
        BenchmarkDb.CopyFresh(workDb);
        _db = BenchmarkDb.Create(workDb);
        _pool = BenchmarkDb.CreatePool(workDb);
        // 预热池：PalORM 连接初始化含一次性 PRAGMA optimize（在本基准库上即一次
        // ANALYZE，实测约 15ms）。写基准每迭代新建池，不预热会被 BDN 摊进
        // 当轮前几次调用，把冷启动成本误记成每操作写成本（探针八实证：
        // 热池 UPDATE 19.8μs/INSERT 41.3μs，冷池摊销后读数 3.2ms）。
        await using (var warm = await _pool.RentAsync())
        {
            await warm.CountAsync<FileItem>(FormattableStringFactory.Create("1 = 1", Array.Empty<object?>()));
        }
        _userRepo = new UserRepository(_pool, new MemoryCache(new MemoryCacheOptions()));
        _fileRepo = new FileRepository(_pool);
        _auditRepo = new AuditRepository(_pool);
        _settingsRepo = new SettingsRepository(_pool, NullLogger<SettingsRepository>.Instance);
    }

    [IterationCleanup]
    public void Cleanup()
    {
        (_db as IDisposable)?.Dispose();
        (_pool as IAsyncDisposable)?.DisposeAsync();
        // 连接池（Pooling=True）在 Dispose 后仍持锁，清池后带重试删除；
        // 删不掉不抛出（下一轮 IterationSetup 的 CopyFresh 会再删），避免整个基准被判失败
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var workDb = BenchmarkPaths.WorkDb("write");
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                foreach (var suffix in new[] { "", "-wal", "-shm" })
                {
                    var path = workDb + suffix;
                    if (File.Exists(path)) File.Delete(path);
                }
                return;
            }
            catch (IOException)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Thread.Sleep(200);
            }
        }
        Console.WriteLine("警告: 写基准工作库清理失败，不影响下一轮迭代（CopyFresh 会重建）");
    }

    /// <summary>
    /// Storageable upsert 更新路径（WhereColumns(Key) 命中存量行）
    /// </summary>
    [Benchmark]
    public async Task Settings_UpsertUpdate()
    {
        await _settingsRepo.UpsertSettingAsync(new SystemSetting
        {
            Key = ExistingSettingKey,
            Value = "{\"value\":999}",
            Category = "storage"
        });
    }

    /// <summary>
    /// Storageable upsert 插入路径（Key 不存在，走 insert 分支）
    /// </summary>
    [Benchmark]
    public async Task Settings_UpsertInsert()
    {
        var n = Interlocked.Increment(ref _counter);
        await _settingsRepo.UpsertSettingAsync(new SystemSetting
        {
            Key = $"bench.write.key{n:D6}",
            Value = "{\"value\":1}",
            Category = "storage"
        });
    }

    /// <summary>
    /// 批量插入 100 行文件（仓储 CreateManyAsync 路径）
    /// </summary>
    [Benchmark]
    public async Task<int> File_CreateMany100()
    {
        var n = Interlocked.Increment(ref _counter);
        var items = Enumerable.Range(0, 100).Select(f => new FileItem
        {
            Id = $"bench-write-file-{n:D6}-{f:D3}",
            Name = $"write-file-{f:D3}.bin",
            Path = $"/folder-02/sub-03/write-file-{f:D3}.bin",
            PhysicalPath = $"/storage/bench/write-{n:D6}-{f:D3}",
            Size = 2048,
            MimeType = "application/octet-stream",
            Extension = ".bin",
            IsDirectory = false,
            ParentId = FolderId,
            OwnerId = UserId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        }).ToList();
        return (await _fileRepo.CreateManyAsync(items)).Count();
    }

    /// <summary>
    /// 单字段部分更新（UserRepository.UpdateStorageUsedAsync，SetColumns 路径）
    /// </summary>
    [Benchmark]
    public async Task User_UpdateStorageUsed()
    {
        var n = Interlocked.Increment(ref _counter);
        await _userRepo.UpdateStorageUsedAsync(UserId, 1073741824L + n);
    }

    /// <summary>
    /// 单行插入审计日志（仓储 AddAsync 路径）
    /// </summary>
    [Benchmark]
    public async Task<string> Audit_AddSingle()
    {
        var n = Interlocked.Increment(ref _counter);
        return await _auditRepo.AddAsync(new AuditLog
        {
            Id = $"bench-write-audit-{n:D6}",
            UserId = UserId,
            Action = "update",
            EntityType = "file",
            EntityId = DeepFileId,
            Details = "{\"bench\":true}",
            IpAddress = "10.0.0.1",
            UserAgent = "nexus-bench/1.0",
            CreatedAt = DateTime.UtcNow
        });
    }

    private const string DeepFileId = "bench-file-050-02-03-04";
}
