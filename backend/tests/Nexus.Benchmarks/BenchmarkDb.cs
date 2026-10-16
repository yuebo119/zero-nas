using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;
using System.Runtime.CompilerServices;

namespace Nexus.Benchmarks;

/// <summary>
/// 基准库客户端工厂与路径约定。
/// PalORM 迁移收尾：schema 由 DbInitializerPalorm（MigrateAsync + 缺列补齐 + 索引）
/// 负责，SQLite PRAGMA 对齐生产代码（DatabaseMigrationExtensions.ApplySqlitePragmasPalorm）。
/// </summary>
public static class BenchmarkDb
{
    /// <summary>
    /// 确定性种子随机数种子：同一种子文件保证三次基准运行（R1/R2/R3）数据完全一致
    /// </summary>
    public const int SeedRandomValue = 20261015;

    public static string ConnectionStringFor(string dbPath) =>
        $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True";

    /// <summary>
    /// 创建指向基准库的 PalORM 会话池（含 PRAGMA、建表与种子）。
    /// 生产路径与基准路径同用 DbInitializerPalorm，保证 schema 一致。
    /// </summary>
    public static async Task<DataSessionPool<PalSqliteProvider>> CreateAsync(string dbPath)
    {
        var pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = ConnectionStringFor(dbPath) }, maxIdleSize: 4);
        await using var session = await pool.RentAsync();
        ApplySqlitePragmas(session);
        await DbInitializerPalorm.InitializeAsync(session);
        return pool;
    }

    /// <summary>
    /// 对已存在的库套用 PRAGMA（不建表），供基准迭代 Setup 复用
    /// </summary>
    public static async Task ApplyPragmasAsync(string dbPath)
    {
        var pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = ConnectionStringFor(dbPath) }, maxIdleSize: 1);
        var session = await pool.RentAsync();
        try
        {
            ApplySqlitePragmas(session);
        }
        finally
        {
            await session.DisposeAsync();
            if (pool is IAsyncDisposable disposable) await disposable.DisposeAsync();
        }
    }

    /// <summary>
    /// PalORM 会话池（表已由模板库或 CreateAsync 建好）
    /// </summary>
    public static DataSessionPool<PalSqliteProvider> CreatePool(string dbPath) =>
        DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = ConnectionStringFor(dbPath) }, maxIdleSize: 4);

    private static void ApplySqlitePragmas(DataSession<PalSqliteProvider> db)
    {
        foreach (var pragma in new[]
        {
            "PRAGMA busy_timeout=5000;",
            "PRAGMA journal_mode=WAL;",
            "PRAGMA synchronous=NORMAL;",
            "PRAGMA cache_size=-65536;",
            "PRAGMA temp_store=MEMORY;",
            "PRAGMA mmap_size=268435456;",
            "PRAGMA foreign_keys=ON;"
        })
        {
            db.ExecuteAsync(FormattableStringFactory.Create(pragma, Array.Empty<object?>()))
                .GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// 把模板库完整拷贝为工作库（含 WAL/SHM 清理），保证写基准每轮迭代起点一致
    /// </summary>
    public static void CopyFresh(string workDbPath)
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = workDbPath + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
        File.Copy(BenchmarkPaths.TemplateDb, workDbPath);
    }
}

/// <summary>
/// 基准库文件路径：默认放系统临时目录，避免大文件进入仓库（*.db 已被 .gitignore 覆盖）
/// </summary>
public static class BenchmarkPaths
{
    public static string Directory => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "nexus-bench");

    public static string TemplateDb => System.IO.Path.Combine(Directory, "nexus-bench-template.db");

    public static string WorkDb(string tag) => System.IO.Path.Combine(Directory, $"nexus-bench-work-{tag}.db");
}
