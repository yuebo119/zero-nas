namespace Nexus.Core.Configuration;

/// <summary>
/// 认证配置选项
/// </summary>
public class AuthSettings
{
    /// <summary>
    /// 配置节名称
    /// </summary>
    public const string SectionName = "Auth";

    /// <summary>
    /// 最大登录失败次数
    /// </summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>
    /// 账号锁定时长（分钟）
    /// </summary>
    public int LockoutDurationMinutes { get; set; } = 15;
}
