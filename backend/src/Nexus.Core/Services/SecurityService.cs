using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using OtpNet;

namespace Nexus.Core.Services;

/// <summary>
/// 安全服务实现。
/// 登录保护策略走 SystemSettings（数据库）；防火墙规则、2FA 凭据、安全事件、
/// 活跃会话四类数据走 SecurityRepository（数据库）。原实现把这四类放在
/// static ConcurrentDictionary 里，重启即丢：防火墙规则消失、2FA 状态消失
/// （用户被静默降级为单因素）、事件与会话列表清空。
/// </summary>
public class SecurityService(
    ILogger<SecurityService> logger,
    ISettingsService settingsService,
    ISecurityRepository securityRepository,
    IRefreshTokenRepository? refreshTokenRepository = null,
    IMemoryCache? cache = null) : ISecurityService
{
    private readonly ILogger<SecurityService> _logger = logger;
    private readonly ISettingsService _settingsService = settingsService;
    private readonly ISecurityRepository _repository = securityRepository;
    private readonly IRefreshTokenRepository? _refreshTokenRepository = refreshTokenRepository;
    private readonly IMemoryCache? _cache = cache;

    /// <summary>
    /// 命中计数写库节流：同一规则 10 秒内最多累加一次，
    /// 否则攻击流量会把每个被拒请求转换成一次数据库写。
    /// 这里只放「上次写库时刻」，丢了也只是多写一次，不影响拦截判定。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> LastHitWrite = new();

    /// <summary>
    /// 防火墙规则快照缓存。IpFirewallMiddleware 在每个请求上调用 IsLoginAllowedAsync，
    /// 若每次查库等于每个请求多一次 SQLite 往返；规则变更频率极低，用 30 秒快照 +
    /// 变更时显式失效即可。原中间件注释声称已有该缓存，实际每请求直查数据库。
    /// </summary>
    private const string FirewallRulesCacheKey = "security:firewall:enabled-rules";
    private static readonly TimeSpan FirewallRulesCacheTtl = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 会话有效性正缓存时长。JWT 校验对每个带 sid 的请求都会查 ActiveSessions，
    /// 5 秒缓存显著减少数据库往返；登出/踢下线/改密走显式失效，不依赖 TTL。
    /// </summary>
    private static readonly TimeSpan SessionValidityCacheTtl = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 用户级会话缓存版本号：TerminateAllSessionsAsync 递增版本即可让该用户
    /// 所有旧的缓存键立即不可达（IMemoryCache 不支持按前缀清除）。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> SessionGenerations = new();

    private static string BuildSessionCacheKey(string sessionId, string userId, long generation) =>
        $"security:session-valid:{userId}:{generation}:{sessionId}";

    private async Task<List<FirewallRule>> GetEnabledFirewallRulesCachedAsync(CancellationToken cancellationToken)
    {
        if (_cache != null &&
            _cache.TryGetValue(FirewallRulesCacheKey, out List<FirewallRule>? cached) &&
            cached != null)
        {
            return cached;
        }

        var rules = await _repository.GetEnabledFirewallRulesAsync(cancellationToken);
        _cache?.Set(FirewallRulesCacheKey, rules, FirewallRulesCacheTtl);
        return rules;
    }

    private void InvalidateFirewallRulesCache() => _cache?.Remove(FirewallRulesCacheKey);

    private void InvalidateSessionCacheEntry(string sessionId, string userId)
    {
        if (_cache == null)
        {
            return;
        }

        var generation = SessionGenerations.GetValueOrDefault(userId, 0L);
        _cache.Remove(BuildSessionCacheKey(sessionId, userId, generation));
    }

    private static void InvalidateAllSessionCacheEntries(string userId) =>
        SessionGenerations.AddOrUpdate(userId, 1, (_, current) => current + 1);

    /// <summary>
    /// 从系统设置加载登录保护策略（默认值与历史内存默认一致）
    /// </summary>
    private async Task<LoginProtectionDto> LoadLoginProtectionAsync(CancellationToken ct = default)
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
        var twoFactor = await _repository.GetTwoFactorAsync(userId, cancellationToken);
        var twoFactorEnabled = twoFactor?.IsEnabled == true;
        var rules = await _repository.GetEnabledFirewallRulesAsync(cancellationToken);
        var blockedIps = rules.Count(r => r.Type == FirewallRuleType.Block);
        var firewallEnabled = rules.Count > 0;
        var activeSessions = await _repository.CountActiveSessionsAsync(userId, cancellationToken);
        var failedAttempts = await _repository.GetUserFailedLoginAttemptsAsync(userId, cancellationToken);
        var loginProtection = await LoadLoginProtectionAsync(cancellationToken);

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
            FirewallEnabled = firewallEnabled,
            ActiveSessions = activeSessions,
            BlockedIPs = blockedIps,
            // 取 Users 表的真实计数（AuthService 在登录失败时递增、
            // 登录成功时清零），不再维护第二份内存计数
            FailedLoginAttempts = failedAttempts,
            LastSecurityScan = DateTime.UtcNow.AddHours(-1),
            Recommendations = recommendations
        };
    }

    #region 防火墙规则

    public async Task<PagedResult<FirewallRuleDto>> GetFirewallRulesAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _repository.GetFirewallRulesPagedAsync(page, pageSize, cancellationToken);
        return new PagedResult<FirewallRuleDto>(
            items.Select(ToDto).ToList(), PaginationDto.Create(page, pageSize, total));
    }

    public async Task<FirewallRuleDto?> GetFirewallRuleByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var rule = await _repository.GetFirewallRuleByIdAsync(id, cancellationToken);
        return rule == null ? null : ToDto(rule);
    }

    public async Task<FirewallRuleDto> CreateFirewallRuleAsync(CreateFirewallRuleRequest request, CancellationToken cancellationToken = default)
    {
        var rule = new FirewallRule
        {
            Id = Guid.NewGuid().ToString(),
            Name = request.Name,
            Type = request.Type,
            IpAddress = request.IpAddress,
            IpRange = request.IpRange,
            IsEnabled = true,
            Description = request.Description,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            HitCount = 0
        };

        await _repository.CreateFirewallRuleAsync(rule, cancellationToken);
        InvalidateFirewallRulesCache();
        _logger.LogInformation("创建防火墙规则: {RuleName}, IP: {IpAddress}", rule.Name, rule.IpAddress);
        return ToDto(rule);
    }

    public async Task<FirewallRuleDto> UpdateFirewallRuleAsync(string id, UpdateFirewallRuleRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _repository.GetFirewallRuleByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"防火墙规则不存在: {id}");

        existing.Name = request.Name ?? existing.Name;
        existing.Type = request.Type ?? existing.Type;
        existing.IpAddress = request.IpAddress ?? existing.IpAddress;
        existing.IpRange = request.IpRange ?? existing.IpRange;
        existing.IsEnabled = request.IsEnabled ?? existing.IsEnabled;
        existing.Description = request.Description ?? existing.Description;

        await _repository.UpdateFirewallRuleAsync(existing, cancellationToken);
        InvalidateFirewallRulesCache();
        _logger.LogInformation("更新防火墙规则: {RuleId}", id);
        return ToDto(existing);
    }

    public async Task DeleteFirewallRuleAsync(string id, CancellationToken cancellationToken = default)
    {
        await _repository.DeleteFirewallRuleAsync(id, cancellationToken);
        InvalidateFirewallRulesCache();
        _logger.LogInformation("删除防火墙规则: {RuleId}", id);
    }

    /// <summary>
    /// 判定某 IP 是否放行。语义：任一启用的 Block 规则命中即拒；
    /// 存在 Allow 规则时，必须至少命中一条 Allow 才放行（白名单模式）。
    /// 命中 Block 的规则会累加 HitCount（节流写库），便于管理员确认规则确实在生效。
    /// </summary>
    public async Task<bool> IsIpAllowedAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var rules = await GetEnabledFirewallRulesCachedAsync(cancellationToken);

        foreach (var rule in rules.Where(r => r.Type == FirewallRuleType.Block))
        {
            if (MatchIp(rule, ipAddress))
            {
                await TryIncrementHitCountAsync(rule.Id, cancellationToken);
                return false;
            }
        }

        var allowRules = rules.Where(r => r.Type == FirewallRuleType.Allow).ToList();
        if (allowRules.Count > 0)
        {
            return allowRules.Any(r => MatchIp(r, ipAddress));
        }

        return true;
    }

    private async Task TryIncrementHitCountAsync(string ruleId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var last = LastHitWrite.GetOrAdd(ruleId, DateTime.MinValue);
        if (now - last < TimeSpan.FromSeconds(10))
        {
            return;
        }

        LastHitWrite[ruleId] = now;
        try
        {
            await _repository.IncrementFirewallHitCountAsync(ruleId, ct);
        }
        catch (Exception ex)
        {
            // 计数失败不影响拦截判定
            _logger.LogDebug(ex, "防火墙命中计数写入失败: {RuleId}", ruleId);
        }
    }

    private static bool MatchIp(FirewallRule rule, string ipAddress)
    {
        if (rule.IpAddress == "*") return true;
        if (rule.IpAddress == ipAddress) return true;

        if (!string.IsNullOrEmpty(rule.IpRange) &&
            System.Net.IPNetwork.TryParse(rule.IpRange, out var network))
        {
            return System.Net.IPAddress.TryParse(ipAddress, out var ip) && network.Contains(ip);
        }

        return false;
    }

    private static FirewallRuleDto ToDto(FirewallRule rule) => new()
    {
        Id = rule.Id,
        Name = rule.Name,
        Type = rule.Type,
        IpAddress = rule.IpAddress,
        IpRange = rule.IpRange,
        IsEnabled = rule.IsEnabled,
        Description = rule.Description,
        CreatedAt = rule.CreatedAt,
        HitCount = rule.HitCount
    };

    #endregion

    #region 登录保护

    public async Task<LoginProtectionDto> GetLoginProtectionAsync(CancellationToken cancellationToken = default)
    {
        return await LoadLoginProtectionAsync(cancellationToken);
    }

    public async Task<LoginProtectionDto> UpdateLoginProtectionAsync(UpdateLoginProtectionRequest request, CancellationToken cancellationToken = default)
    {
        var current = await LoadLoginProtectionAsync(cancellationToken);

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

    /// <summary>
    /// 记录一次登录失败（仅记安全事件）。
    /// 失败计数与账号锁定由 AuthService + Users.FailedLoginAttempts 承担，
    /// 这里不再维护第二份内存计数——两份事实源必然漂移。
    /// </summary>
    public async Task RecordFailedLoginAsync(string ipAddress, string? username, CancellationToken cancellationToken = default)
    {
        var loginProtection = await LoadLoginProtectionAsync(cancellationToken);
        await RecordSecurityEventAsync(
            SecurityEventType.FailedLogin,
            $"登录失败: {username ?? "未知用户"}",
            ipAddress,
            null,
            loginProtection.MaxFailedAttempts <= 1 ? SecurityLevel.High : SecurityLevel.Low,
            cancellationToken);
    }

    /// <summary>
    /// 登录前的 IP 级拦截：检查启用中的 Block 规则与 IP 白名单。
    /// 账号级失败锁定由 AuthService 负责，两者互补。
    /// </summary>
    public async Task<bool> IsLoginAllowedAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var loginProtection = await LoadLoginProtectionAsync(cancellationToken);

        // IP 白名单启用时，白名单内直接放行（不受防火墙阻断影响）
        if (loginProtection.IpWhitelistEnabled && loginProtection.IpWhitelist.Contains(ipAddress))
        {
            return true;
        }

        // 防火墙规则与登录保护开关无关：规则存在即生效
        return await IsIpAllowedAsync(ipAddress, cancellationToken);
    }

    #endregion

    public async Task<CaptchaChallengeDto> CreateCaptchaChallengeAsync(string username, CancellationToken cancellationToken = default)
    {
        username = username.Trim().ToLowerInvariant();
        await _repository.DeleteExpiredCaptchaChallengesAsync(DateTime.UtcNow, cancellationToken);
        var left = RandomNumberGenerator.GetInt32(2, 20);
        var right = RandomNumberGenerator.GetInt32(2, 20);
        var answer = left + right;
        var challenge = new LoginCaptchaChallenge
        {
            Username = username,
            AnswerHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{username}:{answer}"))),
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        };
        await _repository.CreateCaptchaChallengeAsync(challenge, cancellationToken);

        var svg = new StringBuilder()
            .Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"180\" height=\"56\" viewBox=\"0 0 180 56\">")
            .Append("<rect width=\"180\" height=\"56\" fill=\"#f1f5f9\"/>");
        for (var i = 0; i < 6; i++)
        {
            var x1 = RandomNumberGenerator.GetInt32(0, 180);
            var y1 = RandomNumberGenerator.GetInt32(0, 56);
            var x2 = RandomNumberGenerator.GetInt32(0, 180);
            var y2 = RandomNumberGenerator.GetInt32(0, 56);
            svg.Append($"<line x1=\"{x1}\" y1=\"{y1}\" x2=\"{x2}\" y2=\"{y2}\" stroke=\"#94a3b8\" stroke-width=\"1\"/>");
        }
        svg.Append(RenderCaptchaExpression(left, right)).Append("</svg>");
        return new CaptchaChallengeDto(challenge.Id, $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg.ToString()))}");
    }

    public async Task<bool> IsCaptchaRequiredAsync(int failedAttempts, CancellationToken cancellationToken = default)
    {
        var settings = await LoadLoginProtectionAsync(cancellationToken);
        // 一旦启用即对所有登录统一要求验证码：仅对“已存在且达到阈值”的账号要求，
        // 会让 AUTH_CAPTCHA_REQUIRED 成为用户名是否存在的判定信号。
        return settings.CaptchaEnabled;
    }

    public async Task<bool> ValidateCaptchaAsync(string challengeId, string username, string answer, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(challengeId) || string.IsNullOrWhiteSpace(answer))
        {
            return false;
        }

        var challenge = await _repository.GetCaptchaChallengeAsync(challengeId, cancellationToken);
        if (challenge == null)
        {
            return false;
        }

        // 无论答案正确与否都消费，防止对同一挑战在线猜解。
        var consumed = await _repository.ConsumeCaptchaChallengeAsync(challengeId, cancellationToken);
        if (!consumed || challenge.ExpiresAt <= DateTime.UtcNow
            || !string.Equals(challenge.Username, username.Trim().ToLowerInvariant(), StringComparison.Ordinal))
        {
            return false;
        }

        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{challenge.Username}:{answer.Trim()}")));
        return string.Equals(expected, challenge.AnswerHash, StringComparison.Ordinal);
    }

    #region 两步验证

    public async Task<TwoFactorSettingsDto> GetTwoFactorSettingsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var data = await _repository.GetTwoFactorAsync(userId, cancellationToken);
        if (data == null)
        {
            return new TwoFactorSettingsDto
            {
                IsEnabled = false,
                Method = TwoFactorMethod.Authenticator
            };
        }

        return new TwoFactorSettingsDto
        {
            IsEnabled = data.IsEnabled,
            Method = data.Method,
            Email = data.Email,
            PhoneNumber = data.PhoneNumber,
            EnabledAt = data.EnabledAt
        };
    }

    /// <summary>
    /// 用户是否已启用 2FA。登录流程据此决定是否要求第二步验证。
    /// </summary>
    public async Task<bool> IsTwoFactorEnabledAsync(string userId, CancellationToken cancellationToken = default)
    {
        var data = await _repository.GetTwoFactorAsync(userId, cancellationToken);
        return data?.IsEnabled == true;
    }

    public async Task<TwoFactorSetupResponse> EnableTwoFactorAsync(string userId, EnableTwoFactorRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _repository.GetTwoFactorAsync(userId, cancellationToken);
        if (existing?.IsEnabled == true)
        {
            throw new InvalidOperationException("两步验证已启用，请先验证当前凭据后再重新设置");
        }

        var secret = GenerateSecret();
        var backupCodes = Enumerable.Range(0, 10).Select(_ => GenerateBackupCode()).ToList();

        await _repository.UpsertTwoFactorAsync(new TwoFactorCredential
        {
            UserId = userId,
            IsEnabled = false, // 需要验证后才启用
            Method = request.Method,
            Secret = secret,
            BackupCodes = JsonSerializer.Serialize(backupCodes),
            Email = request.Email,
            PhoneNumber = request.PhoneNumber
        }, cancellationToken);

        _logger.LogInformation("用户 {UserId} 开始设置两步验证", userId);

        return new TwoFactorSetupResponse
        {
            Secret = secret,
            QrCodeUrl = $"otpauth://totp/NexusNAS:{userId}?secret={secret}&issuer=NexusNAS",
            BackupCodes = backupCodes
        };
    }

    public async Task DisableTwoFactorAsync(string userId, CancellationToken cancellationToken = default)
    {
        await _repository.DeleteTwoFactorAsync(userId, cancellationToken);

        await RecordSecurityEventAsync(
            SecurityEventType.TwoFactorDisabled,
            "两步验证已禁用",
            null,
            userId,
            SecurityLevel.Medium,
            cancellationToken);

        _logger.LogInformation("用户 {UserId} 禁用两步验证", userId);
    }

    /// <summary>
    /// 校验 2FA 验证码。先试 TOTP，再试备份码；备份码用掉即从库中移除（一次性）。
    /// 首次校验通过时顺带把凭据标记为已启用。
    /// </summary>
    public async Task<bool> VerifyTwoFactorCodeAsync(string userId, string code, CancellationToken cancellationToken = default)
    {
        var data = await _repository.GetTwoFactorAsync(userId, cancellationToken);
        if (data == null || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var trimmed = code.Trim();

        // TOTP 优先：正常路径不应消耗备份码
        if (await VerifyTotpCodeAsync(userId, data.Secret, trimmed, cancellationToken))
        {
            if (!data.IsEnabled)
            {
                await _repository.MarkTwoFactorEnabledAsync(userId, DateTime.UtcNow, cancellationToken);
                await RecordSecurityEventAsync(
                    SecurityEventType.TwoFactorEnabled,
                    "两步验证已启用",
                    null,
                    userId,
                    SecurityLevel.Low,
                    cancellationToken);
            }
            return true;
        }

        // 备份码：原子消耗，失败即该码无效/已被用过
        var consumed = await _repository.ConsumeBackupCodeAsync(userId, trimmed, cancellationToken);
        if (!consumed)
        {
            return false;
        }

        if (!data.IsEnabled)
        {
            await _repository.MarkTwoFactorEnabledAsync(userId, DateTime.UtcNow, cancellationToken);
        }
        return true;
    }

    #endregion

    #region 安全事件

    public async Task<PagedResult<SecurityEventDto>> GetSecurityEventsAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _repository.GetSecurityEventsPagedAsync(page, pageSize, cancellationToken);
        return new PagedResult<SecurityEventDto>(
            items.Select(ToDto).ToList(), PaginationDto.Create(page, pageSize, total));
    }

    public async Task RecordSecurityEventAsync(SecurityEventType type, string description, string? ipAddress = null, string? userId = null, SecurityLevel level = SecurityLevel.Low, CancellationToken cancellationToken = default)
    {
        try
        {
            await _repository.CreateSecurityEventAsync(new SecurityEvent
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
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // 安全事件落库失败不应影响被审计的业务动作本身
            _logger.LogWarning(ex, "安全事件落库失败: {Type}", type);
        }

        if (level >= SecurityLevel.High)
        {
            _logger.LogWarning("安全事件: {Type} - {Description}", type, description);
        }
    }

    private static SecurityEventDto ToDto(SecurityEvent e) => new()
    {
        Id = e.Id,
        Type = e.Type,
        Description = e.Description,
        IpAddress = e.IpAddress,
        UserId = e.UserId,
        Username = e.Username,
        Level = e.Level,
        OccurredAt = e.OccurredAt,
        IsResolved = e.IsResolved
    };

    #endregion

    #region 活跃会话

    public async Task<List<ActiveSessionDto>> GetActiveSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var sessions = await _repository.GetActiveSessionsAsync(userId, cancellationToken);
        return sessions.Select(s => new ActiveSessionDto
        {
            Id = s.Id,
            UserId = s.UserId,
            Username = s.Username,
            IpAddress = s.IpAddress,
            UserAgent = s.UserAgent,
            LoginTime = s.LoginTime,
            LastActivityTime = s.LastActivityTime,
            // 「当前会话」需要 access token 的 sid claim，服务层拿不到请求上下文；
            // 由 SecurityEndpoints.GetActiveSessions 在返回前用 with 补齐。
            IsCurrent = false
        }).ToList();
    }

    /// <summary>
    /// 登录成功后登记会话，供安全中心的会话列表展示与「踢下线」使用。
    /// </summary>
    public async Task<ActiveSessionDto> RegisterSessionAsync(
        string userId,
        string username,
        string ipAddress,
        string userAgent,
        DateTime expiresAt,
        string? tokenFamilyId = null,
        CancellationToken cancellationToken = default)
    {
        var session = new ActiveSession
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            Username = username,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            LoginTime = DateTime.UtcNow,
            LastActivityTime = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            TokenFamilyId = tokenFamilyId
        };

        // 顺手淘汰过期会话行：登录频率天然高于会话过期的速度，
        // 不必为此单独挂一个定时作业。
        await _repository.DeleteExpiredSessionsAsync(DateTime.UtcNow, cancellationToken);
        await _repository.CreateSessionAsync(session, cancellationToken);

        return new ActiveSessionDto
        {
            Id = session.Id,
            UserId = session.UserId,
            Username = session.Username,
            IpAddress = session.IpAddress,
            UserAgent = session.UserAgent,
            LoginTime = session.LoginTime,
            LastActivityTime = session.LastActivityTime,
            IsCurrent = false
        };
    }

    public async Task TerminateSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        var session = await _repository.GetSessionAsync(sessionId, cancellationToken);
        if (session == null || session.UserId != userId)
        {
            return;
        }

        // 归属校验已在仓储的 WHERE 里再做一次，防止上面的读与删之间被换人
        if (!await _repository.DeleteSessionAsync(sessionId, userId, cancellationToken))
        {
            return;
        }

        InvalidateSessionCacheEntry(sessionId, userId);

        // 只删会话行不够：原 refresh token 仍能刷新出无 sid 的新 access token。
        if (!string.IsNullOrEmpty(session.TokenFamilyId) && _refreshTokenRepository != null)
        {
            await _refreshTokenRepository.RevokeTokenFamilyAsync(session.TokenFamilyId, cancellationToken);
        }

        await RecordSecurityEventAsync(
            SecurityEventType.SessionTerminated,
            "会话已终止",
            session.IpAddress,
            userId,
            SecurityLevel.Low,
            cancellationToken);
    }

    public async Task<bool> IsSessionValidAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(userId))
        {
            return false;
        }

        var cacheKey = _cache == null
            ? null
            : BuildSessionCacheKey(sessionId, userId, SessionGenerations.GetValueOrDefault(userId, 0L));

        if (cacheKey != null && _cache!.TryGetValue(cacheKey, out bool cached) && cached)
        {
            return true;
        }

        var session = await _repository.GetSessionAsync(sessionId, cancellationToken);
        var valid = session != null
            && string.Equals(session.UserId, userId, StringComparison.Ordinal)
            && session.ExpiresAt > DateTime.UtcNow;

        if (valid && cacheKey != null)
        {
            var remaining = session!.ExpiresAt - DateTime.UtcNow;
            var ttl = remaining < SessionValidityCacheTtl ? remaining : SessionValidityCacheTtl;
            if (ttl > TimeSpan.Zero)
            {
                _cache!.Set(cacheKey, true, ttl);
            }
        }

        return valid;
    }

    public async Task<string?> GetSessionIdByFamilyAsync(string tokenFamilyId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(tokenFamilyId))
        {
            return null;
        }

        var session = await _repository.GetSessionByFamilyIdAsync(tokenFamilyId, cancellationToken);
        return session?.Id;
    }

    public async Task TerminateAllSessionsAsync(string userId, string? exceptSessionId = null, CancellationToken cancellationToken = default)
    {
        // 先递增会话缓存版本：即使后续清理中途失败，也不会让被撤销的会话继续命中旧正缓存
        InvalidateAllSessionCacheEntries(userId);

        if (_refreshTokenRepository != null)
        {
            if (exceptSessionId == null)
            {
                await _refreshTokenRepository.RevokeAllUserTokensAsync(userId, cancellationToken);
            }
            else
            {
                var sessions = await _repository.GetActiveSessionsAsync(userId, cancellationToken);
                foreach (var session in sessions.Where(s => s.Id != exceptSessionId && !string.IsNullOrEmpty(s.TokenFamilyId)))
                {
                    await _refreshTokenRepository.RevokeTokenFamilyAsync(session.TokenFamilyId!, cancellationToken);
                }
            }
        }

        var removed = await _repository.DeleteAllSessionsAsync(userId, exceptSessionId, cancellationToken);
        if (removed <= 0)
        {
            return;
        }

        await RecordSecurityEventAsync(
            SecurityEventType.SessionTerminated,
            $"终止了 {removed} 个会话",
            null,
            userId,
            SecurityLevel.Low,
            cancellationToken);
    }

    #endregion

    private static readonly Dictionary<char, string> SevenSegmentDigits = new()
    {
        ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc",
        ['5'] = "afgcd", ['6'] = "afgecd", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg"
    };

    private static string RenderCaptchaExpression(int left, int right)
    {
        var expression = $"{left}+{right}=?";
        var svg = new StringBuilder("<g stroke=\"#0f172a\" stroke-width=\"3\" fill=\"none\">");
        var x = 10;
        foreach (var ch in expression)
        {
            if (SevenSegmentDigits.TryGetValue(ch, out var segments))
            {
                var rotate = RandomNumberGenerator.GetInt32(-7, 8);
                svg.Append($"<g transform=\"translate({x} 8) rotate({rotate} 12 20)\">");
                foreach (var segment in segments)
                {
                    svg.Append(segment switch
                    {
                        'a' => "<path d=\"M4 2 H20\"/>",
                        'b' => "<path d=\"M22 4 V20\"/>",
                        'c' => "<path d=\"M22 22 V38\"/>",
                        'd' => "<path d=\"M4 40 H20\"/>",
                        'e' => "<path d=\"M2 22 V38\"/>",
                        'f' => "<path d=\"M2 4 V20\"/>",
                        _ => "<path d=\"M4 21 H20\"/>"
                    });
                }
                svg.Append("</g>");
                x += 28;
            }
            else
            {
                svg.Append(ch switch
                {
                    '+' => $"<path d=\"M{x + 6} 14 V30 M{x - 2} 22 H{x + 14}\"/>",
                    '=' => $"<path d=\"M{x + 2} 18 H{x + 16} M{x + 2} 27 H{x + 16}\"/>",
                    _ => $"<text x=\"{x}\" y=\"34\" font-family=\"monospace\" font-size=\"26\" stroke=\"none\" fill=\"#0f172a\">?</text>"
                });
                x += 24;
            }
        }
        return svg.Append("</g>").ToString();
    }

    private static string GenerateSecret()
    {
        // RFC 4226 推荐 160 位共享密钥，Base32 编码（otpauth URL 标准格式，
        // Google Authenticator / 1Password / 微软 Authenticator 等可直接识别）
        return Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
    }

    private static string GenerateBackupCode()
    {
        var bytes = new byte[4];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return BitConverter.ToUInt32(bytes, 0).ToString("D8")[..8];
    }

    /// <summary>
    /// 校验用户输入的 TOTP 验证码。容忍 ±1 个时间步（RFC 6238 网络延迟容差，
    /// 即前后各 30 秒），防止客户端与服务端时钟偏差导致误拒。
    /// 时间步通过数据库条件更新原子接受：同一验证码跨进程/重启也只能成功一次。
    /// </summary>
    private async Task<bool> VerifyTotpCodeAsync(
        string userId, string secret, string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        try
        {
            var totp = new Totp(Base32Encoding.ToBytes(secret));
            if (!totp.VerifyTotp(code.Trim(), out var matchedStep, new VerificationWindow(previous: 1, future: 1)))
            {
                return false;
            }

            return await _repository.TryAcceptTotpStepAsync(userId, matchedStep, cancellationToken);
        }
        catch (Exception)
        {
            // 非法 Base32 密钥或格式错误的输入一律按校验失败处理
            return false;
        }
    }
}
