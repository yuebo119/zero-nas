using PalORM;

namespace Nexus.Core.DTOs;

/// <summary>
/// 备份计划 DTO
/// </summary>
public record BackupPlanDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string SourcePath { get; init; } = string.Empty;
    public string DestinationPath { get; init; } = string.Empty;
    public BackupType Type { get; init; }
    public BackupSchedule Schedule { get; init; } = new();
    public bool IsEnabled { get; init; }
    public int RetentionDays { get; init; }
    public int MaxVersions { get; init; }
    public DateTime? LastRunTime { get; init; }
    public DateTime? NextRunTime { get; init; }
    public BackupStatus LastStatus { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>归档是否压缩</summary>
    public bool CompressionEnabled { get; init; } = true;

    /// <summary>是否已设置加密口令（口令本身永不通过 API 返回）</summary>
    public bool HasEncryptionPassword { get; init; }
}

/// <summary>
/// 创建备份计划请求
/// </summary>
public record CreateBackupPlanRequest
{
    public string Name { get; init; } = string.Empty;
    public string SourcePath { get; init; } = string.Empty;
    public string DestinationPath { get; init; } = string.Empty;
    public BackupType Type { get; init; } = BackupType.Full;
    public BackupSchedule Schedule { get; init; } = new();
    public int RetentionDays { get; init; } = 30;
    public int MaxVersions { get; init; } = 10;

    /// <summary>归档是否压缩（默认 true）</summary>
    public bool CompressionEnabled { get; init; } = true;

    /// <summary>归档加密口令（null/空表示不加密）</summary>
    public string? EncryptionPassword { get; init; }
}

/// <summary>
/// 更新备份计划请求
/// </summary>
public record UpdateBackupPlanRequest
{
    public string? Name { get; init; }
    public string? SourcePath { get; init; }
    public string? DestinationPath { get; init; }
    public BackupType? Type { get; init; }
    public BackupSchedule? Schedule { get; init; }
    public bool? IsEnabled { get; init; }
    public int? RetentionDays { get; init; }
    public int? MaxVersions { get; init; }

    /// <summary>归档是否压缩（null 表示不修改）</summary>
    public bool? CompressionEnabled { get; init; }

    /// <summary>归档加密口令（null 不修改；空字符串表示清除加密）</summary>
    public string? EncryptionPassword { get; init; }
}

/// <summary>
/// 备份计划调度配置
/// </summary>
public record BackupSchedule
{
    public ScheduleFrequency Frequency { get; init; } = ScheduleFrequency.Daily;
    public int Hour { get; init; } = 2; // 默认凌晨2点
    public int Minute { get; init; } = 0;
    public DayOfWeek? DayOfWeek { get; init; } // 周备份时使用
    public int? DayOfMonth { get; init; } // 月备份时使用
}

/// <summary>
/// 备份历史记录 DTO
/// </summary>
public record BackupHistoryDto
{
    public string Id { get; init; } = string.Empty;
    public string PlanId { get; init; } = string.Empty;
    public string PlanName { get; init; } = string.Empty;
    public BackupType Type { get; init; }
    public BackupStatus Status { get; init; }
    public DateTime StartTime { get; init; }
    public DateTime? EndTime { get; init; }
    public long TotalSize { get; init; }
    public int FileCount { get; init; }
    public string? ErrorMessage { get; init; }
    public string BackupPath { get; init; } = string.Empty;
}

/// <summary>
/// 备份版本 DTO
/// 需求: 5.1, 5.2
/// </summary>
public record BackupVersionDto
{
    public string Id { get; init; } = string.Empty;
    public string PlanId { get; init; } = string.Empty;
    public int VersionNumber { get; init; }
    public DateTime CreatedAt { get; init; }
    public long Size { get; init; }
    public int FileCount { get; init; }
    public string Path { get; init; } = string.Empty;
    public bool IsIncremental { get; init; }
    
    /// <summary>
    /// 父版本 ID（增量备份时使用）
    /// </summary>
    public string? ParentVersionId { get; init; }
    
    /// <summary>
    /// 变更摘要
    /// </summary>
    public VersionChangesSummary ChangesSummary { get; init; } = new();
}

/// <summary>
/// 版本变更摘要
/// 需求: 5.2
/// </summary>
public record VersionChangesSummary
{
    /// <summary>
    /// 新增文件数
    /// </summary>
    public int AddedFiles { get; init; }
    
    /// <summary>
    /// 修改文件数
    /// </summary>
    public int ModifiedFiles { get; init; }
    
    /// <summary>
    /// 删除文件数
    /// </summary>
    public int DeletedFiles { get; init; }
}

/// <summary>
/// 版本比较结果 DTO
/// 需求: 5.5
/// </summary>
public record VersionComparisonDto
{
    /// <summary>
    /// 新增的文件列表
    /// </summary>
    public List<string> AddedFiles { get; init; } = [];
    
    /// <summary>
    /// 删除的文件列表
    /// </summary>
    public List<string> RemovedFiles { get; init; } = [];
    
