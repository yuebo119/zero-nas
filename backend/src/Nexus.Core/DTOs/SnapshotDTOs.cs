namespace Nexus.Core.DTOs;

/// <summary>
/// 快照 DTO
/// </summary>
public record SnapshotDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string SourcePath { get; init; } = string.Empty;
    public string SnapshotPath { get; init; } = string.Empty;
    public string StorageMode { get; init; } = string.Empty;
    public int FileCount { get; init; }
    public long TotalSize { get; init; }
    public int RetentionDays { get; init; }
    public DateTime ExpiresAt { get; init; }
    public bool IsLocked { get; init; }
    public DateTime? LockedUntil { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>
/// 创建快照请求
/// </summary>
public record CreateSnapshotRequest
{
    /// <summary>源目录（必填）</summary>
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>快照名称（可选，默认按时间生成）</summary>
    public string? Name { get; init; }

    /// <summary>保留天数（默认 7 天）</summary>
    public int RetentionDays { get; init; } = 7;

    /// <summary>锁定天数（可选；不锁则不传）</summary>
    public int? LockDays { get; init; }
}

/// <summary>
/// 恢复快照请求
/// </summary>
public record RestoreSnapshotRequest
{
    /// <summary>恢复目标目录（为空则恢复到源路径）</summary>
    public string? TargetPath { get; init; }
}

/// <summary>
/// 快照文件条目
/// </summary>
public record SnapshotFileDto(string Path, long Size, DateTime LastWriteUtc);

/// <summary>
/// 快照恢复结果
/// </summary>
public record SnapshotRestoreResultDto(int RestoredFiles, long RestoredSize, string TargetPath);
