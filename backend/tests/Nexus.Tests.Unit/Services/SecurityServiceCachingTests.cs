using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// SecurityService 请求链路缓存测试。
/// 背景：IpFirewallMiddleware 每个请求调用 IsIpAllowedAsync、JWT 校验对每个带 sid
/// 的请求调用 IsSessionValidAsync，两者原实现都直查 SQLite，等于每个请求两次数据库往返。
/// 这里锁定「命中缓存不查库」与「变更/撤销显式失效」两条不变量。
/// </summary>
public class SecurityServiceCachingTests
{
    private readonly ISettingsService _settingsService;

    public SecurityServiceCachingTests()
    {
        _settingsService = Substitute.For<ISettingsService>();
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<bool>())
            .Returns(ci => ci.Arg<bool>());
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<int>())
            .Returns(ci => ci.Arg<int>());
        _settingsService.GetSettingAsync(Arg.Any<string>(), Arg.Any<List<string>>())
            .Returns(ci => ci.Arg<List<string>>());
    }

    private SecurityService CreateService(ISecurityRepository repository, IMemoryCache cache) => new(
        NullLogger<SecurityService>.Instance,
        _settingsService,
        repository,
        null,
        cache);

    [Fact]
    public async Task IsIpAllowed_命中规则缓存后不重复查库_创建规则显式失效()
    {
        var repository = Substitute.For<ISecurityRepository>();
        repository.GetEnabledFirewallRulesAsync(Arg.Any<CancellationToken>())
            .Returns(new List<FirewallRule>());
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(repository, cache);

        (await service.IsIpAllowedAsync("10.0.0.1")).Should().BeTrue();
        (await service.IsIpAllowedAsync("10.0.0.2")).Should().BeTrue();
        await repository.Received(1).GetEnabledFirewallRulesAsync(Arg.Any<CancellationToken>());

        await service.CreateFirewallRuleAsync(new CreateFirewallRuleRequest
        {
            Name = "block-test",
            Type = FirewallRuleType.Block,
            IpAddress = "10.0.0.3"
        });
        await service.IsIpAllowedAsync("10.0.0.2");

        await repository.Received(2).GetEnabledFirewallRulesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IsSessionValid_命中正缓存后不重复查库_终止会话显式失效()
    {
        var session = new ActiveSession
        {
            Id = "sid-cache-1",
            UserId = "uid-cache-1",
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        var repository = Substitute.For<ISecurityRepository>();
        repository.GetSessionAsync("sid-cache-1", Arg.Any<CancellationToken>())
            .Returns(session, session, (ActiveSession?)null);
        repository.DeleteSessionAsync("sid-cache-1", "uid-cache-1", Arg.Any<CancellationToken>())
            .Returns(true);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(repository, cache);

        (await service.IsSessionValidAsync("sid-cache-1", "uid-cache-1")).Should().BeTrue();
        (await service.IsSessionValidAsync("sid-cache-1", "uid-cache-1")).Should().BeTrue();
        await repository.Received(1).GetSessionAsync("sid-cache-1", Arg.Any<CancellationToken>());

        await service.TerminateSessionAsync("sid-cache-1", "uid-cache-1");
        (await service.IsSessionValidAsync("sid-cache-1", "uid-cache-1")).Should().BeFalse();
        // 第 1 次：首次校验；第 2 次：TerminateSessionAsync 读会话；第 3 次：失效后重新校验
        await repository.Received(3).GetSessionAsync("sid-cache-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TerminateAllSessions_递增会话版本_使该用户所有旧正缓存立即失效()
    {
        var session = new ActiveSession
        {
            Id = "sid-cache-2",
            UserId = "uid-cache-2",
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        var repository = Substitute.For<ISecurityRepository>();
        repository.GetSessionAsync("sid-cache-2", Arg.Any<CancellationToken>())
            .Returns(session, (ActiveSession?)null);
        repository.DeleteAllSessionsAsync("uid-cache-2", null, Arg.Any<CancellationToken>())
            .Returns(1);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(repository, cache);

        (await service.IsSessionValidAsync("sid-cache-2", "uid-cache-2")).Should().BeTrue();
        (await service.IsSessionValidAsync("sid-cache-2", "uid-cache-2")).Should().BeTrue();
        await repository.Received(1).GetSessionAsync("sid-cache-2", Arg.Any<CancellationToken>());

        await service.TerminateAllSessionsAsync("uid-cache-2");

        (await service.IsSessionValidAsync("sid-cache-2", "uid-cache-2")).Should().BeFalse();
        await repository.Received(2).GetSessionAsync("sid-cache-2", Arg.Any<CancellationToken>());
    }
}
