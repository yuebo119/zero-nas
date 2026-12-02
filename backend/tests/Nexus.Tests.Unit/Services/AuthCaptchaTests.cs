using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class AuthCaptchaTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ISecurityService _security = Substitute.For<ISecurityService>();
    private readonly AuthService _service;

    public AuthCaptchaTests()
    {
        _users.GetByUsernameAsync("alice").Returns(new User
        {
            Id = "u1",
            Username = "alice",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("CorrectPass123"),
            IsActive = true,
            FailedLoginAttempts = 5
        });
        var settings = Substitute.For<ISettingsService>();
        _service = new AuthService(
            _users,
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
            securityService: _security);
    }

    [Fact]
    public async Task Login_达到阈值未带验证码应返回CaptchaRequired()
    {
        _security.IsCaptchaRequiredAsync(5).Returns(true);

        var act = () => _service.LoginAsync(new LoginRequest("alice", "CorrectPass123"));

        await act.Should().ThrowAsync<CaptchaRequiredException>();
    }

    [Fact]
    public async Task Login_验证码错误应拒绝并计入失败次数()
    {
        _security.IsCaptchaRequiredAsync(5).Returns(true);
        _security.ValidateCaptchaAsync("c1", "alice", "wrong").Returns(false);
        _users.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var act = () => _service.LoginAsync(new LoginRequest("alice", "CorrectPass123", CaptchaId: "c1", CaptchaAnswer: "wrong"));

        await act.Should().ThrowAsync<CaptchaInvalidException>();
        await _users.Received(1).UpdateAsync(Arg.Any<User>());
    }
}
