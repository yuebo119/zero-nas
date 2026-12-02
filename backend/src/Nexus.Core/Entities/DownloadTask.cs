// Nexus.Core/Entities/DownloadTask.cs
// 下载任务实体

using Nexus.Core.DTOs;
using PalORM;
using Nexus.Core.Converters;

namespace Nexus.Core.Entities;

/// <summary>
/// 下载任务实体
/// </summary>
[Table("DownloadTasks")]
[Index("IX_DownloadTasks_OwnerId", nameof(OwnerId))]
[Index("IX_DownloadTasks_OwnerId_Status_CreatedAt", nameof(OwnerId), nameof(Status), nameof(CreatedAt))]
public partial class DownloadTask
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    [Converter(typeof(DownloadTypeConverter))]
    public DownloadType Type { get; set; }
    [Converter(typeof(DownloadStatusConverter))]
    public DownloadStatus Status { get; set; } = DownloadStatus.Pending;
    public long TotalSize { get; set; }
    public long DownloadedSize { get; set; }
    public string SavePath { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    /// <summary>远端 ETag，用于断点续传时检测资源是否变化</summary>
    public string? ETag { get; set; }
    /// <summary>远端 Last-Modified，ETag 缺失时作为 If-Range 校验</summary>
    public DateTimeOffset? LastModified { get; set; }

    // BT 特有属性
    public int? Seeds { get; set; }
    public int? Peers { get; set; }
    public double? Ratio { get; set; }

    // 所有者
    public string OwnerId { get; set; } = string.Empty;

    // 时间戳
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public User Owner { get; set; } = null!;

    /// <summary>
    /// 计算下载进度百分比
    /// </summary>
    [NotMapped]
    public double Progress => TotalSize > 0 ? (double)DownloadedSize / TotalSize * 100 : 0;
}
