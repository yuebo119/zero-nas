using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Benchmarks;

/// <summary>
/// 基准库客户端工厂与路径约定。
/// SqlSugarScope 配置与 SQLite PRAGMA 对齐生产代码
/// （Nexus.API/Program.cs 注册处与 DatabaseMigrationExtensions.ApplySqlitePragmas）。
/// PalORM 迁移过渡期：同时提供指向同一库的 DataSessionPool 工厂。
/// </summary>
public static class BenchmarkDb
{
    /// <summary>
    /// 确定性种子随机数种子：同一种子文件保证三次基准运行（R1/R2/R3）数据完全一致
    /// </summary>
    public const int SeedRandomValue = 20261015;

    public static string ConnectionStringFor(string dbPath) =>
        $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True";

    public static ISqlSugarClient Create(string dbPath)
    {
        var db = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = ConnectionStringFor(dbPath),
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        });
        ApplySqlitePragmas(db);
        return db;
    }

    /// <summary>
    /// PalORM 会话池（迁移过渡期，已迁移仓储用）
    /// </summary>
    public static DataSessionPool<PalSqliteProvider> CreatePool(string dbPath) =>
        DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = ConnectionStringFor(dbPath) }, maxIdleSize: 4);

    private static void ApplySqlitePragmas(ISqlSugarClient db)
    {
        db.Ado.ExecuteCommand("PRAGMA busy_timeout=5000;");
        db.Ado.ExecuteCommand("PRAGMA journal_mode=WAL;");
        db.Ado.ExecuteCommand("PRAGMA synchronous=NORMAL;");
        db.Ado.ExecuteCommand("PRAGMA cache_size=-65536;");
        db.Ado.ExecuteCommand("PRAGMA temp_store=MEMORY;");
        db.Ado.ExecuteCommand("PRAGMA mmap_size=268435456;");
        db.Ado.ExecuteCommand("PRAGMA foreign_keys=ON;");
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
