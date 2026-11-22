using Nexus.Core.Configuration;

namespace Nexus.Core.Data;

/// <summary>
/// SQLite PRAGMA 统一初始化入口（单一事实源）。
/// nexus.db（PalORM 会话、备份作业）与 hangfire.db（Hangfire 连接工厂）共用同一组设置，
/// 执行器由调用方按各自连接类型提供（PalORM 会话、sqlite-net 连接、ADO.NET 命令）。
/// <para>
/// journal_mode 固定 WAL 不在此配置：切换日志模式需要数据库独占访问，
/// 运行时修改会失败或触发锁等待，属于启动期决策。
/// </para>
/// </summary>
public static class SqlitePragmaInitializer
{
    /// <summary>未提供配置时的默认 busy_timeout（毫秒），与 PragmaSettings 默认值一致。</summary>
    public const int DefaultBusyTimeoutMs = 5000;

    /// <summary>
    /// 应用全部 PRAGMA。journal_mode=WAL 写入文件头（持久化），
    /// busy_timeout / synchronous / cache_size / temp_store / mmap_size / foreign_keys
    /// 均为连接级设置，每次新建连接都要执行。
    /// </summary>
    /// <param name="executeSql">SQL 执行器，按调用方连接类型提供</param>
    /// <param name="settings">优化配置，null 时用默认值</param>
    public static void Apply(Action<string> executeSql, PragmaSettings? settings = null)
    {
        var s = settings ?? new PragmaSettings();

        executeSql($"PRAGMA busy_timeout={s.BusyTimeoutMs};");
        executeSql("PRAGMA journal_mode=WAL;");
        executeSql($"PRAGMA synchronous={s.Synchronous};");
        executeSql($"PRAGMA cache_size={s.CacheSizeKb};");
        executeSql($"PRAGMA temp_store={s.TempStore};");
        executeSql($"PRAGMA mmap_size={s.MmapSizeBytes};");
        executeSql($"PRAGMA foreign_keys={(s.ForeignKeys ? "ON" : "OFF")};");
    }

    /// <summary>
    /// 构造 PalORM <c>DbOptions.SessionSetupSql</c> 用的每会话 PRAGMA 文本。
    /// 连接级设置只在启动时对一个会话执行等于没有生效：池里其它物理连接仍是
    /// Provider 默认值。本方法把同一组配置交给 PalORM 在每次会话首次激活时执行。
    /// journal_mode 刻意不包含：WAL 是文件头持久化设置，切换需独占访问，由启动期与
    /// Provider 默认值负责。
    /// </summary>
    public static string BuildSessionSetupSql(PragmaSettings? settings = null)
    {
        var s = settings ?? new PragmaSettings();

        return string.Join("; ",
            $"PRAGMA busy_timeout={s.BusyTimeoutMs}",
            $"PRAGMA synchronous={s.Synchronous}",
            $"PRAGMA cache_size={s.CacheSizeKb}",
            $"PRAGMA temp_store={s.TempStore}",
            $"PRAGMA mmap_size={s.MmapSizeBytes}",
            $"PRAGMA foreign_keys={(s.ForeignKeys ? "ON" : "OFF")}") + ";";
    }
}
