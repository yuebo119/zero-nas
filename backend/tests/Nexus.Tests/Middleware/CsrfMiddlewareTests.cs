using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.API.Middleware;

namespace Nexus.Tests.Middleware;

public class CsrfMiddlewareTests
{
    private readonly CsrfMiddleware _middleware;
    private bool _nextCalled;

    public CsrfMiddlewareTests()
    {
        var logger = new Mock<ILogger<CsrfMiddleware>>();
        _middleware = new CsrfMiddleware(_ =>
        {
            _nextCalled = true;
            return Task.CompletedTask;
        }, logger.Object);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task 安全方法_跳过CSRF验证(string method)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;

        await _middleware.InvokeAsync(context);

        Assert.True(_nextCalled);
    }

    [Theory]
    [InlineData("/api/v1/auth/login")]
    [InlineData("/api/v1/auth/register")]
    [InlineData("/api/v1/auth/refresh")]
    [InlineData("/api/v1/system/client-errors")]
    [InlineData("/hubs/notification")]
    public async Task 排除路径_跳过CSRF验证(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = path;

        await _middleware.InvokeAsync(context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task 无Cookie认证的请求_跳过CSRF验证()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/files/upload";
        // 不设置 nexus_access_token Cookie

        await _middleware.InvokeAsync(context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task Cookie认证但缺少CSRF_Token_返回403()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/files/upload";
        context.Request.Headers.Cookie = "nexus_access_token=some-jwt-token";

        await _middleware.InvokeAsync(context);

        Assert.False(_nextCalled);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task Cookie与Header的CSRF_Token不匹配_返回403()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/files/upload";
        context.Request.Headers.Cookie = "nexus_access_token=jwt; nexus_csrf_token=token-a";
        context.Request.Headers["X-CSRF-Token"] = "token-b";

        await _middleware.InvokeAsync(context);

        Assert.False(_nextCalled);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task Cookie与Header的CSRF_Token匹配_放行()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/files/upload";
        context.Request.Headers.Cookie = "nexus_access_token=jwt; nexus_csrf_token=valid-token";
        context.Request.Headers["X-CSRF-Token"] = "valid-token";

        await _middleware.InvokeAsync(context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task DELETE请求也需要CSRF验证()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "DELETE";
        context.Request.Path = "/api/v1/files/123";
        context.Request.Headers.Cookie = "nexus_access_token=jwt; nexus_csrf_token=csrf123";
        context.Request.Headers["X-CSRF-Token"] = "csrf123";

        await _middleware.InvokeAsync(context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task PUT请求也需要CSRF验证()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "PUT";
        context.Request.Path = "/api/v1/settings";
        context.Request.Headers.Cookie = "nexus_access_token=jwt";
        // 缺少 CSRF Token

        await _middleware.InvokeAsync(context);

        Assert.False(_nextCalled);
        Assert.Equal(403, context.Response.StatusCode);
    }
}
