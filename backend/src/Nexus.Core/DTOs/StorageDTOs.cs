namespace Nexus.Core.DTOs;

/// <summary>
/// 存储状态响应
/// 包含磁盘健康状态、容量、温度、读写速度等信息
/// </summary>
public record StorageStatusResponse(
    /// <summary>
    /// 磁盘信息列表
    /// </summary>
    DiskStatusInfo[] Disks,
    
    /// <summary>
    /// 总容量（字节）
    /// </summary>
    long TotalCapacity,
    
    /// <summary>
    /// 已用空间（字节）
    /// </summary>
    long UsedSpace,
    
    /// <summary>
    /// 可用空间（字节）
    /// </summary>
    long AvailableSpace,
    
    /// <summary>
    /// 使用率（百分比）
    /// </summary>
    double UsagePercent,
    
    /// <summary>
    /// 整体健康状态
    /// </summary>
    string HealthStatus,
    
    /// <summary>
    /// 实时读取速度（字节/秒）
    /// </summary>
    long ReadSpeed,
    
    /// <summary>
    /// 实时写入速度（字节/秒）
    /// </summary>
    long WriteSpeed
);

/// <summary>
/// 磁盘状态信息
/// </summary>
public record DiskStatusInfo(
    /// <summary>
    /// 磁盘名称/挂载点
    /// </summary>
    string Name,
    
    /// <summary>
    /// 磁盘型号
    /// </summary>
    string Model,
    
    /// <summary>
    /// 总容量（字节）
    /// </summary>
    long TotalCapacity,
    
    /// <summary>
    /// 已用空间（字节）
    /// </summary>
    long UsedSpace,
    
    /// <summary>
    /// 可用空间（字节）
    /// </summary>
    long AvailableSpace,
    
    /// <summary>
    /// 使用率（百分比）
    /// </summary>
    double UsagePercent,
    
    /// <summary>
    /// 文件系统类型
    /// </summary>
    string FileSystem,
    
    /// <summary>
    /// 健康状态: Healthy, Warning, Critical
    /// </summary>
    string HealthStatus,
    
    /// <summary>
    /// 磁盘温度（摄氏度），-1 表示无法获取
    /// </summary>
    int Temperature,
    
    /// <summary>
    /// 运行时间（小时），-1 表示无法获取
    /// </summary>
    long PowerOnHours
);

/// <summary>
/// 大文件信息
/// </summary>
public record LargeFileInfo(
    /// <summary>
    /// 文件 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string Name,
    
    /// <summary>
    /// 文件路径
    /// </summary>
    string Path,
    
    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    long Size,
    
    /// <summary>
    /// 文件类型
    /// </summary>
    string MimeType,
    
    /// <summary>
    /// 修改时间
    /// </summary>
    DateTime ModifiedAt,
    
    /// <summary>
    /// 所有者用户名
    /// </summary>
    string OwnerName
);

/// <summary>
/// 大文件列表响应
/// </summary>
public record LargeFilesResponse(
    /// <summary>
    /// 大文件列表
    /// </summary>
    LargeFileInfo[] Files,
    
    /// <summary>
    /// 总数量
    /// </summary>
    int TotalCount,
    
    /// <summary>
    /// 总大小（字节）
    /// </summary>
    long TotalSize
);

/// <summary>
/// 重复文件组
/// </summary>
public record DuplicateFileGroup(
    /// <summary>
    /// 文件哈希值
    /// </summary>
    string Hash,
    
    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    long FileSize,
    
    /// <summary>
    /// 重复文件列表
    /// </summary>
    DuplicateFileInfo[] Files,
    
    /// <summary>
    /// 可节省空间（字节）= FileSize * (Files.Length - 1)
    /// </summary>
    long SavableSpace
);

/// <summary>
/// 重复文件信息
/// </summary>
public record DuplicateFileInfo(
    /// <summary>
    /// 文件 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string Name,
    
    /// <summary>
    /// 文件路径
    /// </summary>
    string Path,
    
    /// <summary>
    /// 修改时间
    /// </summary>
    DateTime ModifiedAt,
    
    /// <summary>
    /// 所有者用户名
    /// </summary>
    string OwnerName
);

