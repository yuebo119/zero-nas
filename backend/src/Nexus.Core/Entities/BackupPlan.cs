using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 备份计划实体
/// </summary>
[Table("BackupPlans")]
[Index("IX_BackupPlans_CreatedBy", nameof(CreatedBy))]
[Index("IX_BackupPlans_IsEnabled", nameof(IsEnabled))]
public partial class BackupPlan
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public string Type { get; set; } = "Full"; // Full, Incremental
    public string ScheduleJson { get; set; } = "{}"; // JSON 存储调度配置
    public bool IsEnabled { get; set; } = true;
    public int RetentionDays { get; set; } = 30;
    public int MaxVersions { get; set; } = 10;

    /// <summary>
    /// 归档是否压缩（zip 压缩级别；false 时仅存储）
    /// </summary>
    public bool CompressionEnabled { get; set; } = true;

    /// <summary>
    /// 归档加密口令（AES-256）；null/空表示不加密。
    /// 存储于本地数据库属用户自有数据，绝不计入日志与 API 响应（对外仅暴露是否已设置）
    /// </summary>
    public string? EncryptionPassword { get; set; }
    public DateTime? LastRunTime { get; set; }
    public DateTime? NextRunTime { get; set; }
    public string LastStatus { get; set; } = "Pending";
    public string? LastErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    
    // 导航属性
    [NotMapped]
    public ICollection<BackupHistory> Histories { get; set; } = [];
}

/// <summary>
/// 备份历史记录实体
/// </summary>
[Table("BackupHistories")]
[Index("IX_BackupHistories_PlanId_StartTime", nameof(PlanId), nameof(StartTime))]
[Index("IX_BackupHistories_Status", nameof(Status))]
public partial class BackupHistory
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string PlanId { get; set; } = string.Empty;
    public string Type { get; set; } = "Full";
    public string Status { get; set; } = "Pending";
    public DateTime StartTime { get; set; } = DateTime.UtcNow;
    public DateTime? EndTime { get; set; }
    public long TotalSize { get; set; }
    public int FileCount { get; set; }
    public string? ErrorMessage { get; set; }
    public string BackupPath { get; set; } = string.Empty;
    public int VersionNumber { get; set; }

    /// <summary>本版本新增文件数（执行时记录，避免列表页解密读 manifest）</summary>
    public int AddedFiles { get; set; }

    /// <summary>本版本修改文件数</summary>
    public int ModifiedFiles { get; set; }

    /// <summary>本版本删除文件数</summary>
    public int DeletedFiles { get; set; }
    
    // 导航属性
    [NotMapped]
    public BackupPlan? Plan { get; set; }
}

/// <summary>
/// 备份类型常量
/// </summary>
public static class BackupTypes
{
    public const string Full = "Full";
    public const string Incremental = "Incremental";
}

/// <summary>
/// 备份状态常量
/// </summary>
public static class BackupStatuses
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}
