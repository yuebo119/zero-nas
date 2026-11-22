using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Moq;
using Nexus.API.Middleware;

namespace Nexus.Tests.Middleware;

public class SecurityHeadersMiddlewareTests
{
    // 中间件构造函数需要 IWebHostEnvironment（HSTS 等按环境区分）；这些用例只验证
    // 通用安全头，用非开发环境的 mock 即可
    private static SecurityHeadersMiddleware CreateMiddleware(RequestDelegate next) =>
        new(next, Mock.Of<IWebHostEnvironment>(e => e.EnvironmentName == "Production"));

    [Fact]
    public async Task 应添加XContentTypeOptions头()
    {
        var context = new DefaultHttpContext();
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
    }

    [Fact]
    public async Task 应添加XFrameOptions头()
    {
        var context = new DefaultHttpContext();
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        // SAMEORIGIN：PDF 预览是同源 iframe；DENY 会把自家预览页一起拦掉
        Assert.Equal("SAMEORIGIN", context.Response.Headers["X-Frame-Options"]);
    }

    [Fact]
    public async Task 应添加ReferrerPolicy头()
    {
        var context = new DefaultHttpContext();
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("strict-origin-when-cross-origin", context.Response.Headers["Referrer-Policy"]);
    }

    [Fact]
    public async Task 应添加PermissionsPolicy头()
    {
        var context = new DefaultHttpContext();
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("camera=(), microphone=(), geolocation=()", context.Response.Headers["Permissions-Policy"]);
    }

    [Fact]
    public async Task 应添加ContentSecurityPolicy头()
    {
        var context = new DefaultHttpContext();
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Contains("frame-ancestors 'self'", context.Response.Headers["Content-Security-Policy"].ToString());
    }

    [Fact]
    public async Task 应调用下一个中间件()
    {
        var context = new DefaultHttpContext();
        var nextCalled = false;
        var middleware = CreateMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }
}
