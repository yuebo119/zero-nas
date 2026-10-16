using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// Refresh Token 实体
/// 独立存储 Refresh Token，支持 Token 家族追踪和重放检测
/// PalORM 迁移过渡期：Sugar 特性与 PalORM 特性并存
/// </summary>
[SugarTable("RefreshTokens")]
[Table("RefreshTokens")]
[SugarIndex("UK_RefreshTokens_TokenHash", nameof(TokenHash), OrderByType.Asc, true)]
[SugarIndex("IX_RefreshTokens_FamilyId_RevokedAt", nameof(FamilyId), OrderByType.Asc, nameof(RevokedAt), OrderByType.Asc)]
[SugarIndex("IX_RefreshTokens_UserId_RevokedAt", nameof(UserId), OrderByType.Asc, nameof(RevokedAt), OrderByType.Asc)]
[SugarIndex("IX_RefreshTokens_ExpiresAt", nameof(ExpiresAt), OrderByType.Asc)]
[Index("UK_RefreshTokens_TokenHash", nameof(TokenHash), Unique = true)]
[Index("IX_RefreshTokens_FamilyId_RevokedAt", nameof(FamilyId), nameof(RevokedAt))]
[Index("IX_RefreshTokens_UserId_RevokedAt", nameof(UserId), nameof(RevokedAt))]
[Index("IX_RefreshTokens_ExpiresAt", nameof(ExpiresAt))]
public partial class RefreshToken
{
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Token 值（哈希存储）
    /// </summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// Token 家族 ID（用于重放检测）
    /// 同一登录会话产生的所有 Token 共享一个 FamilyId
    /// </summary>
    public string FamilyId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 过期时间
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 撤销时间（null 表示有效）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? RevokedAt { get; set; }

    /// <summary>
    /// 被替换为新 Token 的 ID
    /// 用于追踪 Token 轮换链
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? ReplacedByTokenId { get; set; }

    /// <summary>
    /// 设备信息（User-Agent）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? DeviceInfo { get; set; }

    /// <summary>
    /// IP 地址
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// Token 是否有效（未过期且未撤销）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public bool IsActive => RevokedAt == null && DateTime.UtcNow < ExpiresAt;

    /// <summary>
    /// 导航属性
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User? User { get; set; }
}
