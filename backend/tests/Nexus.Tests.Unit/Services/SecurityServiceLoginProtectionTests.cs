using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// SecurityService 登录保护测试
/// 锁定「系统设置为单一事实源」的改造：改造前策略存进程内静态字段，
/// 安全中心面板改了重启即丢，且 AuthService 根本不读它（用户感知：改了不生效）。
/// </summary>
public class SecurityServiceLoginProtectionTests
{
    private readonly ISettingsService _settingsService;
    private readonly SecurityService _service;

    public SecurityServiceLoginProtectionTests()
    {
        // 未配置的键返回其默认值（模拟“数据库里没有这条设置”）
        _settingsService = Substitute.For<ISettingsService>();
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<bool>())
            .Returns(ci => ci.Arg<bool>());
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<int>())
            .Returns(ci => ci.Arg<int>());
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<List<string>>())
            .Returns(ci => ci.Arg<List<string>>());
        _service = new SecurityService(
            NullLogger<SecurityService>.Instance,
            _settingsService,
            new InMemorySecurityRepository());
    }

    /// <summary>未配置任何键时返回历史默认值（与改造前的静态默认一致）</summary>
    [Fact]
    public async Task GetLoginProtection_WithoutStoredSettings_ShouldReturnHistoricalDefaults()
    {
        var result = await _service.GetLoginProtectionAsync();

        Assert.True(result.IsEnabled);
        Assert.Equal(5, result.MaxFailedAttempts);
        Assert.Equal(15, result.LockoutDurationMinutes);
        Assert.False(result.IpWhitelistEnabled);
        Assert.False(result.CaptchaEnabled);
        Assert.Equal(3, result.CaptchaThreshold);
    }

    /// <summary>更新必须落库（SetSettingAsync），而不是只改内存字段</summary>
    [Fact]
    public async Task UpdateLoginProtection_ShouldPersistAllFieldsToSettings()
    {
        var request = new UpdateLoginProtectionRequest
        {
            IsEnabled = true,
            MaxFailedAttempts = 8,
            LockoutDurationMinutes = 30,
            IpWhitelistEnabled = true,
            IpWhitelist = new List<string> { "192.168.1.10" },
            CaptchaEnabled = true,
            CaptchaThreshold = 5,
        };

        var result = await _service.UpdateLoginProtectionAsync(request);

        Assert.Equal(8, result.MaxFailedAttempts);
        Assert.Equal(30, result.LockoutDurationMinutes);
        Assert.Equal(5, result.CaptchaThreshold);

        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.MaxLoginAttempts, 8);
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.LockoutDuration, 30);
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.LoginProtectionEnabled, true);
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.CaptchaThreshold, 5);
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.IpWhitelistEnabled, true);
    }

    /// <summary>请求中为 null 的字段保持原值（合并语义，前端可只提交变化的字段）</summary>
    [Fact]
    public async Task UpdateLoginProtection_NullFields_ShouldKeepStoredValues()
    {
        _settingsService.GetSettingAsync(SystemSettingKeys.MaxLoginAttempts, Arg.Any<int>()).Returns(9);
        _settingsService.GetSettingAsync(SystemSettingKeys.LockoutDuration, Arg.Any<int>()).Returns(45);

        var result = await _service.UpdateLoginProtectionAsync(
            new UpdateLoginProtectionRequest { CaptchaEnabled = true });

        Assert.Equal(9, result.MaxFailedAttempts);
        Assert.Equal(45, result.LockoutDurationMinutes);
        Assert.True(result.CaptchaEnabled);
    }
}
