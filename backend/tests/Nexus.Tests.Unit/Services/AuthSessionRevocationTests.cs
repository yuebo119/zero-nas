using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class AuthSessionRevocationTests
{
    [Fact]
    public async Task RefreshTokenAsync_原会话已终止时应拒绝签发无会话令牌()
    {
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("user-1").Returns(new User
        {
            Id = "user-1",
            Username = "alice",
            Role = UserRole.User,
            IsActive = true
        });
        var settings = Substitute.For<ISettingsService>();
        var refreshTokens = Substitute.For<IRefreshTokenRepository>();
        refreshTokens.GetByTokenHashAsync(Arg.Any<string>()).Returns(new RefreshToken
        {
            Id = "token-1",
            UserId = "user-1",
            FamilyId = "family-1",
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        refreshTokens.TryRevokeAsync(Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var security = Substitute.For<ISecurityService>();
        security.GetSessionIdByFamilyAsync("family-1").Returns((string?)null);
        var service = new AuthService(
            users,
            Options.Create(new JwtSettings
            {
                Secret = "NexusNAS-Super-Secret-Key-For-JWT-Token-Generation-2024-Must-Be-At-Least-256-Bits",
                Issuer = "NexusNAS",
                Audience = "NexusNAS-Users",
                AccessTokenExpirationMinutes = 60,
                RefreshTokenExpirationDays = 7
            }),
            settings,
            Substitute.For<ILogger<AuthService>>(),
            new HttpContextAccessor(),
            refreshTokens,
            securityService: security);

        var act = () => service.RefreshTokenAsync("valid-refresh-token");

        await act.Should().ThrowAsync<TokenExpiredException>();
        await refreshTokens.DidNotReceive().CreateAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>());
    }
}
