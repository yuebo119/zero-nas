namespace Nexus.Core.Configuration;

/// <summary>
/// SQLite PRAGMA 优化配置。默认值与历史硬编码值一致，
/// 可在系统设置中调整，保存于数据目录 database.json，启动时应用。
/// 除 journal_mode 外均可运行时配置；journal_mode 固定 WAL
/// （切换需要数据库独占访问，不开放运行时修改）。
/// </summary>
public sealed class PragmaSettings
{
    /// <summary>busy_timeout（毫秒）。写锁等待上限，0 表示立即返回 BUSY。</summary>
    public int BusyTimeoutMs { get; set; } = 5000;

    /// <summary>cache_size（KB，负值表示 KiB）。每连接页缓存大小，默认 64MB。</summary>
    public int CacheSizeKb { get; set; } = -65536;

    /// <summary>mmap_size（字节）。内存映射读上限，默认 256MB，0 关闭。</summary>
    public long MmapSizeBytes { get; set; } = 268435456;

    /// <summary>synchronous：OFF / NORMAL / FULL / EXTRA。WAL 模式下 NORMAL 是推荐值。</summary>
    public string Synchronous { get; set; } = "NORMAL";

    /// <summary>temp_store：DEFAULT / FILE / MEMORY。</summary>
    public string TempStore { get; set; } = "MEMORY";

    /// <summary>foreign_keys：是否启用外键约束。</summary>
    public bool ForeignKeys { get; set; } = true;
}

/// <summary>
/// 数据库运行时配置：两个 SQLite 库（nexus.db 与 hangfire.db）的连接串
/// 与 PRAGMA 优化项。持久化于数据目录 database.json。
/// 连接串解析优先级：环境变量 &gt; database.json &gt; appsettings.json；
/// PRAGMA 优化项只认 database.json（无环境变量通道）。
/// </summary>
public sealed class DatabaseOptions
{
    /// <summary>nexus.db 连接串（应用主库）。</summary>
    public string? NexusConnectionString { get; set; }

    /// <summary>hangfire.db 连接串（后台作业队列）。</summary>
    public string? HangfireConnectionString { get; set; }

    /// <summary>PRAGMA 优化配置。</summary>
    public PragmaSettings Pragmas { get; set; } = new();
}
