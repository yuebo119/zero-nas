using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Nexus.Core.Configuration;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Services;

/// <summary>
/// AuthService RefreshToken 重放检测 + Token 轮换测试
/// 覆盖 Phase 1 实现的 RefreshToken 独立表逻辑
/// </summary>
public class AuthServiceRefreshTokenTests
{
    private readonly Mock<IUserRepository> _userRepo;
    private readonly Mock<IRefreshTokenRepository> _refreshTokenRepo;
    private readonly Mock<IHttpContextAccessor> _httpContextAccessor;
    private readonly AuthService _authService;

    private readonly JwtSettings _jwtSettings = new()
    {
        Secret = "TestSecretKey_MustBeAtLeast32CharsLong!",
        Issuer = "test-issuer",
        Audience = "test-audience",
        AccessTokenExpirationMinutes = 60,
        RefreshTokenExpirationDays = 7
    };

    public AuthServiceRefreshTokenTests()
    {
        _userRepo = new Mock<IUserRepository>();
        _refreshTokenRepo = new Mock<IRefreshTokenRepository>();
        _httpContextAccessor = new Mock<IHttpContextAccessor>();

        // 默认条件撤销成功；并发竞态用例单独覆盖失败分支
        _refreshTokenRepo.Setup(r => r.TryRevokeAsync(
                It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var httpContext = new DefaultHttpContext();
        _httpContextAccessor.Setup(x => x.HttpContext).Returns(httpContext);

        // 系统设置替身：未配置的键返回其默认值（等价于历史 appsettings Auth 节 5/15）
        var settingsService = new Mock<ISettingsService>();
        settingsService.Setup(s => s.GetSettingAsync(It.IsAny<string>(), It.IsAny<bool>()))
            .Returns((string _, bool defaultValue) => Task.FromResult(defaultValue));
        settingsService.Setup(s => s.GetSettingAsync(It.IsAny<string>(), It.IsAny<int>()))
            .Returns((string _, int defaultValue) => Task.FromResult(defaultValue));

        _authService = new AuthService(
            _userRepo.Object,
            Options.Create(_jwtSettings),
            settingsService.Object,
            new Mock<ILogger<AuthService>>().Object,
            _httpContextAccessor.Object,
            _refreshTokenRepo.Object);
    }

    [Fact]
    public async Task RefreshTokenAsync_Token不存在_抛出TokenExpiredException()
    {
        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync((RefreshToken?)null);

        await Assert.ThrowsAsync<TokenExpiredException>(
            () => _authService.RefreshTokenAsync("nonexistent-token"));
    }

    [Fact]
    public async Task RefreshTokenAsync_已撤销Token_触发重放检测_撤销整个家族()
    {
        var revokedToken = new RefreshToken
        {
            Id = "token-1",
            UserId = "user-1",
            TokenHash = "hash",
            FamilyId = "family-1",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = DateTime.UtcNow.AddMinutes(-5) // 已被撤销
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(revokedToken);

        var ex = await Assert.ThrowsAsync<TokenExpiredException>(
            () => _authService.RefreshTokenAsync("stolen-token"));

        Assert.Contains("异常登录", ex.Message);

        // 验证整个 Token 家族被撤销
        _refreshTokenRepo.Verify(
            r => r.RevokeTokenFamilyAsync("family-1"),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_过期Token_抛出TokenExpiredException()
    {
        var expiredToken = new RefreshToken
        {
            Id = "token-2",
            UserId = "user-1",
            TokenHash = "hash",
            FamilyId = "family-2",
            ExpiresAt = DateTime.UtcNow.AddDays(-1), // 已过期
            RevokedAt = null
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(expiredToken);

        await Assert.ThrowsAsync<TokenExpiredException>(
            () => _authService.RefreshTokenAsync("expired-token"));
    }

    [Fact]
    public async Task RefreshTokenAsync_用户被锁定_抛出AccountLockedException()
    {
        var activeToken = new RefreshToken
        {
            Id = "token-3",
            UserId = "user-locked",
            TokenHash = "hash",
            FamilyId = "family-3",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = null,
            User = new User
            {
                Id = "user-locked",
                Username = "locked",
                Email = "locked@test.com",
                PasswordHash = "hash",
                IsActive = false, // 被禁用
                Role = UserRole.User
            }
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(activeToken);

        await Assert.ThrowsAsync<AccountLockedException>(
            () => _authService.RefreshTokenAsync("valid-token"));
    }

    [Fact]
    public async Task RefreshTokenAsync_有效Token_撤销旧Token并创建新Token()
    {
        var activeUser = new User
        {
            Id = "user-ok",
            Username = "testuser",
            Email = "test@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Test@123"),
            IsActive = true,
            Role = UserRole.User
        };

        var validToken = new RefreshToken
        {
            Id = "token-4",
            UserId = "user-ok",
            TokenHash = "hash",
            FamilyId = "family-4",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = null,
            User = activeUser
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(validToken);
        _userRepo.Setup(r => r.UpdateAsync(It.IsAny<User>()))
            .Returns(Task.CompletedTask);
        _refreshTokenRepo.Setup(r => r.UpdateAsync(It.IsAny<RefreshToken>()))
            .Returns(Task.CompletedTask);
        _refreshTokenRepo.Setup(r => r.CreateAsync(It.IsAny<RefreshToken>()))
            .Returns(Task.CompletedTask);

        var result = await _authService.RefreshTokenAsync("valid-refresh-token");

        // 验证返回新 Token
        Assert.NotNull(result);
        Assert.NotEmpty(result.AccessToken);
        Assert.NotEmpty(result.RefreshToken);
        Assert.True(result.ExpiresIn > 0);

        // 验证旧 Token 被条件撤销（并发安全）
        _refreshTokenRepo.Verify(
            r => r.TryRevokeAsync(
                "token-4", It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Once);

        // 验证新 Token 被创建（同一家族）
        _refreshTokenRepo.Verify(
            r => r.CreateAsync(It.Is<RefreshToken>(t => t.FamilyId == "family-4")),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_有效Token_新Token继承家族ID()
    {
        var activeUser = new User
        {
            Id = "user-family",
            Username = "familyuser",
            Email = "family@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Test@123"),
            IsActive = true,
            Role = UserRole.User
        };

        var validToken = new RefreshToken
        {
            Id = "token-5",
            UserId = "user-family",
            TokenHash = "hash",
            FamilyId = "family-5",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = null,
            User = activeUser
        };

        RefreshToken? createdToken = null;
        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(validToken);
        _refreshTokenRepo.Setup(r => r.UpdateAsync(It.IsAny<RefreshToken>()))
            .Returns(Task.CompletedTask);
        _refreshTokenRepo.Setup(r => r.CreateAsync(It.IsAny<RefreshToken>()))
            .Callback<RefreshToken, CancellationToken>((t, _) => createdToken = t)
            .Returns(Task.CompletedTask);
        _userRepo.Setup(r => r.UpdateAsync(It.IsAny<User>()))
            .Returns(Task.CompletedTask);

        await _authService.RefreshTokenAsync("valid-token");

        // 新 Token 必须继承原始家族 ID
        Assert.NotNull(createdToken);
        Assert.Equal("family-5", createdToken!.FamilyId);
        Assert.Equal("user-family", createdToken.UserId);
        Assert.True(createdToken.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task RefreshTokenAsync_撤销旧Token后_旧Token记录ReplacedByTokenId()
    {
        var activeUser = new User
        {
            Id = "user-chain",
            Username = "chainuser",
            Email = "chain@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Test@123"),
            IsActive = true,
            Role = UserRole.User
        };

        var validToken = new RefreshToken
        {
            Id = "old-token-id",
            UserId = "user-chain",
            TokenHash = "hash",
            FamilyId = "family-chain",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = null,
            User = activeUser
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(validToken);
        _refreshTokenRepo.Setup(r => r.CreateAsync(It.IsAny<RefreshToken>()))
            .Returns(Task.CompletedTask);
        _userRepo.Setup(r => r.UpdateAsync(It.IsAny<User>()))
            .Returns(Task.CompletedTask);

        await _authService.RefreshTokenAsync("chain-token");

        // 旧 Token 通过条件撤销落库，并记录被哪个新 Token 替换
        _refreshTokenRepo.Verify(r => r.TryRevokeAsync(
            "old-token-id",
            It.IsAny<DateTime>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
        _refreshTokenRepo.Verify(r => r.CreateAsync(
            It.Is<RefreshToken>(t => t.FamilyId == "family-chain")), Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_条件撤销失败_应按重放撤销整个家族()
    {
        var activeUser = new User
        {
            Id = "user-race",
            Username = "raceuser",
            Email = "race@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Test@123"),
            IsActive = true,
            Role = UserRole.User
        };

        var validToken = new RefreshToken
        {
            Id = "race-token-id",
            UserId = "user-race",
            TokenHash = "hash",
            FamilyId = "family-race",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            RevokedAt = null,
            User = activeUser
        };

        _refreshTokenRepo.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync(validToken);
        _refreshTokenRepo.Setup(r => r.TryRevokeAsync(
                It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false); // 并发刷新输家

        var ex = await Assert.ThrowsAsync<TokenExpiredException>(
            () => _authService.RefreshTokenAsync("race-token"));

        Assert.Contains("异常登录", ex.Message);
        _refreshTokenRepo.Verify(r => r.RevokeTokenFamilyAsync("family-race"), Times.Once);
        _refreshTokenRepo.Verify(r => r.CreateAsync(It.IsAny<RefreshToken>()), Times.Never);
    }
}
