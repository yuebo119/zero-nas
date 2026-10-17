namespace Nexus.Core.Data;

/// <summary>
/// SQLite PRAGMA 统一初始化入口（单一事实源）。
/// nexus.db（PalORM 会话、备份作业）与 hangfire.db（Hangfire 连接工厂）共用同一组设置，
/// 执行器由调用方按各自连接类型提供（PalORM 会话、sqlite-net 连接、ADO.NET 命令）。
/// </summary>
public static class SqlitePragmaInitializer
{
    /// <summary>busy_timeout（毫秒）。SQLite 单写入者模型下等待写锁的上限。</summary>
    public const int BusyTimeoutMs = 5000;

    /// <summary>cache_size（KB，负值表示 KiB）。每连接页缓存 64MB。</summary>
    public const int CacheSizeKb = -65536;

    /// <summary>mmap_size（字节）。内存映射读上限 256MB，减少 read 系统调用。</summary>
    public const long MmapSizeBytes = 268435456;

    /// <summary>
    /// 应用全部 PRAGMA。journal_mode=WAL 写入文件头（持久化），
    /// busy_timeout / synchronous / cache_size / temp_store / mmap_size / foreign_keys
    /// 均为连接级设置，每次新建连接都要执行。
    /// </summary>
    public static void Apply(Action<string> executeSql)
    {
        executeSql($"PRAGMA busy_timeout={BusyTimeoutMs};");
        executeSql("PRAGMA journal_mode=WAL;");
        executeSql("PRAGMA synchronous=NORMAL;");
        executeSql($"PRAGMA cache_size={CacheSizeKb};");
        executeSql("PRAGMA temp_store=MEMORY;");
        executeSql($"PRAGMA mmap_size={MmapSizeBytes};");
        executeSql("PRAGMA foreign_keys=ON;");
    }
}
