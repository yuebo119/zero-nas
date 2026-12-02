using System.Text.Json;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// ISecurityRepository 的内存实现，供 SecurityService 单测使用。
/// 行为刻意与真实仓储对齐：备份码消耗是「比对后条件写回」，并发下只有一个成功。
/// </summary>
internal sealed class InMemorySecurityRepository : ISecurityRepository
{
    private readonly object _gate = new();
    private readonly List<FirewallRule> _rules = [];
    private readonly List<TwoFactorCredential> _twoFactors = [];
    private readonly List<SecurityEvent> _events = [];
    private readonly List<ActiveSession> _sessions = [];
    private readonly List<LoginCaptchaChallenge> _captchas = [];

    #region 防火墙规则

    public Task<(List<FirewallRule> Items, int Total)> GetFirewallRulesPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var all = _rules.OrderByDescending(r => r.CreatedAt).ToList();
            var items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult((items, all.Count));
        }
    }

    public Task<FirewallRule?> GetFirewallRuleByIdAsync(string id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rules.FirstOrDefault(r => r.Id == id));
        }
    }

    public Task<List<FirewallRule>> GetEnabledFirewallRulesAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rules.Where(r => r.IsEnabled).ToList());
        }
    }

    public Task CreateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _rules.Add(rule);
        }
        return Task.CompletedTask;
    }

    public Task UpdateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var idx = _rules.FindIndex(r => r.Id == rule.Id);
            if (idx >= 0) _rules[idx] = rule;
        }
        return Task.CompletedTask;
    }

    public Task<bool> DeleteFirewallRuleAsync(string id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rules.RemoveAll(r => r.Id == id) > 0);
        }
    }

    public Task IncrementFirewallHitCountAsync(string id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var rule = _rules.FirstOrDefault(r => r.Id == id);
            if (rule != null) rule.HitCount++;
        }
        return Task.CompletedTask;
    }

    #endregion

    #region 两步验证

    public Task<TwoFactorCredential?> GetTwoFactorAsync(string userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_twoFactors.FirstOrDefault(t => t.UserId == userId));
        }
    }

    public Task UpsertTwoFactorAsync(TwoFactorCredential credential, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var existing = _twoFactors.FirstOrDefault(t => t.UserId == credential.UserId);
            if (existing == null)
            {
                _twoFactors.Add(credential);
            }
            else
            {
                credential.Id = existing.Id;
                var idx = _twoFactors.IndexOf(existing);
                _twoFactors[idx] = credential;
            }
        }
        return Task.CompletedTask;
    }

    public Task<bool> DeleteTwoFactorAsync(string userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_twoFactors.RemoveAll(t => t.UserId == userId) > 0);
        }
    }

    public Task<bool> ConsumeBackupCodeAsync(string userId, string code, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var credential = _twoFactors.FirstOrDefault(t => t.UserId == userId);
            if (credential == null) return Task.FromResult(false);

            var codes = JsonSerializer.Deserialize<List<string>>(credential.BackupCodes) ?? [];
            if (!codes.Remove(code)) return Task.FromResult(false);

            credential.BackupCodes = JsonSerializer.Serialize(codes);
            credential.UpdatedAt = DateTime.UtcNow;
            return Task.FromResult(true);
        }
    }

    public Task<bool> MarkTwoFactorEnabledAsync(string userId, DateTime enabledAt, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var credential = _twoFactors.FirstOrDefault(t => t.UserId == userId);
            if (credential == null) return Task.FromResult(false);
            credential.IsEnabled = true;
            credential.EnabledAt = enabledAt;
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryAcceptTotpStepAsync(string userId, long timeStep, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var credential = _twoFactors.FirstOrDefault(t => t.UserId == userId);
            if (credential == null) return Task.FromResult(false);

            // 与真实仓储一致：只有严格更大的时间步才被接受
            if (credential.LastUsedTimeStep is { } last && timeStep <= last)
            {
                return Task.FromResult(false);
            }

            credential.LastUsedTimeStep = timeStep;
            return Task.FromResult(true);
        }
    }

    #endregion

    #region 安全事件

    public Task<(List<SecurityEvent> Items, int Total)> GetSecurityEventsPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var all = _events.OrderByDescending(e => e.OccurredAt).ToList();
            var items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult((items, all.Count));
        }
    }

    public Task CreateSecurityEventAsync(SecurityEvent securityEvent, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _events.Add(securityEvent);
        }
        return Task.CompletedTask;
    }

    /// <summary>测试可直接设置，用于验证状态面板读取真实计数</summary>
    public int FailedLoginAttempts { get; set; }

    public Task<int> GetUserFailedLoginAttemptsAsync(string userId, CancellationToken ct = default)
        => Task.FromResult(FailedLoginAttempts);

    #endregion

    #region 登录验证码

    public Task CreateCaptchaChallengeAsync(LoginCaptchaChallenge challenge, CancellationToken ct = default)
    {
        lock (_gate) { _captchas.Add(challenge); }
        return Task.CompletedTask;
    }

    public LoginCaptchaChallenge? FindCaptcha(string id)
    {
        lock (_gate) { return _captchas.FirstOrDefault(c => c.Id == id); }
    }

    public Task<LoginCaptchaChallenge?> GetCaptchaChallengeAsync(string id, CancellationToken ct = default)
    {
        lock (_gate) { return Task.FromResult(_captchas.FirstOrDefault(c => c.Id == id)); }
    }

    public Task<bool> ConsumeCaptchaChallengeAsync(string id, CancellationToken ct = default)
    {
        lock (_gate) { return Task.FromResult(_captchas.RemoveAll(c => c.Id == id) > 0); }
    }

    public Task DeleteExpiredCaptchaChallengesAsync(DateTime cutoff, CancellationToken ct = default)
    {
        lock (_gate) { _captchas.RemoveAll(c => c.ExpiresAt < cutoff); }
        return Task.CompletedTask;
    }

    #endregion

    #region 活跃会话

    public Task<List<ActiveSession>> GetActiveSessionsAsync(string userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow;
            return Task.FromResult(_sessions
                .Where(s => s.UserId == userId && s.ExpiresAt > now)
                .OrderByDescending(s => s.LastActivityTime)
                .ToList());
        }
    }

    public Task<int> CountActiveSessionsAsync(string userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow;
            return Task.FromResult(_sessions.Count(s => s.UserId == userId && s.ExpiresAt > now));
        }
    }

    public Task CreateSessionAsync(ActiveSession session, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _sessions.Add(session);
        }
        return Task.CompletedTask;
    }

    public Task TouchSessionAsync(string sessionId, DateTime lastActivity, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
            if (session != null) session.LastActivityTime = lastActivity;
        }
        return Task.CompletedTask;
    }

    public Task<ActiveSession?> GetSessionAsync(string sessionId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_sessions.FirstOrDefault(s => s.Id == sessionId));
        }
    }

    public Task<ActiveSession?> GetSessionByFamilyIdAsync(string tokenFamilyId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_sessions
                .Where(s => s.TokenFamilyId == tokenFamilyId)
                .OrderByDescending(s => s.LastActivityTime)
                .FirstOrDefault());
        }
    }

    public Task<bool> DeleteSessionAsync(string sessionId, string userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(
                _sessions.RemoveAll(s => s.Id == sessionId && s.UserId == userId) > 0);
        }
    }

    public Task<int> DeleteAllSessionsAsync(string userId, string? exceptSessionId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_sessions.RemoveAll(
                s => s.UserId == userId && s.Id != exceptSessionId));
        }
    }

    public Task<int> DeleteExpiredSessionsAsync(DateTime cutoff, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_sessions.RemoveAll(s => s.ExpiresAt <= cutoff));
        }
    }

    #endregion
}
