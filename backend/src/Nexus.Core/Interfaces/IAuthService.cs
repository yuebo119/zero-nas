using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 认证服务接口
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// 用户登录
    /// </summary>
    Task<AuthResult> LoginAsync(LoginRequest request);

    /// <summary>
    /// 用户注册
    /// </summary>
    Task<AuthResult> RegisterAsync(RegisterRequest request);

    /// <summary>
    /// 刷新 Token
    /// </summary>
    Task<TokenResult> RefreshTokenAsync(string refreshToken);

    /// <summary>
    /// 用户登出
    /// </summary>
    Task LogoutAsync(string userId);

    /// <summary>
    /// 验证 Token 有效性
    /// </summary>
    Task<bool> ValidateTokenAsync(string token);

    /// <summary>
    /// 获取当前用户
    /// </summary>
    Task<User?> GetCurrentUserAsync();

    /// <summary>
    /// 校验用户名密码（供 Basic 认证的文件协议端点使用）
    /// </summary>
    Task<User?> ValidateCredentialsAsync(string username, string password, CancellationToken ct = default);

    /// <summary>
    /// 记录一次 Basic 认证失败（WebDAV）：计入登录保护失败次数，达到阈值即锁定。
    /// </summary>
    Task RecordFailedBasicAuthAsync(string username, CancellationToken ct = default);

    /// <summary>
    /// 为已通过其他方式验证的用户签发令牌（Passkey 登录用）
    /// </summary>
    Task<TokenResult> IssueTokensForUserAsync(User user, CancellationToken ct = default);
}
