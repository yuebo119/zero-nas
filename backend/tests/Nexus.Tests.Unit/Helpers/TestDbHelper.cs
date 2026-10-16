using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// 测试数据库辅助类（PalORM）
/// 使用临时文件 SQLite 创建测试数据库（:memory: 无法跨会话共享，
/// 池化场景用文件库）。schema 由 DbInitializerPalorm 建表 + 种子。
/// </summary>
public static class TestDbHelper
{
    private static readonly List<string> CreatedFiles = [];
    private static readonly object Gate = new();

    static TestDbHelper()
    {
        // 临时文件库在进程退出时统一清理（原 :memory: 实现无文件残留）
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            lock (Gate)
            {
                foreach (var f in CreatedFiles)
                {
                    foreach (var suffix in new[] { "", "-wal", "-shm" })
                    {
                        try { File.Delete(f + suffix); } catch { /* 忽略 */ }
                    }
                }
            }
        };
    }

    /// <summary>
    /// 创建指向新建临时文件库的 PalORM 会话池（含建表与种子）
    /// </summary>
    public static DataSessionPool<PalSqliteProvider> CreateMemoryDb()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"nexus_unit_{Guid.NewGuid():N}.db");
        lock (Gate) { CreatedFiles.Add(dbFile); }
        var pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);

        var session = pool.RentAsync().GetAwaiter().GetResult();
        try
        {
            DbInitializerPalorm.InitializeAsync(session).GetAwaiter().GetResult();
        }
        finally
        {
            session.DisposeAsync().GetAwaiter().GetResult();
        }
        return pool;
    }
}
