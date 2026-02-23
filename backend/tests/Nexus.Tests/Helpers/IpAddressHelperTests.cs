using System.Net;
using Microsoft.AspNetCore.Http;
using Nexus.API.Helpers;

namespace Nexus.Tests.Helpers;

public class IpAddressHelperTests
{
    [Fact]
    public void GetClientIpAddress_有RemoteIpAddress_返回IP()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        var result = IpAddressHelper.GetClientIpAddress(context);

        Assert.Equal("192.168.1.100", result);
    }

    [Fact]
    public void GetClientIpAddress_IPv6地址_返回IP()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;

        var result = IpAddressHelper.GetClientIpAddress(context);

        Assert.Equal("::1", result);
    }

    [Fact]
    public void GetClientIpAddress_无RemoteIpAddress_返回null()
    {
        var context = new DefaultHttpContext();
        // RemoteIpAddress 默认为 null

        var result = IpAddressHelper.GetClientIpAddress(context);

        Assert.Null(result);
    }

    [Fact]
    public void GetClientIpAddress_不读取XForwardedFor头_防止IP欺骗()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        context.Request.Headers["X-Forwarded-For"] = "1.2.3.4, 5.6.7.8";

        var result = IpAddressHelper.GetClientIpAddress(context);

        // 应返回 RemoteIpAddress（由 ForwardedHeadersMiddleware 安全解析），
        // 而不是直接读取可被伪造的 X-Forwarded-For 头
        Assert.Equal("10.0.0.1", result);
    }
}
