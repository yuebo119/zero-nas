using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 安全服务接口
/// </summary>
public interface ISecurityService
{
    // 安全状态
    Task<SecurityStatusDto> GetSecurityStatusAsync(string userId, CancellationToken cancellationToken = default);
    
    // 防火墙规则
    Task<PagedResult<FirewallRuleDto>> GetFirewallRulesAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);
    Task<FirewallRuleDto?> GetFirewallRuleByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<FirewallRuleDto> CreateFirewallRuleAsync(CreateFirewallRuleRequest request, CancellationToken cancellationToken = default);
    Task<FirewallRuleDto> UpdateFirewallRuleAsync(string id, UpdateFirewallRuleRequest request, CancellationToken cancellationToken = default);
    Task DeleteFirewallRuleAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> IsIpAllowedAsync(string ipAddress, CancellationToken cancellationToken = default);
    
    // 登录保护
    Task<LoginProtectionDto> GetLoginProtectionAsync(CancellationToken cancellationToken = default);
    Task<LoginProtectionDto> UpdateLoginProtectionAsync(UpdateLoginProtectionRequest request, CancellationToken cancellationToken = default);
    Task RecordFailedLoginAsync(string ipAddress, string? username, CancellationToken cancellationToken = default);
    Task<bool> IsLoginAllowedAsync(string ipAddress, CancellationToken cancellationToken = default);
    
    // 两步验证
    Task<TwoFactorSettingsDto> GetTwoFactorSettingsAsync(string userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// 用户是否已启用 2FA（登录流程据此决定是否要求第二步验证）
    /// </summary>
    Task<bool> IsTwoFactorEnabledAsync(string userId, CancellationToken cancellationToken = default);
    Task<TwoFactorSetupResponse> EnableTwoFactorAsync(string userId, EnableTwoFactorRequest request, CancellationToken cancellationToken = default);
    Task DisableTwoFactorAsync(string userId, CancellationToken cancellationToken = default);
    Task<bool> VerifyTwoFactorCodeAsync(string userId, string code, CancellationToken cancellationToken = default);
    
    // 安全事件
    Task<PagedResult<SecurityEventDto>> GetSecurityEventsAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);
    Task RecordSecurityEventAsync(SecurityEventType type, string description, string? ipAddress = null, string? userId = null, SecurityLevel level = SecurityLevel.Low, CancellationToken cancellationToken = default);
    
    // 会话管理
    Task<List<ActiveSessionDto>> GetActiveSessionsAsync(string userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// 登录成功后登记会话（会话列表与踢下线依赖此记录）
    /// </summary>
    Task<ActiveSessionDto> RegisterSessionAsync(
        string userId,
        string username,
        string ipAddress,
        string userAgent,
        DateTime expiresAt,
        string? tokenFamilyId = null,
        CancellationToken cancellationToken = default);
    Task TerminateSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default);
    Task TerminateAllSessionsAsync(string userId, string? exceptSessionId = null, CancellationToken cancellationToken = default);
}
