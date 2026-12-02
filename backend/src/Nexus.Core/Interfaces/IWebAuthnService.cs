using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// WebAuthn 凭据仓储接口
/// </summary>
public interface IWebAuthnRepository
{
    Task<WebAuthnCredential> CreateAsync(WebAuthnCredential credential, CancellationToken ct = default);
    Task<List<WebAuthnCredential>> GetByUserAsync(string userId, CancellationToken ct = default);
    Task<WebAuthnCredential?> GetByCredentialIdAsync(string credentialIdBase64Url, CancellationToken ct = default);
    Task<bool> ExistsByCredentialIdAsync(string credentialIdBase64Url, CancellationToken ct = default);
    Task<WebAuthnCredential> UpdateAsync(WebAuthnCredential credential, CancellationToken ct = default);
    Task DeleteAsync(string id, string userId, CancellationToken ct = default);
}

/// <summary>
/// WebAuthn/Passkey 服务接口
/// 注册与登录均为两阶段：begin 返回 options（含 challenge），complete 验证 authenticator 响应
/// </summary>
public interface IWebAuthnService
{
    /// <summary>开始注册（返回 CredentialCreateOptions JSON，交浏览器 navigator.credentials.create）</summary>
    Task<string> BeginRegistrationAsync(string userId, CancellationToken ct = default);

    /// <summary>完成注册：验证 attestation 并持久化凭据</summary>
    Task<PasskeyCredentialDto> CompleteRegistrationAsync(
        string userId, string clientResponseJson, string? nickname, CancellationToken ct = default);

    /// <summary>开始登录（返回 AssertionOptions JSON）</summary>
    Task<string> BeginLoginAsync(string username, CancellationToken ct = default);

    /// <summary>
    /// 完成登录：验证 assertion 并签发 JWT。
    /// 被禁用/锁定账号拒绝；账号启用两步验证时必须携带 twoFactorCode。
    /// </summary>
    Task<TokenResult> CompleteLoginAsync(
        string username, string clientResponseJson, string challengeId, string? twoFactorCode = null, CancellationToken ct = default);

    /// <summary>用户的 Passkey 列表</summary>
    Task<List<PasskeyCredentialDto>> ListCredentialsAsync(string userId, CancellationToken ct = default);

    /// <summary>删除 Passkey</summary>
    Task DeleteCredentialAsync(string credentialId, string userId, CancellationToken ct = default);
}
