using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using OtpNet;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// SecurityService 两步验证（TOTP）测试
/// 锁定真 TOTP 实现的行为：标准 Base32 密钥、密钥参与计算、时间窗容忍、异用户拒绝。
/// 背景：改造前 GenerateTotpCode 只由时钟推导（counter % 1000000），与用户密钥无关，
/// 同一 30 秒窗口内所有用户的验证码相同，等于 2FA 可被绕过。
/// 2FA 状态现已落库（ISecurityRepository），测试用内存替身隔离。
/// </summary>
public class SecurityServiceTwoFactorTests
{
    private static SecurityService CreateService()
    {
        // 2FA 路径不读系统设置，替身返回默认值即可
        var settings = Substitute.For<ISettingsService>();
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<bool>())
            .Returns(ci => ci.Arg<bool>());
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<int>())
            .Returns(ci => ci.Arg<int>());
        return new(NullLogger<SecurityService>.Instance, settings, new InMemorySecurityRepository());
    }

    private static Task<TwoFactorSetupResponse> EnableAsync(SecurityService service, string userId) =>
        service.EnableTwoFactorAsync(userId, new EnableTwoFactorRequest { Method = TwoFactorMethod.Authenticator });

    [Fact]
    public async Task EnableTwoFactor_ShouldGenerateStandardBase32Secret()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";

        var setup = await EnableAsync(service, userId);

        // RFC 4648 Base32：32 字符（160 位密钥），仅含 A-Z 与 2-7
        Assert.Equal(32, setup.Secret.Length);
        Assert.Matches("^[A-Z2-7]+$", setup.Secret);
        // otpauth URL 内嵌该密钥，authenticator 应用可直接扫码
        Assert.Contains($"secret={setup.Secret}", setup.QrCodeUrl);
        Assert.Equal(10, setup.BackupCodes.Count);
    }

    [Fact]
    public async Task EnableTwoFactor_已启用时再次初始化应拒绝且保留原凭据()
    {
        var repository = new InMemorySecurityRepository();
        var service = new SecurityService(NullLogger<SecurityService>.Instance, Substitute.For<ISettingsService>(), repository);
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();
        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, code));

        var act = () => EnableAsync(service, userId);

        await Assert.ThrowsAsync<InvalidOperationException>(act);
        var stored = await repository.GetTwoFactorAsync(userId);
        Assert.NotNull(stored);
        Assert.True(stored.IsEnabled);
        Assert.Equal(setup.Secret, stored.Secret);
    }

    [Fact]
    public async Task VerifyTwoFactorCode_WithValidTotp_ShouldPass()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);

        // 用 Otp.NET 从服务下发的密钥独立计算当前验证码（模拟 authenticator 应用）
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();

        var result = await service.VerifyTwoFactorCodeAsync(userId, code);

        Assert.True(result);
    }

    [Fact]
    public async Task VerifyTwoFactorCode_WithAnotherUsersCode_ShouldFail()
    {
        // 核心安全属性：验证码必须与用户密钥绑定，异用户的码不能通过
        var service = CreateService();
        var userA = $"totp-a-{Guid.NewGuid():N}";
        var userB = $"totp-b-{Guid.NewGuid():N}";
        var setupA = await EnableAsync(service, userA);
        var setupB = await EnableAsync(service, userB);

        var codeOfA = new Totp(Base32Encoding.ToBytes(setupA.Secret)).ComputeTotp();

        Assert.False(await service.VerifyTwoFactorCodeAsync(userB, codeOfA));
        // 反向同样成立
        var codeOfB = new Totp(Base32Encoding.ToBytes(setupB.Secret)).ComputeTotp();
        Assert.False(await service.VerifyTwoFactorCodeAsync(userA, codeOfB));
    }

    [Fact]
    public async Task VerifyTwoFactorCode_ShouldTolerateClockSkewOfOneStep()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));
        var now = DateTime.UtcNow;

        // 前后各一个时间步（±30 秒）的码应被接受（RFC 6238 网络延迟容差）
        var previous = totp.ComputeTotp(now.AddSeconds(-30));
        var next = totp.ComputeTotp(now.AddSeconds(30));

        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, previous));
        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, next));
    }

    [Fact]
    public async Task VerifyTwoFactorCode_WithCodeTwoStepsAway_ShouldFail()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));

        // 超出 ±1 窗口（60 秒前）必须拒绝
        var stale = totp.ComputeTotp(DateTime.UtcNow.AddSeconds(-60));

        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, stale));
    }

    [Fact]
    public async Task VerifyTwoFactorCode_WithMalformedInput_ShouldFail()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        await EnableAsync(service, userId);

        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, ""));
        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, "abcxyz"));
        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, "12345678"));
    }

    [Fact]
    public async Task VerifyTwoFactorCode_ForUnknownUser_ShouldFail()
    {
        var service = CreateService();
        var setup = await EnableAsync(service, $"totp-{Guid.NewGuid():N}");
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();

        Assert.False(await service.VerifyTwoFactorCodeAsync($"unknown-{Guid.NewGuid():N}", code));
    }

    [Fact]
    public async Task BackupCode_ShouldBeSingleUse()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var backupCode = setup.BackupCodes[0];

        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, backupCode));
        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, backupCode));
    }

    [Fact]
    public async Task FirstSuccessfulVerification_ShouldEnableTwoFactor()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();

        await service.VerifyTwoFactorCodeAsync(userId, code);

        // 同一时间步的验证码已用于首次验证，重放必须拒绝
        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, code));

        // 下一个时间步的新验证码应通过（已启用状态）
        var secondCode = new Totp(Base32Encoding.ToBytes(setup.Secret))
            .ComputeTotp(DateTime.UtcNow.AddSeconds(30));
        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, secondCode));
    }

    [Fact]
    public async Task VerifyTwoFactorCode_SameTimeStep_ShouldBeRejectedAsReplay()
    {
        var service = CreateService();
        var userId = $"totp-{Guid.NewGuid():N}";
        var setup = await EnableAsync(service, userId);
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();

        Assert.True(await service.VerifyTwoFactorCodeAsync(userId, code));
        Assert.False(await service.VerifyTwoFactorCodeAsync(userId, code),
            "同一 TOTP 时间步只能成功一次，否则 ±1 窗口内可重放");
    }
}
