using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 用户配额实体
/// 存储用户的存储配额和使用情况
/// </summary>
[SugarTable("UserQuotas")]
[SugarIndex("UK_UserQuotas_UserId", nameof(UserId), OrderByType.Asc, true)]
public class UserQuota
{
    /// <summary>
    /// 配额记录唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 存储配额限制（字节）
    /// -1 表示无限存储
    /// </summary>
    public long StorageLimit { get; set; }

    /// <summary>
    /// 已使用存储空间（字节）
    /// </summary>
    public long StorageUsed { get; set; }

    /// <summary>
    /// 单文件大小限制（字节）
    /// -1 表示无限制
    /// </summary>
    public long SingleFileLimit { get; set; }

    /// <summary>
    /// 文件数量限制
    /// null 表示无限制
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public int? FileCountLimit { get; set; }

    /// <summary>
    /// 是否启用无限存储
    /// 启用后忽略 StorageLimit 限制
    /// </summary>
    public bool UnlimitedStorage { get; set; }

    /// <summary>
    /// 最后一次计算存储使用量的时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LastCalculatedAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #region 导航属性

    /// <summary>
    /// 关联的用户
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public User User { get; set; } = null!;

    #endregion

    #region 计算属性

    /// <summary>
    /// 可用存储空间（字节）
    /// 如果是无限存储或配额为 -1，返回 long.MaxValue
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public long StorageAvailable => UnlimitedStorage || StorageLimit < 0
        ? long.MaxValue
        : Math.Max(0, StorageLimit - StorageUsed);

    /// <summary>
    /// 存储使用百分比
    /// 如果是无限存储或配额 <= 0，返回 0
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public double UsagePercent => UnlimitedStorage || StorageLimit <= 0
        ? 0
        : (double)StorageUsed / StorageLimit * 100;

    /// <summary>
    /// 是否接近配额限制（使用量 >= 80%）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public bool IsNearLimit => !UnlimitedStorage && StorageLimit > 0 && UsagePercent >= 80;

    /// <summary>
    /// 是否达到配额限制（使用量 >= 95%）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public bool IsAtLimit => !UnlimitedStorage && StorageLimit > 0 && UsagePercent >= 95;

    #endregion
}
