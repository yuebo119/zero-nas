using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 审计日志实体
/// </summary>
[Table("AuditLogs")]
[Index("IX_AuditLogs_CreatedAt", nameof(CreatedAt))]
[Index("IX_AuditLogs_UserId_CreatedAt", nameof(UserId), nameof(CreatedAt))]
[Index("IX_AuditLogs_Action", nameof(Action))]
[Index("IX_AuditLogs_EntityType_EntityId", nameof(EntityType), nameof(EntityId))]
public partial class AuditLog
{
    /// <summary>
    /// 日志唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 操作用户 ID（匿名操作可为 null）
    /// </summary>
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
    public string? EntityId { get; set; }

    /// <summary>
    /// 操作详情（JSON）
    /// </summary>
    public string? Details { get; set; }

    /// <summary>
    /// 客户端 IP 地址
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// 客户端 User-Agent
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public User User { get; set; } = null!;
}
