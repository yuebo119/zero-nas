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