    /// <summary>
    /// 修改的文件列表
    /// </summary>
    public List<string> ModifiedFiles { get; init; } = [];
    
    /// <summary>
    /// 新增文件总大小（字节）
    /// </summary>
    public long AddedSize { get; init; }
    
    /// <summary>
    /// 删除文件总大小（字节）
    /// </summary>
    public long RemovedSize { get; init; }
}

/// <summary>
/// 备份文件树节点 DTO
/// 需求: 5.1, 6.1
/// </summary>
public record BackupFileTreeDto
{
    /// <summary>
    /// 文件/目录名称
    /// </summary>
    public string Name { get; init; } = string.Empty;
    
    /// <summary>
    /// 完整路径
    /// </summary>
    public string Path { get; init; } = string.Empty;
    
    /// <summary>
    /// 节点类型（file/directory）
    /// </summary>
    public string Type { get; init; } = "file";
    
    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    public long Size { get; init; }
    
    /// <summary>
    /// 子节点（目录时有效）
    /// </summary>
    public List<BackupFileTreeDto>? Children { get; init; }
}

/// <summary>
/// 恢复请求
/// </summary>
public record RestoreRequest
{
    public string BackupId { get; init; } = string.Empty;
    public string? TargetPath { get; init; } // 为空则恢复到原位置
    public bool OverwriteExisting { get; init; } = false;
    public List<string>? SelectedFiles { get; init; } // 为空则恢复全部
}

/// <summary>
/// 恢复进度 DTO
/// </summary>
public record RestoreProgressDto
{
    public string TaskId { get; init; } = string.Empty;
    /// <summary>创建恢复任务的用户；管理员任务为空表示仅管理员可管理。</summary>
    public string? OwnerId { get; init; }
    public RestoreStatus Status { get; init; }
    public int TotalFiles { get; init; }
    public int ProcessedFiles { get; init; }
    public long TotalSize { get; init; }
    public long ProcessedSize { get; init; }
    public double Progress { get; init; }
    public string? CurrentFile { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// 备份统计 DTO
/// </summary>
public record BackupStatsDto
{
    public int TotalPlans { get; init; }
    public int ActivePlans { get; init; }
    public int TotalBackups { get; init; }
    public long TotalBackupSize { get; init; }
    public int SuccessfulBackups { get; init; }
    public int FailedBackups { get; init; }
    public DateTime? LastBackupTime { get; init; }
    public DateTime? NextScheduledBackup { get; init; }
}

/// <summary>
/// 备份类型
/// </summary>
public enum BackupType
{
    Full,       // 完整备份
    Incremental // 增量备份
}

/// <summary>
/// 备份状态
/// </summary>
public enum BackupStatus
{
    Pending,    // 等待中
    Running,    // 运行中
    Completed,  // 已完成
    Failed,     // 失败
    Cancelled   // 已取消
}

/// <summary>
/// 恢复状态
/// </summary>
public enum RestoreStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}

/// <summary>
/// 调度频率
/// </summary>
public enum ScheduleFrequency
{
    Hourly,  // 每小时
    Daily,   // 每天
    Weekly,  // 每周
    Monthly  // 每月
}

/// <summary>
/// 备份进度 DTO
/// 用于实时显示备份任务的执行进度
/// 需求: 3.1, 3.2, 3.3, 3.4
/// </summary>
public record BackupProgressDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划 ID
    /// </summary>
    public string PlanId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划名称
    /// </summary>
    public string PlanName { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份状态
    /// </summary>
    public BackupStatus Status { get; init; }
    
    /// <summary>
    /// 总文件数
    /// </summary>
    public int TotalFiles { get; init; }
    
    /// <summary>
    /// 已处理文件数
    /// </summary>
    public int ProcessedFiles { get; init; }
    
    /// <summary>
    /// 总大小（字节）
    /// </summary>
    public long TotalSize { get; init; }
    
    /// <summary>
    /// 已处理大小（字节）
    /// </summary>
    public long ProcessedSize { get; init; }
    
    /// <summary>
    /// 进度百分比（0-100）
    /// </summary>
    public double Progress { get; init; }
    
    /// <summary>
    /// 当前正在处理的文件名
    /// </summary>
    public string? CurrentFile { get; init; }
    
    /// <summary>
    /// 传输速度（字节/秒）
    /// </summary>
    public double Speed { get; init; }
    
    /// <summary>
    /// 预估剩余时间（秒）
    /// </summary>
    public double EstimatedTimeRemaining { get; init; }
    
    /// <summary>
    /// 开始时间
    /// </summary>
    public DateTime StartTime { get; init; }
    
    /// <summary>
    /// 错误列表
    /// </summary>
    public List<string> Errors { get; init; } = [];
}

/// <summary>
/// 备份结果 DTO
/// 用于备份完成时的通知
/// </summary>
public record BackupResultDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划 ID
    /// </summary>
    public string PlanId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划名称
    /// </summary>
    public string PlanName { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份状态
    /// </summary>
    public BackupStatus Status { get; init; }
    
    /// <summary>
    /// 总文件数
    /// </summary>
    public int TotalFiles { get; init; }
    
    /// <summary>
    /// 总大小（字节）
    /// </summary>
    public long TotalSize { get; init; }
    
    /// <summary>
    /// 开始时间
    /// </summary>
    public DateTime StartTime { get; init; }
    
    /// <summary>
    /// 结束时间
    /// </summary>
    public DateTime EndTime { get; init; }
    
    /// <summary>
    /// 耗时（秒）
    /// </summary>
    public double Duration { get; init; }
    
    /// <summary>
    /// 备份路径
    /// </summary>
    public string BackupPath { get; init; } = string.Empty;
    
    /// <summary>
    /// 警告数量
    /// </summary>
    public int WarningCount { get; init; }
    
    /// <summary>
    /// 错误数量
    /// </summary>
    public int ErrorCount { get; init; }
}

/// <summary>
/// 备份错误 DTO
/// 用于备份失败时的通知
/// </summary>
public record BackupErrorDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划 ID
    /// </summary>
    public string PlanId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份计划名称
    /// </summary>
    public string PlanName { get; init; } = string.Empty;
    
