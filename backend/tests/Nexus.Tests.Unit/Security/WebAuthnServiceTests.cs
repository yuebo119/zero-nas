using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Security;
using NSubstitute;

namespace Nexus.Tests.Unit.Security;

/// <summary>
/// WebAuthn/Passkey 服务测试（P1-9 锁定测试）
///
/// 无真实认证器环境下覆盖：options 生成形状、会话过期拒绝、垃圾响应拒绝、
/// 无凭据用户拒绝登录、凭据列表与删除。
/// </summary>
public class WebAuthnServiceTests
{
    private readonly IWebAuthnRepository _repository;
    private readonly IUserRepository _userRepository;
    private readonly IAuthService _authService;
    private readonly ISecurityService _securityService;

    public WebAuthnServiceTests()
    {
        _repository = Substitute.For<IWebAuthnRepository>();
        _userRepository = Substitute.For<IUserRepository>();
        _authService = Substitute.For<IAuthService>();
        _securityService = Substitute.For<ISecurityService>();
        // 默认未启用 2FA；账号状态默认可用（各测试按需覆盖）
        _securityService.IsTwoFactorEnabledAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        // 默认无凭据（各测试按需覆盖）
        _repository.GetByUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential>());

        _userRepository.GetByIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new User { Id = callInfo.Arg<string>(), Username = "alice" });
        _userRepository.GetByUsernameAsync("alice", Arg.Any<CancellationToken>())
            .Returns(new User { Id = "user-alice", Username = "alice" });
    }

    // 注册类测试的独立用户 id（xUnit 每测试新建实例，天然隔离静态 challenge 字典）
    private readonly string TestUserId = "user-reg-" + Guid.NewGuid().ToString("N")[..8];

    private WebAuthnService CreateService() =>
        new(_repository, _userRepository, _authService, _securityService, Substitute.For<ILogger<WebAuthnService>>());

    [Fact]
    public async Task CompleteLogin_DisabledAccount_ShouldBeRejected()
    {
        var service = CreateService();
        // begin 需要至少一条凭据才会下发 challenge
        _repository.GetByUserAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential> { NewCredential("cred-disabled") });
        var challengeId = await BeginLoginChallengeAsync(service);
        _userRepository.GetByUsernameAsync("alice", Arg.Any<CancellationToken>())
            .Returns(new User { Id = "user-alice", Username = "alice", IsActive = false });

        var act = async () => await service.CompleteLoginAsync("alice", "{}", challengeId);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*禁用或锁定*");
    }

    [Fact]
    public async Task CompleteLogin_TwoFactorEnabled_无效断言不得验证或消耗备份码()
    {
        var service = CreateService();
        _repository.GetByUserAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential> { NewCredential("cred-2fa") });
        var challengeId = await BeginLoginChallengeAsync(service);
        _securityService.IsTwoFactorEnabledAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(true);

        var act = async () => await service.CompleteLoginAsync("alice", "{}", challengeId, "12345678");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*凭据不存在*");
        await _securityService.DidNotReceive().VerifyTwoFactorCodeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BeginRegistration_ShouldReturnOptionsWithChallengeAndUser()
    {
        var service = CreateService();

        var optionsJson = await service.BeginRegistrationAsync(TestUserId);

        using var document = JsonDocument.Parse(optionsJson);
        var root = document.RootElement;
        root.GetProperty("challenge").GetString().Should().NotBeNullOrEmpty("options 必须携带 challenge");
        root.GetProperty("rp").GetProperty("name").GetString().Should().Be("Nexus NAS");
        root.GetProperty("user").GetProperty("name").GetString().Should().Be("alice");
    }

    [Fact]
    public async Task CompleteRegistration_WithoutPendingChallenge_ShouldThrow()
    {
        var service = CreateService();

        // 没有先 begin（内存 challenge 不存在）
        var act = async () => await service.CompleteRegistrationAsync(
            TestUserId, "{}", null);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task CompleteRegistration_WithGarbageResponse_ShouldThrow()
    {
        var service = CreateService();
        await service.BeginRegistrationAsync(TestUserId);

        var act = async () => await service.CompleteRegistrationAsync(
            TestUserId, "{ not json", null);

        await act.Should().ThrowAsync<JsonException>();
    }

    [Fact]
    public async Task BeginLogin_WhenUserHasNoCredentials_ShouldThrow()
    {
        _repository.GetByUserAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential>());

        var service = CreateService();

        var act = async () => await service.BeginLoginAsync("alice");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task BeginLogin_WithCredentials_ShouldReturnOptionsWithAllowCredentials()
    {
        _repository.GetByUserAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential>
            {
                NewCredential("cred-1")
            });

        var service = CreateService();

        var optionsJson = await service.BeginLoginAsync("alice");

        using var document = JsonDocument.Parse(optionsJson);
        var root = document.RootElement;
        root.GetProperty("challenge").GetString().Should().NotBeNullOrEmpty();
        root.GetProperty("allowCredentials").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task CompleteLogin_WithoutPendingChallenge_ShouldThrow()
    {
        var service = CreateService();

        var act = async () => await service.CompleteLoginAsync("alice", "{}", "missing-challenge");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    private static async Task<string> BeginLoginChallengeAsync(WebAuthnService service)
    {
        var json = await service.BeginLoginAsync("alice");
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("nexusChallengeId").GetString()!;
    }

    [Fact]
    public async Task ListCredentials_ShouldMapToDto()
    {
        _repository.GetByUserAsync("user-alice", Arg.Any<CancellationToken>())
            .Returns(new List<WebAuthnCredential>
            {
                NewCredential("cred-1", "YubiKey 5", 7)
            });

        var service = CreateService();

        var credentials = await service.ListCredentialsAsync("user-alice");

        var credential = credentials.Should().ContainSingle().Subject;
        credential.CredentialId.Should().Be(System.Buffers.Text.Base64Url.EncodeToString(
            System.Text.Encoding.UTF8.GetBytes("cred-1")));
        credential.Nickname.Should().Be("YubiKey 5");
        credential.SignCount.Should().Be(7);
    }

    [Fact]
    public async Task DeleteCredential_ShouldDelegateToRepository()
    {
        var service = CreateService();

        await service.DeleteCredentialAsync("db-id", "user-alice");

        await _repository.Received(1).DeleteAsync("db-id", "user-alice", Arg.Any<CancellationToken>());
    }

    private static WebAuthnCredential NewCredential(string credentialId, string? nickname = null, long signCount = 0) => new()
    {
        Id = Guid.NewGuid().ToString(),
        UserId = "user-alice",
        // 真实 CredentialId 是 base64url 串（服务端会解码构造 descriptor）
        CredentialId = System.Buffers.Text.Base64Url.EncodeToString(
            System.Text.Encoding.UTF8.GetBytes(credentialId)),
        PublicKey = Convert.ToBase64String(new byte[] { 1, 2, 3 }),
        Nickname = nickname,
        SignCount = signCount
    };
}
