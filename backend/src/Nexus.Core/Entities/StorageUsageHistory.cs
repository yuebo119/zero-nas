using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 存储使用历史记录实体
/// 用于记录用户存储使用量的历史数据，支持趋势统计
/// </summary>
[SugarTable("StorageUsageHistories")]
[Table("StorageUsageHistories")]
[SugarIndex("IX_StorageUsageHistories_UserId_RecordedAt", nameof(UserId), OrderByType.Asc, nameof(RecordedAt), OrderByType.Desc)]
[Index("IX_StorageUsageHistories_UserId_RecordedAt", nameof(UserId), nameof(RecordedAt))]
public partial class StorageUsageHistory
{
    /// <summary>
    /// 记录唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 记录时的存储使用量（字节）
    /// </summary>
    public long StorageUsed { get; set; }

    /// <summary>
    /// 记录时间
    /// </summary>
    public DateTime RecordedAt { get; set; }

    #region 导航属性

    /// <summary>
    /// 关联的用户
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User User { get; set; } = null!;

    #endregion
}
