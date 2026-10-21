using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.API.Middleware;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.API.Middleware;

/// <summary>
/// IP 防火墙中间件测试。
/// 背景：IsIpAllowedAsync 此前零调用，规则建了不生效。
/// 这里锁定「被拒的 IP 不进业务管道」与「组件故障 fail-open」两条契约。
/// </summary>
public class IpFirewallMiddlewareTests
{
    private sealed class Harness
    {
        public bool NextCalled { get; private set; }
        public IpFirewallMiddleware Middleware { get; }

        public Harness()
        {
            Middleware = new IpFirewallMiddleware(_ =>
            {
                NextCalled = true;
                return Task.CompletedTask;
            }, NullLogger<IpFirewallMiddleware>.Instance);
        }
    }

    private static DefaultHttpContext ContextFor(IPAddress? ip, string path = "/api/v1/files")
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = ip;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    [Fact]
    public async Task 规则拒绝时_返回403且不进入后续管道()
    {
        var harness = new Harness();
        var security = Substitute.For<ISecurityService>();
        security.IsLoginAllowedAsync("10.1.2.3", Arg.Any<CancellationToken>())
            .Returns(false);

        var context = ContextFor(IPAddress.Parse("10.1.2.3"));

        await harness.Middleware.InvokeAsync(context, security);

        Assert.False(harness.NextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task 规则放行时_进入后续管道()
    {
        var harness = new Harness();
        var security = Substitute.For<ISecurityService>();
        security.IsLoginAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await harness.Middleware.InvokeAsync(ContextFor(IPAddress.Parse("10.1.2.4")), security);

        Assert.True(harness.NextCalled);
    }

    [Fact]
    public async Task 安全服务异常时_放行避免全站不可用()
    {
        var harness = new Harness();
        var security = Substitute.For<ISecurityService>();
        security.IsLoginAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<bool>>(_ => throw new InvalidOperationException("db down"));

        await harness.Middleware.InvokeAsync(ContextFor(IPAddress.Parse("10.1.2.5")), security);

        Assert.True(harness.NextCalled);
    }

    [Fact]
    public async Task 健康检查路径_豁免校验()
    {
        var harness = new Harness();
        var security = Substitute.For<ISecurityService>();

        await harness.Middleware.InvokeAsync(ContextFor(IPAddress.Parse("10.1.2.6"), "/health/live"), security);

        Assert.True(harness.NextCalled);
        await security.DidNotReceive().IsLoginAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task 无来源IP时_放行()
    {
        var harness = new Harness();
        var security = Substitute.For<ISecurityService>();

        await harness.Middleware.InvokeAsync(ContextFor(null), security);

        Assert.True(harness.NextCalled);
    }
}
