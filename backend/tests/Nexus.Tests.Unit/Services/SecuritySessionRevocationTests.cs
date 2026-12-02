using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class SecuritySessionRevocationTests
{
    [Fact]
    public async Task TerminateSessionAsync_终止会话应同时撤销刷新令牌家族()
    {
        var repository = Substitute.For<ISecurityRepository>();
        repository.GetSessionAsync("session-1").Returns(new ActiveSession
        {
            Id = "session-1",
            UserId = "user-1",
            TokenFamilyId = "family-1"
        });
        repository.DeleteSessionAsync("session-1", "user-1").Returns(true);
        var refreshTokens = Substitute.For<IRefreshTokenRepository>();
        var service = new SecurityService(
            NullLogger<SecurityService>.Instance,
            Substitute.For<ISettingsService>(),
            repository,
            refreshTokens);

        await service.TerminateSessionAsync("session-1", "user-1");

        await refreshTokens.Received(1).RevokeTokenFamilyAsync("family-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TerminateAllSessionsAsync_无会话行时也应撤销刷新令牌()
    {
        var repository = Substitute.For<ISecurityRepository>();
        repository.DeleteAllSessionsAsync("user-1", null).Returns(0);
        var refreshTokens = Substitute.For<IRefreshTokenRepository>();
        var service = new SecurityService(
            NullLogger<SecurityService>.Instance,
            Substitute.For<ISettingsService>(),
            repository,
            refreshTokens);

        await service.TerminateAllSessionsAsync("user-1");

        await refreshTokens.Received(1).RevokeAllUserTokensAsync("user-1", Arg.Any<CancellationToken>());
    }
}
