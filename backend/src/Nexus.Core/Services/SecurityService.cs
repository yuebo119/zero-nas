using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using OtpNet;

namespace Nexus.Core.Services;

/// <summary>
/// 安全服务实现
/// 登录保护策略以 SystemSettings（数据库）为单一事实源，重启不丢失；
/// 防火墙规则、安全事件、2FA、会话等仍为进程内内存存储。
/// </summary>
public class SecurityService(ILogger<SecurityService> logger, ISettingsService settingsService) : ISecurityService
{
    private readonly ILogger<SecurityService> _logger = logger;
    private readonly ISettingsService _settingsService = settingsService;

    // 内存存储（生产环境应使用数据库）
    private static readonly ConcurrentDictionary<string, FirewallRuleDto> _firewallRules = new();
    private static readonly ConcurrentDictionary<string, SecurityEventDto> _securityEvents = new();
    private static readonly ConcurrentDictionary<string, TwoFactorData> _twoFactorData = new();
    private static readonly ConcurrentDictionary<string, List<FailedLoginAttempt>> _failedLogins = new();
    private static readonly ConcurrentDictionary<string, ActiveSessionDto> _activeSessions = new();

    /// <summary>
    /// 从系统设置加载登录保护策略（默认值与历史内存默认一致）
    /// </summary>
    private async Task<LoginProtectionDto> LoadLoginProtectionAsync()
    {
        return new LoginProtectionDto
        {
            IsEnabled = await _settingsService.GetSettingAsync(SystemSettingKeys.LoginProtectionEnabled, true),
            MaxFailedAttempts = await _settingsService.GetSettingAsync(SystemSettingKeys.MaxLoginAttempts, 5),
            LockoutDurationMinutes = await _settingsService.GetSettingAsync(SystemSettingKeys.LockoutDuration, 15),
            IpWhitelistEnabled = await _settingsService.GetSettingAsync(SystemSettingKeys.IpWhitelistEnabled, false),
            IpWhitelist = await _settingsService.GetSettingAsync(SystemSettingKeys.IpWhitelist, new List<string>()),
            CaptchaEnabled = await _settingsService.GetSettingAsync(SystemSettingKeys.CaptchaEnabled, false),
            CaptchaThreshold = await _settingsService.GetSettingAsync(SystemSettingKeys.CaptchaThreshold, 3)
        };
    }

    public async Task<SecurityStatusDto> GetSecurityStatusAsync(string userId, CancellationToken cancellationToken = default)
    {
        var twoFactorEnabled = _twoFactorData.TryGetValue(userId, out var tf) && tf.IsEnabled;
        var blockedIps = _firewallRules.Values.Count(r => r.Type == FirewallRuleType.Block && r.IsEnabled);
        var failedAttempts = _failedLogins.Values.Sum(l => l.Count);
        var activeSessions = _activeSessions.Values.Count(s => s.UserId == userId);
        var loginProtection = await LoadLoginProtectionAsync();

        var recommendations = new List<SecurityRecommendation>();
        
        if (!twoFactorEnabled)
        {
            recommendations.Add(new SecurityRecommendation
            {
                Id = "2fa",
                Title = "启用两步验证",
                Description = "两步验证可以大大提高账户安全性",
                Level = SecurityLevel.High,
                IsResolved = false
            });
        }

        if (!loginProtection.IsEnabled)
        {
            recommendations.Add(new SecurityRecommendation
            {
                Id = "login-protection",
                Title = "启用登录保护",
                Description = "登录保护可以防止暴力破解攻击",
                Level = SecurityLevel.Medium,
                IsResolved = false
            });
        }

        // 计算安全评分
        var score = 100;
        if (!twoFactorEnabled) score -= 30;
        if (!loginProtection.IsEnabled) score -= 20;
        if (blockedIps == 0) score -= 10;
        score = Math.Max(0, score);

        return new SecurityStatusDto
        {
            SecurityScore = score,
            TwoFactorEnabled = twoFactorEnabled,
            FirewallEnabled = _firewallRules.Values.Any(r => r.IsEnabled),
            ActiveSessions = activeSessions,
            BlockedIPs = blockedIps,
            FailedLoginAttempts = failedAttempts,
            LastSecurityScan = DateTime.UtcNow.AddHours(-1),
            Recommendations = recommendations
        };
    }

