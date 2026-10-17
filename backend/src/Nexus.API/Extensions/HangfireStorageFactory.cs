using Hangfire.Storage.SQLite;
using Nexus.Core.Configuration;
using Nexus.Core.Data;
using SQLite;

namespace Nexus.API.Extensions;

/// <summary>
/// Hangfire SQLite 存储连接工厂。hangfire.db 是与 nexus.db 分开的独立文件，
/// 每个连接经 <see cref="SqlitePragmaInitializer"/> 统一初始化，
/// 与 nexus.db 的 PRAGMA 组完全一致。
/// </summary>
public static class HangfireStorageFactory
{
    /// <summary>
    /// 创建 Hangfire 存储连接工厂。连接串只需 Data Source 段；
    /// Cache / Pooling 等参数对 sqlite-net-pcl 无效（整串会被当成文件名），提取时丢弃。
    /// </summary>
    public static SQLiteDbConnectionFactory CreateConnectionFactory(
        string? connectionString, PragmaSettings? pragmas = null)
    {
        var databasePath = SqliteConnectionPaths.ExtractDatabasePath(connectionString);

        return new SQLiteDbConnectionFactory(() =>
        {
            var connection = new SQLiteConnection(
                databasePath,
                SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.NoMutex,
                storeDateTimeAsTicks: true)
            {
                BusyTimeout = TimeSpan.FromMilliseconds(pragmas?.BusyTimeoutMs
                    ?? SqlitePragmaInitializer.DefaultBusyTimeoutMs)
            };

            // busy_timeout 同时由 BusyTimeout 属性在 Open 时应用，此处经统一入口补齐其余六条。
            // 必须走 ExecuteScalar 而非 Execute：journal_mode 等 PRAGMA 会返回行，
            // sqlite-net 的 Execute（非查询路径）遇返回行会抛 "not an error"；
            // 不返回行的 PRAGMA 经 ExecuteScalar 得到 null，不抛异常。
            SqlitePragmaInitializer.Apply(sql => connection.ExecuteScalar<string>(sql), pragmas);

            return connection;
        });
    }
}
