using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 审计日志实体
/// </summary>
[SugarTable("AuditLogs")]
[Table("AuditLogs")]
[SugarIndex("IX_AuditLogs_CreatedAt", nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("IX_AuditLogs_UserId_CreatedAt", nameof(UserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("IX_AuditLogs_Action", nameof(Action), OrderByType.Asc)]
[SugarIndex("IX_AuditLogs_EntityType_EntityId", nameof(EntityType), OrderByType.Asc, nameof(EntityId), OrderByType.Asc)]
[Index("IX_AuditLogs_CreatedAt", nameof(CreatedAt))]
[Index("IX_AuditLogs_UserId_CreatedAt", nameof(UserId), nameof(CreatedAt))]
[Index("IX_AuditLogs_Action", nameof(Action))]
[Index("IX_AuditLogs_EntityType_EntityId", nameof(EntityType), nameof(EntityId))]
public partial class AuditLog
{
    /// <summary>
    /// 日志唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 操作用户 ID（匿名操作可为 null）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? UserId { get; set; }

    /// <summary>
    /// 操作类型
    /// </summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// 操作对象类型
    /// </summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>
    /// 操作对象 ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? EntityId { get; set; }

    /// <summary>
    /// 操作详情（JSON）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Details { get; set; }

    /// <summary>
    /// 客户端 IP 地址
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// 客户端 User-Agent
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User User { get; set; } = null!;
}
