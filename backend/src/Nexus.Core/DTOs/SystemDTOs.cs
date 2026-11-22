namespace Nexus.Core.DTOs;

/// <summary>
/// 系统状态响应（符合设计文档规范）
/// </summary>
public record SystemStatusResponse(
    /// <summary>
    /// 系统版本
    /// </summary>
    string Version,
    
    /// <summary>
    /// 系统运行时间（秒）
    /// </summary>
    long Uptime,
    
    /// <summary>
    /// 整体健康状态：healthy, warning, error
    /// </summary>
    string Status,
    
    /// <summary>
    /// 系统组件状态
    /// </summary>
    SystemComponents Components,
    
    /// <summary>
    /// 系统资源使用情况
    /// </summary>
    SystemResources Resources,
    
    /// <summary>
    /// 操作系统信息
    /// </summary>
    string OsInfo
);

/// <summary>
/// 系统组件状态
/// </summary>
public record SystemComponents(
    /// <summary>
    /// 数据库状态：connected, disconnected
    /// </summary>
    string Database,
    
    /// <summary>
    /// 存储状态：available, unavailable
    /// </summary>
    string Storage,
    
    /// <summary>
    /// AI 服务状态：running, stopped
    /// </summary>
    string AiService
);

/// <summary>
/// 系统资源使用情况
/// </summary>
public record SystemResources(
    /// <summary>
    /// CPU 信息
    /// </summary>
    CpuInfo Cpu,
    
    /// <summary>
    /// 内存信息
    /// </summary>
    MemoryInfo Memory,
    
    /// <summary>
    /// 磁盘信息（主存储）
    /// </summary>
    DiskInfo Disk,
    
    /// <summary>
    /// 网络信息
    /// </summary>
    NetworkInfo Network
);

/// <summary>
/// CPU 信息
/// </summary>
public record CpuInfo(
    /// <summary>
    /// CPU 使用率（百分比）
    /// </summary>
    double UsagePercent,
    
    /// <summary>
    /// CPU 核心数
    /// </summary>
    int CoreCount,
    
    /// <summary>
    /// CPU 型号/描述
    /// </summary>
    string Model
);

/// <summary>
/// 内存信息
/// </summary>
public record MemoryInfo(
    /// <summary>
    /// 总内存（字节）
    /// </summary>
    long Total,
    
    /// <summary>
    /// 已用内存（字节）
    /// </summary>
    long Used,
    
    /// <summary>
    /// 可用内存（字节）
    /// </summary>
    long Available,
    
    /// <summary>
    /// 使用率（百分比）
    /// </summary>
    double UsagePercent
);

/// <summary>
/// 磁盘信息
/// </summary>
public record DiskInfo(
    /// <summary>
    /// 磁盘名称/挂载点
    /// </summary>
    string Name,
    
    /// <summary>
    /// 总容量（字节）
    /// </summary>
    long Total,
    
    /// <summary>
    /// 已用空间（字节）
    /// </summary>
    long Used,
    
    /// <summary>
    /// 可用空间（字节）
    /// </summary>
    long Available,
    
    /// <summary>
    /// 使用率（百分比）
    /// </summary>
    double UsagePercent,
    
    /// <summary>
    /// 文件系统类型
    /// </summary>
    string FileSystem
);

/// <summary>
/// 所有磁盘信息（用于详细查询）
/// </summary>
public record AllDisksInfo(
    /// <summary>
    /// 所有磁盘列表
    /// </summary>
    DiskInfo[] Disks
);

/// <summary>
/// 网络信息
/// </summary>
public record NetworkInfo(
    /// <summary>
    /// 发送字节数
    /// </summary>
    long BytesSent,
    
    /// <summary>
    /// 接收字节数
    /// </summary>
    long BytesReceived,
    
    /// <summary>
    /// 当前上传速度（字节/秒）
    /// </summary>
    long UploadSpeed,
    
    /// <summary>
    /// 当前下载速度（字节/秒）
    /// </summary>
    long DownloadSpeed
);

/// <summary>
/// 系统统计响应
/// </summary>
public record SystemStatsResponse(
    /// <summary>
    /// 用户统计
    /// </summary>
    UserStats Users,
    
    /// <summary>
    /// 文件统计
    /// </summary>
    FileStats Files,
    
    /// <summary>
    /// 存储统计
    /// </summary>
    StorageStats Storage,
    
    /// <summary>
    /// 最近活动
    /// </summary>
    RecentActivity[] RecentActivities
);

/// <summary>
/// 用户统计
/// </summary>
public record UserStats(
    /// <summary>
    /// 总用户数
    /// </summary>
    int Total,
    
    /// <summary>
    /// 活跃用户数（最近 24 小时）
    /// </summary>
    int Active,
    
    /// <summary>
    /// 管理员数量
    /// </summary>
    int Admins
);

/// <summary>
/// 文件统计
/// </summary>
public record FileStats(
    /// <summary>
    /// 总文件数
    /// </summary>
    int TotalFiles,
    
    /// <summary>
    /// 总文件夹数
    /// </summary>
    int TotalFolders,
    
    /// <summary>
    /// 图片数量
    /// </summary>
    int Images,
    
    /// <summary>
    /// 视频数量
    /// </summary>
    int Videos,
    
    /// <summary>
    /// 文档数量
    /// </summary>
    int Documents,
    
    /// <summary>
    /// 其他文件数量
    /// </summary>
    int Others
);

/// <summary>
/// 存储统计
/// </summary>
public record StorageStats(
    /// <summary>
    /// 总存储空间（字节）
    /// </summary>
    long TotalSpace,
    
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
    double UsagePercent
);

/// <summary>
/// 最近活动
/// </summary>
public record RecentActivity(
    /// <summary>
    /// 活动 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 活动类型
    /// </summary>
    string Type,
    
    /// <summary>
    /// 活动描述
    /// </summary>
    string Description,
    
    /// <summary>
    /// 用户名
    /// </summary>
    string Username,
    
    /// <summary>
    /// 活动时间
    /// </summary>
    DateTime Timestamp,

    /// <summary>
    /// 涉及的文件/文件夹名（供前端按语言重组描述文案）。
    /// Description 仍是中文整句，作为兜底保留。
    /// </summary>
    string? FileName = null
);

/// <summary>
/// 存储分布响应
/// </summary>
public record StorageDistributionResponse(
    /// <summary>
    /// 存储分类列表
    /// </summary>
    List<StorageCategory> Categories
);

/// <summary>
/// 存储分类
/// </summary>
public record StorageCategory(
    /// <summary>
    /// 类型标识：images, videos, documents, others
    /// </summary>
    string Type,
    
    /// <summary>
    /// 显示标签
    /// </summary>
    string Label,
    
    /// <summary>
    /// 占用大小（字节）
    /// </summary>
    long Size,
    
    /// <summary>
    /// 占用百分比
    /// </summary>
    double Percent
);
