using System.Runtime.CompilerServices;
using System.Text.Json;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 安全数据仓储（PalORM）。
/// 备份码消耗用「读-比对-条件写回」的单条 SQL 完成，不做读改写两条语句，
/// 否则并发登录时同一个码能被用两次。
/// </summary>
public class SecurityRepository(PalSessionPool pool) : ISecurityRepository
{
    private readonly PalSessionPool _pool = pool;

    #region 防火墙规则

    public async Task<(List<FirewallRule> Items, int Total)> GetFirewallRulesPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var total = await db.CountAsync<FirewallRule>($"1 = 1", ct);
        var items = await db.From<FirewallRule>()
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, (int)total);
    }

    public async Task<FirewallRule?> GetFirewallRuleByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<FirewallRule>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<List<FirewallRule>> GetEnabledFirewallRulesAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<FirewallRule>().Where($"IsEnabled = {true}").ToListAsync(ct);
    }

    public async Task CreateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(rule, ct);
    }

    public async Task UpdateFirewallRuleAsync(FirewallRule rule, CancellationToken ct = default)
    {
        rule.UpdatedAt = DateTime.UtcNow;
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(rule, ct);
    }

    public async Task<bool> DeleteFirewallRuleAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync($"DELETE FROM FirewallRules WHERE Id = {id}", ct) > 0;
    }

    public async Task IncrementFirewallHitCountAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"UPDATE FirewallRules SET HitCount = HitCount + 1 WHERE Id = {id}", ct);
    }

    #endregion

    #region 两步验证

    public async Task<TwoFactorCredential?> GetTwoFactorAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<TwoFactorCredential>().Where($"UserId = {userId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task UpsertTwoFactorAsync(TwoFactorCredential credential, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var existing = await db.From<TwoFactorCredential>()
            .Where($"UserId = {credential.UserId}").ToListAsync(ct);

        if (existing.Count == 0)
        {
            await db.InsertAsync(credential, ct);
            return;
        }

        // 保留原主键，按 UserId 覆盖（一人一份凭据）
        credential.Id = existing[0].Id;
        credential.UpdatedAt = DateTime.UtcNow;
        await db.UpdateAsync(credential, ct);
    }

    public async Task<bool> DeleteTwoFactorAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync($"DELETE FROM TwoFactorCredentials WHERE UserId = {userId}", ct) > 0;
    }

    public async Task<bool> ConsumeBackupCodeAsync(string userId, string code, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<TwoFactorCredential>().Where($"UserId = {userId}").ToListAsync(ct);
        var credential = rows.FirstOrDefault();
        if (credential == null) return false;

        var codes = DeserializeCodes(credential.BackupCodes);
        if (!codes.Remove(code))
        {
            return false; // 码不存在（已用过或无效）
        }

        var now = DateTime.UtcNow;
        var serialized = JsonSerializer.Serialize(codes);
        // 条件写回：仅当库里的数组仍是我们读到的那份时才更新，
        // 并发下第二个请求会因 affected=0 而失败，杜绝一码两用。
        var affected = await db.ExecuteAsync(
            $"UPDATE TwoFactorCredentials SET BackupCodes = {serialized}, UpdatedAt = {now} WHERE UserId = {userId} AND BackupCodes = {credential.BackupCodes}", ct);
        return affected > 0;
    }

    public async Task<bool> MarkTwoFactorEnabledAsync(string userId, DateTime enabledAt, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            $"UPDATE TwoFactorCredentials SET IsEnabled = {true}, EnabledAt = {enabledAt}, UpdatedAt = {enabledAt} WHERE UserId = {userId}", ct);
        return affected > 0;
    }

    public async Task<bool> TryAcceptTotpStepAsync(string userId, long timeStep, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE TwoFactorCredentials SET LastUsedTimeStep = {0}, UpdatedAt = {1} "
                + "WHERE UserId = {2} AND (LastUsedTimeStep IS NULL OR LastUsedTimeStep < {0})",
                timeStep, DateTime.UtcNow, userId),
            ct);
        return affected > 0;
    }

    private static List<string> DeserializeCodes(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            // 存量脏数据按空处理：宁可让用户用 TOTP，也不要因解析失败崩掉整个校验
            return [];
        }
    }

    #endregion

    #region 安全事件

    public async Task<(List<SecurityEvent> Items, int Total)> GetSecurityEventsPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var total = await db.CountAsync<SecurityEvent>($"1 = 1", ct);
        var items = await db.From<SecurityEvent>()
            .OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, (int)total);
    }

    public async Task CreateSecurityEventAsync(SecurityEvent securityEvent, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(securityEvent, ct);
    }

    public async Task<int> GetUserFailedLoginAttemptsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.ScalarAsync<long>(
            FormattableStringFactory.Create(
                "SELECT COALESCE(FailedLoginAttempts, 0) FROM Users WHERE Id = {0}", userId),
            false, ct);
    }

    #endregion

    #region 登录验证码

    public async Task CreateCaptchaChallengeAsync(LoginCaptchaChallenge challenge, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(challenge, ct);
    }

    public async Task<LoginCaptchaChallenge?> GetCaptchaChallengeAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<LoginCaptchaChallenge>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<bool> ConsumeCaptchaChallengeAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync($"DELETE FROM LoginCaptchaChallenges WHERE Id = {id}", ct) > 0;
    }

    public async Task DeleteExpiredCaptchaChallengesAsync(DateTime cutoff, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM LoginCaptchaChallenges WHERE ExpiresAt < {cutoff}", ct);
    }

    #endregion

    #region 活跃会话

    public async Task<List<ActiveSession>> GetActiveSessionsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ActiveSession>()
            .Where($"UserId = {userId} AND ExpiresAt > {DateTime.UtcNow}")
            .OrderByDescending(s => s.LastActivityTime)
            .ToListAsync(ct);
    }

    public async Task<int> CountActiveSessionsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.CountAsync<ActiveSession>($"UserId = {userId} AND ExpiresAt > {DateTime.UtcNow}", ct);
    }

    public async Task CreateSessionAsync(ActiveSession session, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(session, ct);
    }

    public async Task TouchSessionAsync(string sessionId, DateTime lastActivity, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            $"UPDATE ActiveSessions SET LastActivityTime = {lastActivity} WHERE Id = {sessionId}", ct);
    }

    public async Task<ActiveSession?> GetSessionAsync(string sessionId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ActiveSession>().Where($"Id = {sessionId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<ActiveSession?> GetSessionByFamilyIdAsync(string tokenFamilyId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ActiveSession>()
            .Where($"TokenFamilyId = {tokenFamilyId}")
            .OrderByDescending(s => s.LastActivityTime)
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<bool> DeleteSessionAsync(string sessionId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 归属校验写进 WHERE：调用方无需先读再删，也不存在 TOCTOU 窗口
        return await db.ExecuteAsync(
            $"DELETE FROM ActiveSessions WHERE Id = {sessionId} AND UserId = {userId}", ct) > 0;
    }

    public async Task<int> DeleteAllSessionsAsync(string userId, string? exceptSessionId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return exceptSessionId == null
            ? await db.ExecuteAsync($"DELETE FROM ActiveSessions WHERE UserId = {userId}", ct)
            : await db.ExecuteAsync(
                $"DELETE FROM ActiveSessions WHERE UserId = {userId} AND Id <> {exceptSessionId}", ct);
    }

    public async Task<int> DeleteExpiredSessionsAsync(DateTime cutoff, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync($"DELETE FROM ActiveSessions WHERE ExpiresAt <= {cutoff}", ct);
    }

    #endregion
}
