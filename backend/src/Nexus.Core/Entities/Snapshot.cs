using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 目录快照实体
///
/// 防误删/勒索的第一道防线：把源目录以硬链接形式冻结一份。
/// 保护边界（重要）：硬链接与源文件共享 inode，源文件被删除或被「改名覆盖」时
/// 快照不受影响；但原地改写（同一 inode 写回）会同时改变快照内容。
/// 需要防原地改写的场景依赖文件系统 CoW（btrfs reflink / ZFS），后续可扩展。
/// </summary>
[Table("Snapshots")]
[Index("IX_Snapshots_SourcePath", nameof(SourcePath))]
[Index("IX_Snapshots_ExpiresAt", nameof(ExpiresAt))]
[Index("IX_Snapshots_CreatedBy", nameof(CreatedBy))]
public partial class Snapshot
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>快照名称（默认按时间生成）</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>源目录</summary>
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>快照存储目录</summary>
    public string SnapshotPath { get; set; } = string.Empty;

    /// <summary>存储模式：HardLink（硬链接，省空间）/ Copy（复制，跨卷回退）</summary>
    public string StorageMode { get; set; } = SnapshotStorageModes.HardLink;

    /// <summary>文件数</summary>
    public int FileCount { get; set; }

    /// <summary>原始总大小（字节）</summary>
    public long TotalSize { get; set; }

    /// <summary>保留天数（到期后可被自动清理）</summary>
    public int RetentionDays { get; set; } = 7;

    /// <summary>到期时间（UTC）</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>是否 WORM 锁定（锁定期间禁止删除与自动清理）</summary>
    public bool IsLocked { get; set; }

    /// <summary>锁定截止时间（UTC；null 表示永久锁定，只能显式解锁）</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>状态：Creating/Completed/Failed</summary>
    public string Status { get; set; } = SnapshotStatuses.Creating;

    /// <summary>失败原因</summary>
    public string? ErrorMessage { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 快照存储模式常量
/// </summary>
public static class SnapshotStorageModes
{
    public const string HardLink = "HardLink";
    public const string Copy = "Copy";
}

/// <summary>
/// 快照状态常量
/// </summary>
public static class SnapshotStatuses
{
    public const string Creating = "Creating";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}
