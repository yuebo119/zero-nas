using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 防火墙规则匹配语义测试。
/// 锁定三条行为：Block 命中即拒、存在 Allow 规则时退化为白名单、CIDR 按网段匹配。
/// 原实现用 StartsWith 做「CIDR 匹配」，192.168.1.0/24 会连 192.168.10.5 一起命中，
/// 属于误封。
/// </summary>
public class SecurityServiceFirewallTests
{
    private static (SecurityService Service, ISecurityRepository Repo) Create()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<bool>()).Returns(ci => ci.Arg<bool>());
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<int>()).Returns(ci => ci.Arg<int>());
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<List<string>>()).Returns(ci => ci.Arg<List<string>>());

        var repo = new InMemorySecurityRepository();
        return (new SecurityService(NullLogger<SecurityService>.Instance, settings, repo), repo);
    }

    private static async Task AddRuleAsync(ISecurityRepository repo, FirewallRuleType type, string ip, string? range = null)
    {
        await repo.CreateFirewallRuleAsync(new Core.Entities.FirewallRule
        {
            Name = $"{type}-{ip}",
            Type = type,
            IpAddress = ip,
            IpRange = range,
            IsEnabled = true
        });
    }

    [Fact]
    public async Task 无规则时_默认放行()
    {
        var (service, _) = Create();
        Assert.True(await service.IsIpAllowedAsync("10.0.0.1"));
    }

    [Fact]
    public async Task Block规则命中_拒绝()
    {
        var (service, repo) = Create();
        await AddRuleAsync(repo, FirewallRuleType.Block, "10.0.0.1");

        Assert.False(await service.IsIpAllowedAsync("10.0.0.1"));
        Assert.True(await service.IsIpAllowedAsync("10.0.0.2"));
    }

    [Fact]
    public async Task 通配Block_拒绝所有()
    {
        var (service, repo) = Create();
        await AddRuleAsync(repo, FirewallRuleType.Block, "*");

        Assert.False(await service.IsIpAllowedAsync("192.168.1.1"));
        Assert.False(await service.IsIpAllowedAsync("8.8.8.8"));
    }

    [Fact]
    public async Task 存在Allow规则时_退化为白名单()
    {
        var (service, repo) = Create();
        await AddRuleAsync(repo, FirewallRuleType.Allow, "10.0.0.1");

        Assert.True(await service.IsIpAllowedAsync("10.0.0.1"));
        Assert.False(await service.IsIpAllowedAsync("10.0.0.9"));
    }

    [Fact]
    public async Task CIDR按网段匹配_不误伤相邻网段()
    {
        var (service, repo) = Create();
        await AddRuleAsync(repo, FirewallRuleType.Block, "", "192.168.1.0/24");

        // 网段内拒绝
        Assert.False(await service.IsIpAllowedAsync("192.168.1.55"));
        // 前缀相同但不在网段内：必须放行（旧实现 StartsWith 会误封）
        Assert.True(await service.IsIpAllowedAsync("192.168.10.5"));
        Assert.True(await service.IsIpAllowedAsync("192.168.2.5"));
    }

    [Fact]
    public async Task 新建规则_立即生效()
    {
        var (service, _) = Create();
        Assert.True(await service.IsIpAllowedAsync("10.0.0.7"));

        await service.CreateFirewallRuleAsync(new CreateFirewallRuleRequest
        {
            Name = "block-7",
            Type = FirewallRuleType.Block,
            IpAddress = "10.0.0.7"
        });

        Assert.False(await service.IsIpAllowedAsync("10.0.0.7"));
    }
}
