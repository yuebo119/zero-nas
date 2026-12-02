using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Security;

/// <summary>
/// WebAuthn/Passkey 服务实现
///
/// 注册与登录均为标准两阶段流程（begin 下发 options，complete 验证 authenticator 响应）。
/// challenge 存内存字典（5 分钟过期）：单实例部署够用，多实例需换 Redis/DB，见部署文档。
/// </summary>
public class WebAuthnService(
    IWebAuthnRepository repository,
    IUserRepository userRepository,
    IAuthService authService,
    ISecurityService securityService,
    ILogger<WebAuthnService> logger) : IWebAuthnService
{
    private readonly IWebAuthnRepository _repository = repository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IAuthService _authService = authService;
    private readonly ISecurityService _securityService = securityService;
    private readonly ILogger<WebAuthnService> _logger = logger;

    private static readonly ConcurrentDictionary<string, PendingChallenge> PendingChallenges = new();
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    private readonly IFido2 _fido2 = new Fido2(new Fido2Configuration
    {
        // RPID/RPName 是 ServerDomain/ServerName 的现名（后者已标记过时）
        RPID = Environment.GetEnvironmentVariable("WEB_AUTHN_DOMAIN") ?? "localhost",
        RPName = "Nexus NAS",
        Origins = new HashSet<string> { Environment.GetEnvironmentVariable("WEB_AUTHN_ORIGIN") ?? "http://localhost:3200" }
    });

    public async Task<string> BeginRegistrationAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userRepository.GetByIdAsync(userId)
            ?? throw new InvalidOperationException("用户不存在");

        var existing = await _repository.GetByUserAsync(userId, ct);
        var excludeCredentials = existing
            .Select(c => new PublicKeyCredentialDescriptor(DecodeBase64Url(c.CredentialId)))
            .ToList();

        var options = _fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User
            {
                Id = Encoding.UTF8.GetBytes(user.Id),
                Name = user.Username,
                DisplayName = user.Username
            },
            ExcludeCredentials = excludeCredentials,
            AuthenticatorSelection = AuthenticatorSelection.Default,
            AttestationPreference = AttestationConveyancePreference.None
        });

        StoreChallenge($"reg:{userId}", options.ToJson());
        return options.ToJson();
    }

    public async Task<PasskeyCredentialDto> CompleteRegistrationAsync(
        string userId, string clientResponseJson, string? nickname, CancellationToken ct = default)
    {
        var challenge = TakeChallenge($"reg:{userId}")
            ?? throw new InvalidOperationException("注册会话已过期，请重新开始");

        var response = JsonSerializer.Deserialize<AuthenticatorAttestationRawResponse>(clientResponseJson)
            ?? throw new ArgumentException("无法解析 authenticator 响应");

        var options = CredentialCreateOptions.FromJson(challenge);

        var result = await _fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
        {
            AttestationResponse = response,
            OriginalOptions = options,
            IsCredentialIdUniqueToUserCallback = async (args, cancellationToken) =>
                !await _repository.ExistsByCredentialIdAsync(EncodeBase64Url(args.CredentialId), cancellationToken)
        });

        var credential = new WebAuthnCredential
        {
            UserId = userId,
            CredentialId = EncodeBase64Url(result.Id),
            PublicKey = Convert.ToBase64String(result.PublicKey),
            SignCount = result.SignCount,
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname
        };

        await _repository.CreateAsync(credential, ct);

        _logger.LogInformation("Passkey 注册成功: UserId={UserId}, CredentialId={CredentialId}",
            userId, credential.CredentialId);

        return ToDto(credential);
    }

    public async Task<string> BeginLoginAsync(string username, CancellationToken ct = default)
    {
        var user = await _userRepository.GetByUsernameAsync(username)
            ?? throw new InvalidOperationException("用户不存在或未注册 Passkey");

        var credentials = await _repository.GetByUserAsync(user.Id, ct);
        if (credentials.Count == 0)
        {
            throw new InvalidOperationException("该用户未注册 Passkey");
        }

        var allowedCredentials = credentials
            .Select(c => new PublicKeyCredentialDescriptor(DecodeBase64Url(c.CredentialId)))
            .ToList();

        var options = _fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowedCredentials,
            UserVerification = UserVerificationRequirement.Preferred
        });

        var challengeId = Guid.NewGuid().ToString("N");
        StoreChallenge(challengeId, options.ToJson(), username);
        var document = JsonNode.Parse(options.ToJson())!.AsObject();
        document["nexusChallengeId"] = challengeId;
        return document.ToJsonString();
    }

    public async Task<TokenResult> CompleteLoginAsync(
        string username, string clientResponseJson, string challengeId, string? twoFactorCode = null, CancellationToken ct = default)
    {
        var challenge = TakeChallenge(challengeId, username)
            ?? throw new InvalidOperationException("登录会话已过期，请重新开始");

        var response = JsonSerializer.Deserialize<AuthenticatorAssertionRawResponse>(clientResponseJson)
            ?? throw new ArgumentException("无法解析 authenticator 响应");

        var user = await _userRepository.GetByUsernameAsync(username)
            ?? throw new InvalidOperationException("用户不存在");

        // 账号状态闸门：此前 passkey 登录完全不检查，被禁用/锁定账号仍可登录
        if (!user.IsActive || user.IsLockedOut)
        {
            _logger.LogWarning("Passkey 登录被拒（账号不可用）: Username={Username}", username);
            throw new InvalidOperationException("账号已被禁用或锁定，无法登录");
        }

        var credential = await _repository.GetByCredentialIdAsync(EncodeBase64Url(response.RawId), ct)
            ?? throw new InvalidOperationException("凭据不存在");

        if (credential.UserId != user.Id)
        {
            throw new InvalidOperationException("凭据不属于该用户");
        }

        var options = AssertionOptions.FromJson(challenge);

        var result = await _fido2.MakeAssertionAsync(new MakeAssertionParams
        {
            AssertionResponse = response,
            OriginalOptions = options,
            StoredPublicKey = Convert.FromBase64String(credential.PublicKey),
            StoredSignatureCounter = (uint)credential.SignCount,
            IsUserHandleOwnerOfCredentialIdCallback = async (args, cancellationToken) =>
            {
                var owner = await _repository.GetByCredentialIdAsync(EncodeBase64Url(args.CredentialId), cancellationToken);
                return owner?.UserId == user.Id;
            }
        });

        // 必须先验证 authenticator 签名，再验证并消耗第二因素；否则无效断言会烧掉备份码。
        if (await _securityService.IsTwoFactorEnabledAsync(user.Id, ct))
        {
            if (string.IsNullOrWhiteSpace(twoFactorCode))
            {
                throw new InvalidOperationException("该账号已启用两步验证，请提供验证码");
            }

            if (!await _securityService.VerifyTwoFactorCodeAsync(user.Id, twoFactorCode, ct))
            {
                throw new InvalidOperationException("两步验证码无效");
            }
        }

        // 更新签名计数器（防克隆检测：计数器回退说明凭据被复制）
        credential.SignCount = result.SignCount;
        credential.LastUsedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(credential, ct);

        _logger.LogInformation("Passkey 登录成功: Username={Username}, CredentialId={CredentialId}",
            username, credential.CredentialId);

        return await _authService.IssueTokensForUserAsync(user);
    }

    public async Task<List<PasskeyCredentialDto>> ListCredentialsAsync(string userId, CancellationToken ct = default)
    {
        var credentials = await _repository.GetByUserAsync(userId, ct);
        return credentials.Select(ToDto).ToList();
    }

    public async Task DeleteCredentialAsync(string credentialId, string userId, CancellationToken ct = default)
    {
        await _repository.DeleteAsync(credentialId, userId, ct);
        _logger.LogInformation("Passkey 已删除: CredentialId={CredentialId}, UserId={UserId}", credentialId, userId);
    }

    private static void StoreChallenge(string challengeId, string optionsJson, string? username = null)
    {
        CleanupExpiredChallenges();
        PendingChallenges[challengeId] = new PendingChallenge(username, optionsJson, DateTime.UtcNow.Add(ChallengeLifetime));
    }

    private static string? TakeChallenge(string challengeId, string? username = null)
    {
        if (!PendingChallenges.TryRemove(challengeId, out var pending)) return null;
        if (pending.ExpiresAt <= DateTime.UtcNow
            || !string.Equals(pending.Username, username, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return pending.OptionsJson;
    }

    private static void CleanupExpiredChallenges()
    {
        foreach (var (key, pending) in PendingChallenges)
        {
            if (pending.ExpiresAt <= DateTime.UtcNow)
            {
                PendingChallenges.TryRemove(key, out _);
            }
        }
    }

    private static string EncodeBase64Url(byte[] bytes) =>
        Base64Url.EncodeToString(bytes);

    private static byte[] DecodeBase64Url(string value) =>
        Base64Url.DecodeFromChars(value);

    private static PasskeyCredentialDto ToDto(WebAuthnCredential credential) => new()
    {
        Id = credential.Id,
        CredentialId = credential.CredentialId,
        Nickname = credential.Nickname,
        SignCount = credential.SignCount,
        CreatedAt = credential.CreatedAt,
        LastUsedAt = credential.LastUsedAt
    };

    private sealed record PendingChallenge(string? Username, string OptionsJson, DateTime ExpiresAt);
}
