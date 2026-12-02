using Nexus.Core.DTOs;
using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 防火墙规则实体。
/// 历史实现存在 SecurityService 的 static 字典里，重启即丢；规则本身也从未被
/// 任何请求路径校验过（IsIpAllowedAsync 零调用）。改为持久化表，使规则跨重启存活。
/// </summary>
[Table("FirewallRules")]
[Index("IX_FirewallRules_Type_IsEnabled", nameof(Type), nameof(IsEnabled))]
public partial class FirewallRule
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 规则名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 规则类型：Allow / Block
    /// </summary>
    public FirewallRuleType Type { get; set; }

    /// <summary>
    /// 单个 IP 地址；"*" 表示匹配全部
    /// </summary>
    public string IpAddress { get; set; } = string.Empty;

    /// <summary>
    /// CIDR 网段（如 192.168.1.0/24），可空
    /// </summary>
    public string? IpRange { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 规则说明
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 命中次数（每次拦截递增，用于排查规则是否在生效）
    /// </summary>
    public int HitCount { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 两步验证凭据实体。
/// 密钥与备份码必须落库：原实现存 static 字典，重启后 2FA 状态消失，
/// 用户会被静默降级为单因素登录。
/// </summary>
[Table("TwoFactorCredentials")]
[Index("UK_TwoFactorCredentials_UserId", nameof(UserId), Unique = true)]
public partial class TwoFactorCredential
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联用户 ID（一人一份凭据）
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 是否已完成验证并启用
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 验证方式
    /// </summary>
    public TwoFactorMethod Method { get; set; }

    /// <summary>
    /// TOTP 共享密钥（Base32）。敏感字段，禁止出现在任何日志与响应里。
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// 未使用的备份码，JSON 数组字符串。
    /// 用掉一个就从数组里移除，保证一次性。
    /// </summary>
    public string BackupCodes { get; set; } = "[]";

    /// <summary>
    /// 备用邮箱（Method = Email 时使用）
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// 手机号（Method = SMS 时使用）
    /// </summary>
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// 启用时间
    /// </summary>
    public DateTime? EnabledAt { get; set; }

    /// <summary>
    /// 最近一次被接受的 TOTP 时间步（Unix 秒 / 30）。
    /// 用于跨重启的重放防护：同一时间步只允许成功一次。
    /// </summary>
    public long? LastUsedTimeStep { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 安全事件实体。
/// 原为 static 字典，重启后安全中心的事件列表清空，事后无法追溯。
/// </summary>
[Table("SecurityEvents")]
[Index("IX_SecurityEvents_OccurredAt", nameof(OccurredAt))]
[Index("IX_SecurityEvents_UserId_OccurredAt", nameof(UserId), nameof(OccurredAt))]
public partial class SecurityEvent
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 事件类型
    /// </summary>
    public SecurityEventType Type { get; set; }

    /// <summary>
    /// 事件描述
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 来源 IP
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// 关联用户 ID
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// 关联用户名
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// 严重级别
    /// </summary>
    public SecurityLevel Level { get; set; }

    /// <summary>
    /// 发生时间
    /// </summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 是否已处理
    /// </summary>
    public bool IsResolved { get; set; }
}

/// <summary>
/// 活跃会话实体。
/// 原实现声明了 static 字典但从未写入，会话管理页恒为空列表；
/// 改为落库后，登录写入、登出/踢人删除，页面才有真实数据。
/// </summary>
[Table("LoginCaptchaChallenges")]
public partial class LoginCaptchaChallenge
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Username { get; set; } = string.Empty;
    public string AnswerHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("ActiveSessions")]
[Index("IX_ActiveSessions_UserId", nameof(UserId))]
[Index("IX_ActiveSessions_ExpiresAt", nameof(ExpiresAt))]
public partial class ActiveSession
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 用户名（列表展示用，避免每次 join Users）
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// 登录 IP
    /// </summary>
    public string IpAddress { get; set; } = string.Empty;

    /// <summary>
    /// User-Agent
    /// </summary>
    public string UserAgent { get; set; } = string.Empty;

    /// <summary>
    /// 登录时间
    /// </summary>
    public DateTime LoginTime { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 最后活动时间
    /// </summary>
    public DateTime LastActivityTime { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 过期时间（与 refresh token 生命周期对齐，到期由清理作业删除）
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// 关联的 refresh token 家族 ID。
    /// 踢会话时按此撤销同族 token，否则被踢的客户端还能刷新回来。
    /// </summary>
    public string? TokenFamilyId { get; set; }
}
