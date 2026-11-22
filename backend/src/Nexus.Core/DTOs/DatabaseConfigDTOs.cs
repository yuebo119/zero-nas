using Nexus.Core.Configuration;

namespace Nexus.Core.DTOs;

/// <summary>
/// 数据库配置响应：两个 SQLite 库的生效状态与 PRAGMA 优化配置。
/// </summary>
public record DatabaseConfigResponse(
    /// <summary>nexus.db（应用主库）状态</summary>
    DatabaseInstanceInfo Nexus,

    /// <summary>hangfire.db（后台作业队列）状态</summary>
    DatabaseInstanceInfo Hangfire,

    /// <summary>当前生效的 PRAGMA 优化配置</summary>
    PragmaSettings Pragmas,

    /// <summary>配置文件路径（数据目录 database.json），不存在时为 null</summary>
    string? ConfigFilePath,

    /// <summary>提示信息（如环境变量覆盖中）</summary>
    string? Message
);

/// <summary>
/// 单个数据库实例的生效状态。
/// </summary>
public record DatabaseInstanceInfo(
    /// <summary>生效连接串</summary>
    string ConnectionString,

    /// <summary>配置来源：environment / file / appsettings</summary>
    string Source,

    /// <summary>解析出的数据库文件路径</summary>
    string DatabasePath,

    /// <summary>数据库文件是否存在</summary>
    bool FileExists,

    /// <summary>文件大小（字节），不存在为 0</summary>
    long FileSizeBytes,

    /// <summary>实测日志模式（wal / delete 等），读取失败为 null</summary>
    string? JournalMode,

    /// <summary>是否正被环境变量覆盖（此时界面保存不生效，需移除环境变量）</summary>
    bool OverriddenByEnvironment
);

/// <summary>
/// 更新数据库配置请求。连接串传 null 表示不修改；
/// 传空字符串视为清除文件中的覆盖（回退 appsettings）。
/// </summary>
public record UpdateDatabaseConfigRequest(
    /// <summary>nexus.db 连接串，null 不修改</summary>
    string? NexusConnectionString = null,

    /// <summary>hangfire.db 连接串，null 不修改</summary>
    string? HangfireConnectionString = null,

    /// <summary>PRAGMA 优化配置，null 不修改</summary>
    PragmaSettings? Pragmas = null
);

/// <summary>
/// 更新数据库配置响应。
/// </summary>
public record UpdateDatabaseConfigResponse(
    /// <summary>更新后的完整配置状态</summary>
    DatabaseConfigResponse Config,

    /// <summary>是否需要重启服务端后生效（连接串变更恒为 true）</summary>
    bool RequiresRestart,

    /// <summary>补充说明</summary>
    string? Message
);

/// <summary>
/// 验证连接串请求。
/// </summary>
public record ValidateConnectionStringRequest(
    /// <summary>待验证的连接串</summary>
    string ConnectionString
);

/// <summary>
/// 验证连接串响应。
/// </summary>
public record ValidateConnectionStringResponse(
    /// <summary>连接串是否合法</summary>
    bool IsValid,

    /// <summary>解析出的数据库文件路径</summary>
    string? ResolvedPath,

    /// <summary>数据库文件是否已存在</summary>
    bool FileExists,

    /// <summary>错误信息（不合法时）</summary>
    string? ErrorMessage,

    /// <summary>警告信息（合法但有风险，如文件已存在）</summary>
    string? WarningMessage
);