    public Task<PagedResult<FirewallRuleDto>> GetFirewallRulesAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var all = _firewallRules.Values.OrderByDescending(r => r.CreatedAt).ToList();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var items = all.Skip((page - 1) * pageSize).Take(pageSize);
        return Task.FromResult(new PagedResult<FirewallRuleDto>(
            items, PaginationDto.Create(page, pageSize, all.Count)));
    }

    public Task<FirewallRuleDto?> GetFirewallRuleByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        _firewallRules.TryGetValue(id, out var rule);
        return Task.FromResult(rule);
    }

    public Task<FirewallRuleDto> CreateFirewallRuleAsync(CreateFirewallRuleRequest request, CancellationToken cancellationToken = default)
    {
        var rule = new FirewallRuleDto
        {
            Id = Guid.NewGuid().ToString(),
            Name = request.Name,
            Type = request.Type,
            IpAddress = request.IpAddress,
            IpRange = request.IpRange,
            IsEnabled = true,
            Description = request.Description,
            CreatedAt = DateTime.UtcNow,
            HitCount = 0
        };

        _firewallRules[rule.Id] = rule;
        _logger.LogInformation("创建防火墙规则: {RuleName}, IP: {IpAddress}", rule.Name, rule.IpAddress);
        
        return Task.FromResult(rule);
    }

    public Task<FirewallRuleDto> UpdateFirewallRuleAsync(string id, UpdateFirewallRuleRequest request, CancellationToken cancellationToken = default)
    {
        if (!_firewallRules.TryGetValue(id, out var existing))
        {
            throw new InvalidOperationException($"防火墙规则不存在: {id}");
        }

        var updated = existing with
        {
            Name = request.Name ?? existing.Name,
            Type = request.Type ?? existing.Type,
            IpAddress = request.IpAddress ?? existing.IpAddress,
            IpRange = request.IpRange ?? existing.IpRange,
            IsEnabled = request.IsEnabled ?? existing.IsEnabled,
            Description = request.Description ?? existing.Description
        };

        _firewallRules[id] = updated;
        _logger.LogInformation("更新防火墙规则: {RuleId}", id);
        
        return Task.FromResult(updated);
    }

    public Task DeleteFirewallRuleAsync(string id, CancellationToken cancellationToken = default)
    {
        _firewallRules.TryRemove(id, out _);
        _logger.LogInformation("删除防火墙规则: {RuleId}", id);
        return Task.CompletedTask;
    }

    public Task<bool> IsIpAllowedAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var rules = _firewallRules.Values.Where(r => r.IsEnabled).ToList();
        
        // 检查是否被阻止
        var blocked = rules.Any(r => r.Type == FirewallRuleType.Block && MatchIp(r, ipAddress));
        if (blocked) return Task.FromResult(false);
        
        // 如果有允许规则，检查是否在允许列表中
        var allowRules = rules.Where(r => r.Type == FirewallRuleType.Allow).ToList();
        if (allowRules.Any())
        {
            return Task.FromResult(allowRules.Any(r => MatchIp(r, ipAddress)));
        }
        
        return Task.FromResult(true);
    }

    private bool MatchIp(FirewallRuleDto rule, string ipAddress)
    {
        if (rule.IpAddress == ipAddress) return true;
        if (rule.IpAddress == "*") return true;
        
        // 简单的 CIDR 匹配
        if (!string.IsNullOrEmpty(rule.IpRange) && ipAddress.StartsWith(rule.IpRange.Split('/')[0].TrimEnd('.')))
        {
            return true;
        }
        
        return false;
    }

    public async Task<LoginProtectionDto> GetLoginProtectionAsync(CancellationToken cancellationToken = default)
    {
        return await LoadLoginProtectionAsync();
    }

    public async Task<LoginProtectionDto> UpdateLoginProtectionAsync(UpdateLoginProtectionRequest request, CancellationToken cancellationToken = default)
    {
        var current = await LoadLoginProtectionAsync();

        // 合并：请求里为 null 的字段保持原值
        var merged = current with
        {
            IsEnabled = request.IsEnabled ?? current.IsEnabled,
            MaxFailedAttempts = request.MaxFailedAttempts ?? current.MaxFailedAttempts,
            LockoutDurationMinutes = request.LockoutDurationMinutes ?? current.LockoutDurationMinutes,
            IpWhitelistEnabled = request.IpWhitelistEnabled ?? current.IpWhitelistEnabled,
            IpWhitelist = request.IpWhitelist ?? current.IpWhitelist,
            CaptchaEnabled = request.CaptchaEnabled ?? current.CaptchaEnabled,
            CaptchaThreshold = request.CaptchaThreshold ?? current.CaptchaThreshold
        };

        await _settingsService.SetSettingAsync(SystemSettingKeys.LoginProtectionEnabled, merged.IsEnabled);
        await _settingsService.SetSettingAsync(SystemSettingKeys.MaxLoginAttempts, merged.MaxFailedAttempts);
        await _settingsService.SetSettingAsync(SystemSettingKeys.LockoutDuration, merged.LockoutDurationMinutes);
        await _settingsService.SetSettingAsync(SystemSettingKeys.IpWhitelistEnabled, merged.IpWhitelistEnabled);
        await _settingsService.SetSettingAsync(SystemSettingKeys.IpWhitelist, merged.IpWhitelist);
        await _settingsService.SetSettingAsync(SystemSettingKeys.CaptchaEnabled, merged.CaptchaEnabled);
        await _settingsService.SetSettingAsync(SystemSettingKeys.CaptchaThreshold, merged.CaptchaThreshold);

        _logger.LogInformation("更新登录保护设置");
        return merged;
    }

    public async Task RecordFailedLoginAsync(string ipAddress, string? username, CancellationToken cancellationToken = default)
    {
        var attempts = _failedLogins.GetOrAdd(ipAddress, _ => []);
        attempts.Add(new FailedLoginAttempt
        {
            IpAddress = ipAddress,
            Username = username,
            Timestamp = DateTime.UtcNow
        });

        // 清理过期记录
        var loginProtection = await LoadLoginProtectionAsync();
        var cutoff = DateTime.UtcNow.AddMinutes(-loginProtection.LockoutDurationMinutes);
        attempts.RemoveAll(a => a.Timestamp < cutoff);

        // 记录安全事件
        SafeFireAndForget.Observe(RecordSecurityEventAsync(
            SecurityEventType.FailedLogin,
            $"登录失败: {username ?? "未知用户"}",
            ipAddress,
            null,
            attempts.Count >= loginProtection.MaxFailedAttempts ? SecurityLevel.High : SecurityLevel.Low,
            cancellationToken), _logger, "RecordSecurityEvent:FailedLogin");
    }

    public async Task<bool> IsLoginAllowedAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var loginProtection = await LoadLoginProtectionAsync();
        if (!loginProtection.IsEnabled) return true;

        // 检查 IP 白名单
        if (loginProtection.IpWhitelistEnabled && loginProtection.IpWhitelist.Contains(ipAddress))
        {
            return true;
        }

        // 检查失败次数
        if (_failedLogins.TryGetValue(ipAddress, out var attempts))
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-loginProtection.LockoutDurationMinutes);
            var recentAttempts = attempts.Count(a => a.Timestamp >= cutoff);
            
            if (recentAttempts >= loginProtection.MaxFailedAttempts)
            {
                return false;
            }
        }

        return true;
    }

    public Task<TwoFactorSettingsDto> GetTwoFactorSettingsAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (_twoFactorData.TryGetValue(userId, out var data))
        {
            return Task.FromResult(new TwoFactorSettingsDto
            {
                IsEnabled = data.IsEnabled,
                Method = data.Method,
                Email = data.Email,
                PhoneNumber = data.PhoneNumber,
                EnabledAt = data.EnabledAt
            });
        }

        return Task.FromResult(new TwoFactorSettingsDto
        {
            IsEnabled = false,
            Method = TwoFactorMethod.Authenticator
        });
    }

    public Task<TwoFactorSetupResponse> EnableTwoFactorAsync(string userId, EnableTwoFactorRequest request, CancellationToken cancellationToken = default)
    {
        var secret = GenerateSecret();
        var backupCodes = Enumerable.Range(0, 10).Select(_ => GenerateBackupCode()).ToList();

        _twoFactorData[userId] = new TwoFactorData
        {
            UserId = userId,
            IsEnabled = false, // 需要验证后才启用
            Method = request.Method,
            Secret = secret,
            BackupCodes = backupCodes,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber
        };

        _logger.LogInformation("用户 {UserId} 开始设置两步验证", userId);

        return Task.FromResult(new TwoFactorSetupResponse
        {
            Secret = secret,
            QrCodeUrl = $"otpauth://totp/NexusNAS:{userId}?secret={secret}&issuer=NexusNAS",
            BackupCodes = backupCodes
        });
    }

    public Task DisableTwoFactorAsync(string userId, CancellationToken cancellationToken = default)
    {
        _twoFactorData.TryRemove(userId, out _);
        
        SafeFireAndForget.Observe(RecordSecurityEventAsync(
            SecurityEventType.TwoFactorDisabled,
            "两步验证已禁用",
            null,
            userId,
            SecurityLevel.Medium,
            cancellationToken), _logger, "RecordSecurityEvent:TwoFactorDisabled");

        _logger.LogInformation("用户 {UserId} 禁用两步验证", userId);
        return Task.CompletedTask;
    }

    public Task<bool> VerifyTwoFactorCodeAsync(string userId, string code, CancellationToken cancellationToken = default)
    {
        if (!_twoFactorData.TryGetValue(userId, out var data))
        {
            return Task.FromResult(false);
        }

        // 检查备份码
        if (data.BackupCodes.Contains(code))
        {
            data.BackupCodes.Remove(code);
            return Task.FromResult(true);
        }

        // 真 TOTP 验证（Otp.NET）：密钥参与计算，±1 步长时间窗容忍时钟偏移
        var isValid = VerifyTotpCode(data.Secret, code);

        if (isValid && !data.IsEnabled)
        {
            data.IsEnabled = true;
            data.EnabledAt = DateTime.UtcNow;
            
            SafeFireAndForget.Observe(RecordSecurityEventAsync(
                SecurityEventType.TwoFactorEnabled,
                "两步验证已启用",
                null,
                userId,
                SecurityLevel.Low,
                cancellationToken), _logger, "RecordSecurityEvent:TwoFactorEnabled");
        }

        return Task.FromResult(isValid);
    }

    public Task<PagedResult<SecurityEventDto>> GetSecurityEventsAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var total = _securityEvents.Count;
        var events = _securityEvents.Values
            .OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult(new PagedResult<SecurityEventDto>(
            events, PaginationDto.Create(page, pageSize, total)));
    }

    public Task RecordSecurityEventAsync(SecurityEventType type, string description, string? ipAddress = null, string? userId = null, SecurityLevel level = SecurityLevel.Low, CancellationToken cancellationToken = default)
    {
        var evt = new SecurityEventDto
        {
            Id = Guid.NewGuid().ToString(),
            Type = type,
            Description = description,
            IpAddress = ipAddress,
            UserId = userId,
            Username = userId,
            Level = level,
            OccurredAt = DateTime.UtcNow,
            IsResolved = false
        };

        _securityEvents[evt.Id] = evt;
        
        if (level >= SecurityLevel.High)
        {
            _logger.LogWarning("安全事件: {Type} - {Description}", type, description);
        }

        return Task.CompletedTask;
    }

    public Task<List<ActiveSessionDto>> GetActiveSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var sessions = _activeSessions.Values
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.LastActivityTime)
            .ToList();

        return Task.FromResult(sessions);
    }

    public Task TerminateSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        if (_activeSessions.TryRemove(sessionId, out var session) && session.UserId == userId)
        {
            SafeFireAndForget.Observe(RecordSecurityEventAsync(
                SecurityEventType.SessionTerminated,
                "会话已终止",
                session.IpAddress,
                userId,
                SecurityLevel.Low,
                cancellationToken), _logger, "RecordSecurityEvent:SessionTerminated");
        }

        return Task.CompletedTask;
    }

    public Task TerminateAllSessionsAsync(string userId, string? exceptSessionId = null, CancellationToken cancellationToken = default)
    {
        var sessionsToRemove = _activeSessions.Values
            .Where(s => s.UserId == userId && s.Id != exceptSessionId)
            .Select(s => s.Id)
            .ToList();

        foreach (var sessionId in sessionsToRemove)
        {
            _activeSessions.TryRemove(sessionId, out _);
        }

        if (sessionsToRemove.Any())
        {
            SafeFireAndForget.Observe(RecordSecurityEventAsync(
                SecurityEventType.SessionTerminated,
                $"终止了 {sessionsToRemove.Count} 个会话",
                null,
                userId,
                SecurityLevel.Low,
                cancellationToken), _logger, "RecordSecurityEvent:BatchSessionTerminated");
        }

        return Task.CompletedTask;
    }

    private string GenerateSecret()
    {
        // RFC 4226 推荐 160 位共享密钥，Base32 编码（otpauth URL 标准格式，
        // Google Authenticator / 1Password /微软 Authenticator 等可直接识别）
        return Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
    }

    private string GenerateBackupCode()
    {
        var bytes = new byte[4];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return BitConverter.ToUInt32(bytes, 0).ToString("D8")[..8];
    }

    /// <summary>
    /// 校验用户输入的 TOTP 验证码。容忍 ±1 个时间步（RFC 6238 网络延迟容差，
    /// 即前后各 30 秒），防止客户端与服务端时钟偏差导致误拒。
    /// </summary>
    private static bool VerifyTotpCode(string secret, string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        try
        {
            return new Totp(Base32Encoding.ToBytes(secret))
                .VerifyTotp(code.Trim(), out _, new VerificationWindow(previous: 1, future: 1));
        }
        catch (Exception)
        {
            // 非法 Base32 密钥或格式错误的输入一律按校验失败处理
            return false;
        }
    }

    private class TwoFactorData
    {
        public string UserId { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public TwoFactorMethod Method { get; set; }
        public string Secret { get; set; } = string.Empty;
        public List<string> BackupCodes { get; set; } = [];
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public DateTime? EnabledAt { get; set; }
    }

    private class FailedLoginAttempt
    {
        public string IpAddress { get; set; } = string.Empty;
        public string? Username { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