/// <summary>
/// 重复文件检测响应
/// </summary>
public record DuplicatesResponse(
    /// <summary>
    /// 重复文件组列表
    /// </summary>
    DuplicateFileGroup[] Groups,
    
    /// <summary>
    /// 重复文件组数量
    /// </summary>
    int GroupCount,
    
    /// <summary>
    /// 重复文件总数
    /// </summary>
    int TotalDuplicates,
    
    /// <summary>
    /// 可节省的总空间（字节）
    /// </summary>
    long TotalSavableSpace
);

/// <summary>
/// 临时文件信息
/// </summary>
public record TempFileInfo(
    /// <summary>
    /// 文件 ID（如果在数据库中）
    /// </summary>
    string? Id,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string Name,
    
    /// <summary>
    /// 文件路径
    /// </summary>
    string Path,
    
    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    long Size,
    
    /// <summary>
    /// 文件类型: temp, cache, log, thumbnail
    /// </summary>
    string FileType,
    
    /// <summary>
    /// 修改时间
    /// </summary>
    DateTime ModifiedAt
);

/// <summary>
/// 临时文件响应
/// </summary>
public record TempFilesResponse(
    /// <summary>
    /// 临时文件列表
    /// </summary>
    TempFileInfo[] Files,
    
    /// <summary>
    /// 总数量
    /// </summary>
    int TotalCount,
    
    /// <summary>
    /// 总大小（字节）
    /// </summary>
    long TotalSize,

    /// <summary>
    /// 是否因扫描预算（数量/耗时上限）被截断。
    /// 系统临时目录可能有数十万文件，全量扫描会让接口耗时数秒，
    /// 截断时返回已扫描到的部分并置 true，前端据此提示「结果不完整」。
    /// </summary>
    bool Truncated = false
);

/// <summary>
/// 清理请求
/// </summary>
public record CleanupRequest(
    /// <summary>
    /// 是否清理重复文件
    /// </summary>
    bool CleanDuplicates = false,
    
    /// <summary>
    /// 是否清理临时文件
    /// </summary>
    bool CleanTempFiles = false,
    
    /// <summary>
    /// 是否清理缓存文件
    /// </summary>
    bool CleanCacheFiles = false,
    
    /// <summary>
    /// 要删除的重复文件 ID 列表（保留每组中的第一个）
    /// </summary>
    string[]? DuplicateFileIds = null,
    
    /// <summary>
    /// 要删除的临时文件路径列表
    /// </summary>
    string[]? TempFilePaths = null
);

/// <summary>
/// 清理结果响应
/// </summary>
public record CleanupResponse(
    /// <summary>
    /// 是否成功
    /// </summary>
    bool Success,
    
    /// <summary>
    /// 清理的文件数量
    /// </summary>
    int CleanedFileCount,
    
    /// <summary>
    /// 释放的空间（字节）
    /// </summary>
    long FreedSpace,
    
    /// <summary>
    /// 清理详情
    /// </summary>
    CleanupDetail[] Details,
    
    /// <summary>
    /// 错误信息（如果有）
    /// </summary>
    string[]? Errors = null
);

/// <summary>
/// 清理详情
/// </summary>
public record CleanupDetail(
    /// <summary>
    /// 清理类型: duplicate, temp, cache
    /// </summary>
    string Type,
    
    /// <summary>
    /// 清理的文件数量
    /// </summary>
    int FileCount,
    
    /// <summary>
    /// 释放的空间（字节）
    /// </summary>
    long FreedSpace
);

/// <summary>
/// 冷热温度分桶（按 COALESCE(LastAccessAt, CreatedAt) 距今天数）
/// </summary>
public record TemperatureBucket(long FileCount, long TotalSize);

/// <summary>
/// 存储冷热分布报告
/// Hot: 30 天内访问；Warm: 30-90 天；Cold: 90 天以上
/// </summary>
public record StorageTemperatureResponse(
    TemperatureBucket Hot,
    TemperatureBucket Warm,
    TemperatureBucket Cold,
    long TotalSize);
