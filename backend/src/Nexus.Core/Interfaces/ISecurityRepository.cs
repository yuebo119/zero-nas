using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 安全相关数据的持久化仓储：防火墙规则、2FA 凭据、安全事件、活跃会话。
/// 这四类数据原先都存在 SecurityService 的 static 字典里，重启即丢。
/// </summary>
public interface ISecurityRepository
{
    #region 防火墙规则

    Task<(List<FirewallRule> Items, int Total)> GetFirewallRulesPagedAsync(int page, int pageSize, CancellationToken ct = default);
    Task<FirewallRule?> GetFirewallRuleByIdAsync(string id, CancellationToken ct = default);
    Task<List<FirewallRule>> GetEnabledFirewallRulesAsync(CancellationToken ct = default);
    Task CreateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default);
    Task UpdateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default);
    Task<bool> DeleteFirewallRuleAsync(string id, CancellationToken ct = default);
    Task IncrementFirewallHitCountAsync(string id, CancellationToken ct = default);

    #endregion

    #region 两步验证

    Task<TwoFactorCredential?> GetTwoFactorAsync(string userId, CancellationToken ct = default);
    Task UpsertTwoFactorAsync(TwoFactorCredential credential, CancellationToken ct = default);
    Task<bool> DeleteTwoFactorAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 原子消耗一个备份码：仅当该码仍在数组里才写回，避免并发重放。
    /// 返回是否成功消耗。
    /// </summary>
    Task<bool> ConsumeBackupCodeAsync(string userId, string code, CancellationToken ct = default);
    Task<bool> MarkTwoFactorEnabledAsync(string userId, DateTime enabledAt, CancellationToken ct = default);

    /// <summary>
    /// 原子接受一个 TOTP 时间步：仅当新步数大于已记录步数时更新成功。
    /// 用于持久化重放防护（跨进程重启仍然有效）。
    /// </summary>
    Task<bool> TryAcceptTotpStepAsync(string userId, long timeStep, CancellationToken ct = default);

    #endregion

    #region 安全事件

    Task<(List<SecurityEvent> Items, int Total)> GetSecurityEventsPagedAsync(int page, int pageSize, CancellationToken ct = default);
    Task CreateSecurityEventAsync(SecurityEvent securityEvent, CancellationToken ct = default);

    /// <summary>
    /// 读取用户当前连续登录失败次数。
    /// 失败计数与账号锁定的单一事实源在 Users 表（AuthService 维护），
    /// 安全中心的状态面板从这里取值，避免再维护一份会漂移的内存计数。
    /// </summary>
    Task<int> GetUserFailedLoginAttemptsAsync(string userId, CancellationToken ct = default);

    #endregion

    #region 登录验证码

    Task CreateCaptchaChallengeAsync(LoginCaptchaChallenge challenge, CancellationToken ct = default);
    Task<LoginCaptchaChallenge?> GetCaptchaChallengeAsync(string id, CancellationToken ct = default);
    Task<bool> ConsumeCaptchaChallengeAsync(string id, CancellationToken ct = default);
    Task DeleteExpiredCaptchaChallengesAsync(DateTime cutoff, CancellationToken ct = default);

    #endregion

    #region 活跃会话

    Task<List<ActiveSession>> GetActiveSessionsAsync(string userId, CancellationToken ct = default);
    Task<int> CountActiveSessionsAsync(string userId, CancellationToken ct = default);
    Task CreateSessionAsync(ActiveSession session, CancellationToken ct = default);
    Task TouchSessionAsync(string sessionId, DateTime lastActivity, CancellationToken ct = default);
    Task<ActiveSession?> GetSessionAsync(string sessionId, CancellationToken ct = default);
    Task<ActiveSession?> GetSessionByFamilyIdAsync(string tokenFamilyId, CancellationToken ct = default);
    Task<bool> DeleteSessionAsync(string sessionId, string userId, CancellationToken ct = default);
    Task<int> DeleteAllSessionsAsync(string userId, string? exceptSessionId, CancellationToken ct = default);
    Task<int> DeleteExpiredSessionsAsync(DateTime cutoff, CancellationToken ct = default);

    #endregion
}
