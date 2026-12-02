namespace Nexus.Core.DTOs;

/// <summary>
/// 安全状态 DTO
/// </summary>
public record SecurityStatusDto
{
    public int SecurityScore { get; init; }
    public bool TwoFactorEnabled { get; init; }
    public bool FirewallEnabled { get; init; }
    public int ActiveSessions { get; init; }
    public int BlockedIPs { get; init; }
    public int FailedLoginAttempts { get; init; }
    public DateTime? LastSecurityScan { get; init; }
    public List<SecurityRecommendation> Recommendations { get; init; } = [];
}

/// <summary>
/// 安全建议
/// </summary>
public record SecurityRecommendation
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public SecurityLevel Level { get; init; }
    public bool IsResolved { get; init; }
}

/// <summary>
/// 防火墙规则 DTO
/// </summary>
public record FirewallRuleDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public FirewallRuleType Type { get; init; }
    public string IpAddress { get; init; } = string.Empty;
    public string? IpRange { get; init; }
    public bool IsEnabled { get; init; }
    public string? Description { get; init; }
    public DateTime CreatedAt { get; init; }
    public int HitCount { get; init; }
}

/// <summary>
/// 创建防火墙规则请求
/// </summary>
public record CreateFirewallRuleRequest
{
    public string Name { get; init; } = string.Empty;
    public FirewallRuleType Type { get; init; }
    public string IpAddress { get; init; } = string.Empty;
    public string? IpRange { get; init; }
    public string? Description { get; init; }
}

/// <summary>
/// 更新防火墙规则请求
/// </summary>
public record UpdateFirewallRuleRequest
{
    public string? Name { get; init; }
    public FirewallRuleType? Type { get; init; }
    public string? IpAddress { get; init; }
    public string? IpRange { get; init; }
    public bool? IsEnabled { get; init; }
    public string? Description { get; init; }
}

/// <summary>
/// 登录保护设置 DTO
/// </summary>
public record LoginProtectionDto
{
    public bool IsEnabled { get; init; }
    public int MaxFailedAttempts { get; init; }
    public int LockoutDurationMinutes { get; init; }
    public bool IpWhitelistEnabled { get; init; }
    public List<string> IpWhitelist { get; init; } = [];
    public bool CaptchaEnabled { get; init; }
    public int CaptchaThreshold { get; init; }
}

/// <summary>
/// 更新登录保护设置请求
/// </summary>
public record UpdateLoginProtectionRequest
{
    public bool? IsEnabled { get; init; }
    public int? MaxFailedAttempts { get; init; }
    public int? LockoutDurationMinutes { get; init; }
    public bool? IpWhitelistEnabled { get; init; }
    public List<string>? IpWhitelist { get; init; }
    public bool? CaptchaEnabled { get; init; }
    public int? CaptchaThreshold { get; init; }
}

/// <summary>
/// 登录验证码挑战。SVG 直接作为 data URL 渲染，答案不进入响应。
/// </summary>
public record CaptchaChallengeDto(string ChallengeId, string SvgDataUrl);

/// <summary>
/// 两步验证设置 DTO
/// </summary>
public record TwoFactorSettingsDto
{
    public bool IsEnabled { get; init; }
    public TwoFactorMethod Method { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public DateTime? EnabledAt { get; init; }
}

/// <summary>
/// 启用两步验证请求
/// </summary>
public record EnableTwoFactorRequest
{
    public TwoFactorMethod Method { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}

/// <summary>
/// 两步验证设置响应
/// </summary>
public record TwoFactorSetupResponse
{
    public string Secret { get; init; } = string.Empty;
    public string QrCodeUrl { get; init; } = string.Empty;
    public List<string> BackupCodes { get; init; } = [];
}

/// <summary>
/// 验证两步验证请求
/// </summary>
public record VerifyTwoFactorRequest
{
    public string Code { get; init; } = string.Empty;
}

/// <summary>
/// 禁用两步验证请求：必须提供当前 TOTP 或未使用的备份码（敏感操作再认证）
/// </summary>
public record DisableTwoFactorRequest
{
    public string Code { get; init; } = string.Empty;
}

/// <summary>
/// 安全事件 DTO
/// </summary>
public record SecurityEventDto
{
    public string Id { get; init; } = string.Empty;
    public SecurityEventType Type { get; init; }
    public string Description { get; init; } = string.Empty;
    public string? IpAddress { get; init; }
    public string? UserId { get; init; }
    public string? Username { get; init; }
    public SecurityLevel Level { get; init; }
    public DateTime OccurredAt { get; init; }
    public bool IsResolved { get; init; }
}

/// <summary>
/// 活跃会话 DTO
/// </summary>
public record ActiveSessionDto
{
    public string Id { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string IpAddress { get; init; } = string.Empty;
    public string UserAgent { get; init; } = string.Empty;
    public string? Location { get; init; }
    public DateTime LoginTime { get; init; }
    public DateTime LastActivityTime { get; init; }
    public bool IsCurrent { get; init; }
}

/// <summary>
/// 安全级别
/// </summary>
public enum SecurityLevel
{
    Low,
    Medium,
    High,
    Critical
}

/// <summary>
/// 防火墙规则类型
/// </summary>
public enum FirewallRuleType
{
    Allow,  // 允许
    Block   // 阻止
}

/// <summary>
/// 两步验证方式
/// </summary>
public enum TwoFactorMethod
{
    Authenticator, // 验证器应用
    Email,         // 邮箱
    SMS            // 短信
}

/// <summary>
/// 安全事件类型
/// </summary>
public enum SecurityEventType
{
    FailedLogin,        // 登录失败
    SuccessfulLogin,    // 登录成功
    PasswordChanged,    // 密码修改
    TwoFactorEnabled,   // 启用两步验证
    TwoFactorDisabled,  // 禁用两步验证
    AccountLocked,      // 账户锁定
    AccountUnlocked,    // 账户解锁
    SuspiciousActivity, // 可疑活动
    IpBlocked,          // IP 被阻止
    SessionTerminated   // 会话终止
}
