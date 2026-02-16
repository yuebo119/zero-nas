using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Nexus.API.Middleware;
using Nexus.Core.Interfaces;

namespace Nexus.Tests.Unit.API.Middleware;

/// <summary>
/// MetricsMiddleware 单元测试
/// 验证指标收集中间件的核心逻辑：
/// - 活跃请求计数的递增/递减
/// - 请求指标的正确记录（方法、路径模板、状态码、耗时）
/// - 内部端点的排除逻辑
/// - 异常场景下的正确行为
/// </summary>
public class MetricsMiddlewareTests
{
    private readonly IMetricsService _metricsService;
    private readonly ILogger<MetricsMiddleware> _logger;

    public MetricsMiddlewareTests()
    {
        _metricsService = Substitute.For<IMetricsService>();
        _logger = Substitute.For<ILogger<MetricsMiddleware>>();
    }

    /// <summary>
    /// 创建带有路由端点的 HttpContext
    /// </summary>
    private static DefaultHttpContext CreateHttpContext(
        string method = "GET",
        string path = "/api/v1/files",
        string? routeTemplate = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.StatusCode = 200;

        // 如果提供了路由模板，设置端点元数据
        if (routeTemplate != null)
        {
            var routePattern = RoutePatternFactory.Parse(routeTemplate);
            var endpoint = new RouteEndpoint(
                requestDelegate: _ => Task.CompletedTask,
                routePattern: routePattern,
                order: 0,
                metadata: new EndpointMetadataCollection(),
                displayName: "TestEndpoint");
            context.SetEndpoint(endpoint);
        }

        return context;
    }

    [Fact]
    public async Task InvokeAsync_正常请求_应递增并递减活跃请求计数()
    {
        // Arrange
        var context = CreateHttpContext(routeTemplate: "/api/v1/files");
        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert
        _metricsService.Received(1).IncrementActiveRequests();
        _metricsService.Received(1).DecrementActiveRequests();
    }

    [Fact]
    public async Task InvokeAsync_请求处理异常_仍应递减活跃请求计数并记录指标()
    {
        // Arrange
        var context = CreateHttpContext(routeTemplate: "/api/v1/files");
        var middleware = new MetricsMiddleware(
            next: _ => throw new InvalidOperationException("测试异常"),
            logger: _logger);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => middleware.InvokeAsync(context, _metricsService));

        // 即使异常也应递减活跃请求计数
        _metricsService.Received(1).IncrementActiveRequests();
        _metricsService.Received(1).DecrementActiveRequests();
        // 即使异常也应记录请求指标
        _metricsService.Received(1).RecordHttpRequest(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>());
    }

    [Fact]
    public async Task InvokeAsync_正常请求_应记录正确的方法和路径模板()
    {
        // Arrange
        var context = CreateHttpContext(
            method: "POST",
            path: "/api/v1/files/abc-123",
            routeTemplate: "/api/v1/files/{id}");
        context.Response.StatusCode = 201;

        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert - 应使用路由模板而非具体路径
        _metricsService.Received(1).RecordHttpRequest(
            "POST",
            "/api/v1/files/{id}",
            201,
            Arg.Any<double>());
    }

    [Fact]
    public async Task InvokeAsync_无路由端点_路径应为unknown()
    {
        // Arrange - 不设置路由端点（模拟 404 场景）
        var context = CreateHttpContext(
            method: "GET",
            path: "/nonexistent/path");

        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert - 无法获取路由模板时应使用 "unknown"
        _metricsService.Received(1).RecordHttpRequest(
            "GET",
            "unknown",
            Arg.Any<int>(),
            Arg.Any<double>());
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/health/live")]
    [InlineData("/health/startup")]
    [InlineData("/metrics")]
    public async Task InvokeAsync_内部端点_应跳过指标记录(string path)
    {
        // Arrange
        var context = CreateHttpContext(path: path);
        var nextCalled = false;
        var middleware = new MetricsMiddleware(
            next: _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert - 应调用 next 但不记录指标
        nextCalled.Should().BeTrue("内部端点仍应正常处理请求");
        _metricsService.DidNotReceive().IncrementActiveRequests();
        _metricsService.DidNotReceive().DecrementActiveRequests();
        _metricsService.DidNotReceive().RecordHttpRequest(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>());
    }

    [Theory]
    [InlineData("/api/v1/files")]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/auth/login")]
    public async Task InvokeAsync_业务端点_应记录指标(string path)
    {
        // Arrange
        var context = CreateHttpContext(path: path, routeTemplate: path);
        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert
        _metricsService.Received(1).RecordHttpRequest(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>());
    }

    [Fact]
    public async Task InvokeAsync_耗时应为正数()
    {
        // Arrange
        var context = CreateHttpContext(routeTemplate: "/api/v1/files");
        var middleware = new MetricsMiddleware(
            next: async _ => await Task.Delay(10), // 模拟一些处理时间
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert - 耗时应大于 0
        _metricsService.Received(1).RecordHttpRequest(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Is<double>(d => d > 0));
    }

    [Fact]
    public async Task InvokeAsync_应正确记录响应状态码()
    {
        // Arrange
        var context = CreateHttpContext(routeTemplate: "/api/v1/files");
        var middleware = new MetricsMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = 404;
                return Task.CompletedTask;
            },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert
        _metricsService.Received(1).RecordHttpRequest(
            Arg.Any<string>(),
            Arg.Any<string>(),
            404,
            Arg.Any<double>());
    }

    [Fact]
    public async Task InvokeAsync_指标记录异常_不应影响请求处理()
    {
        // Arrange
        var context = CreateHttpContext(routeTemplate: "/api/v1/files");
        _metricsService
            .When(x => x.RecordHttpRequest(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>()))
            .Do(_ => throw new Exception("指标记录失败"));

        var nextCalled = false;
        var middleware = new MetricsMiddleware(
            next: _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            logger: _logger);

        // Act - 不应抛出异常
        await middleware.InvokeAsync(context, _metricsService);

        // Assert
        nextCalled.Should().BeTrue("指标记录失败不应影响请求处理");
        // DecrementActiveRequests 应在 RecordHttpRequest 之前被调用，所以应该成功
        _metricsService.Received(1).DecrementActiveRequests();
    }

    [Fact]
    public async Task InvokeAsync_路由模板不以斜杠开头_应自动添加()
    {
        // Arrange
        var context = CreateHttpContext(
            path: "/api/v1/files",
            routeTemplate: "api/v1/files");

        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert - 路径应以 / 开头
        _metricsService.Received(1).RecordHttpRequest(
            Arg.Any<string>(),
            Arg.Is<string>(p => p.StartsWith("/")),
            Arg.Any<int>(),
            Arg.Any<double>());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    public async Task InvokeAsync_各种HTTP方法_应正确记录(string method)
    {
        // Arrange
        var context = CreateHttpContext(method: method, routeTemplate: "/api/v1/files");
        var middleware = new MetricsMiddleware(
            next: _ => Task.CompletedTask,
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, _metricsService);

        // Assert
        _metricsService.Received(1).RecordHttpRequest(
            method,
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<double>());
    }
}
