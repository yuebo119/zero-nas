// Nexus.Core/Entities/DownloadTask.cs
// 下载任务实体

using Nexus.Core.DTOs;
using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 下载任务实体
/// PalORM 迁移过渡期：Sugar 特性与 PalORM 特性并存
/// </summary>
[SugarTable("DownloadTasks")]
[Table("DownloadTasks")]
[SugarIndex("IX_DownloadTasks_OwnerId", nameof(OwnerId), OrderByType.Asc)]
[SugarIndex("IX_DownloadTasks_OwnerId_Status_CreatedAt", nameof(OwnerId), OrderByType.Asc, nameof(Status), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[Index("IX_DownloadTasks_OwnerId", nameof(OwnerId))]
[Index("IX_DownloadTasks_OwnerId_Status_CreatedAt", nameof(OwnerId), nameof(Status), nameof(CreatedAt))]
public partial class DownloadTask
{
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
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
    [SugarColumn(IsNullable = true)]
    public string? ErrorMessage { get; set; }

    // BT 特有属性
    [SugarColumn(IsNullable = true)]
    public int? Seeds { get; set; }
    [SugarColumn(IsNullable = true)]
    public int? Peers { get; set; }
    [SugarColumn(IsNullable = true)]
    public double? Ratio { get; set; }

    // 所有者
    public string OwnerId { get; set; } = string.Empty;

    // 时间戳
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Owner { get; set; } = null!;

    /// <summary>
    /// 计算下载进度百分比
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public double Progress => TotalSize > 0 ? (double)DownloadedSize / TotalSize * 100 : 0;
}