    /// <summary>
    /// 错误消息
    /// </summary>
    public string ErrorMessage { get; init; } = string.Empty;
    
    /// <summary>
    /// 错误详情（堆栈跟踪等）
    /// </summary>
    public string? ErrorDetails { get; init; }
    
    /// <summary>
    /// 发生时间
    /// </summary>
    public DateTime Timestamp { get; init; }
    
    /// <summary>
    /// 已处理文件数
    /// </summary>
    public int ProcessedFiles { get; init; }
    
    /// <summary>
    /// 已处理大小（字节）
    /// </summary>
    public long ProcessedSize { get; init; }
}

/// <summary>
/// 恢复结果 DTO
/// 用于恢复完成时的通知
/// </summary>
public record RestoreResultDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份 ID
    /// </summary>
    public string BackupId { get; init; } = string.Empty;
    
    /// <summary>
    /// 恢复状态
    /// </summary>
    public RestoreStatus Status { get; init; }
    
    /// <summary>
    /// 总文件数
    /// </summary>
    public int TotalFiles { get; init; }
    
    /// <summary>
    /// 总大小（字节）
    /// </summary>
    public long TotalSize { get; init; }
    
    /// <summary>
    /// 目标路径
    /// </summary>
    public string TargetPath { get; init; } = string.Empty;
    
    /// <summary>
    /// 开始时间
    /// </summary>
    public DateTime StartTime { get; init; }
    
    /// <summary>
    /// 结束时间
    /// </summary>
    public DateTime EndTime { get; init; }
    
    /// <summary>
    /// 耗时（秒）
    /// </summary>
    public double Duration { get; init; }
}

/// <summary>
/// 恢复错误 DTO
/// 用于恢复失败时的通知
/// </summary>
public record RestoreErrorDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 备份 ID
    /// </summary>
    public string BackupId { get; init; } = string.Empty;
    
    /// <summary>
    /// 错误消息
    /// </summary>
    public string ErrorMessage { get; init; } = string.Empty;
    
    /// <summary>
    /// 错误详情
    /// </summary>
    public string? ErrorDetails { get; init; }
    
    /// <summary>
    /// 发生时间
    /// </summary>
    public DateTime Timestamp { get; init; }
}

/// <summary>
/// 执行日志条目 DTO
/// 用于记录备份/恢复操作的详细步骤
/// 需求: 4.2
/// </summary>
[Projection]
public partial record ExecutionLogEntryDto
{
    /// <summary>
    /// 日志 ID
    /// </summary>
    public string Id { get; init; } = string.Empty;
    
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 时间戳
    /// </summary>
    public DateTime Timestamp { get; init; }
    
    /// <summary>
    /// 日志级别（info/warning/error）
    /// </summary>
    public string Level { get; init; } = "info";
    
    /// <summary>
    /// 日志消息
    /// </summary>
    public string Message { get; init; } = string.Empty;
    
    /// <summary>
    /// 详细信息（错误堆栈等）
    /// </summary>
    public string? Details { get; init; }
}

/// <summary>
/// 运行中任务 DTO
/// 用于显示正在执行的备份/恢复任务
/// 需求: 8.3
/// </summary>
public record RunningTaskDto
{
    /// <summary>
    /// 任务 ID
    /// </summary>
    public string TaskId { get; init; } = string.Empty;
    
    /// <summary>
    /// 任务类型（backup/restore）
    /// </summary>
    public string Type { get; init; } = "backup";
    
    /// <summary>
    /// 计划名称
    /// </summary>
    public string PlanName { get; init; } = string.Empty;
    
    /// <summary>
    /// 进度百分比（0-100）
    /// </summary>
    public double Progress { get; init; }
    
    /// <summary>
    /// 开始时间
    /// </summary>
    public DateTime StartTime { get; init; }
    
    /// <summary>
    /// 当前状态
    /// </summary>
    public string Status { get; init; } = "Running";
}
