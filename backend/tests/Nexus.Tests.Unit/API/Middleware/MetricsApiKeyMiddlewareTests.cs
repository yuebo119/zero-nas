using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexus.API.Middleware;
using Nexus.Core.Configuration;

namespace Nexus.Tests.Unit.API.Middleware;

/// <summary>
/// MetricsApiKeyMiddleware 单元测试
/// 验证 Metrics 端点 API Key 认证中间件的核心逻辑：
/// - 仅对 /metrics 路径生效
/// - Bearer API Key 认证
/// - 管理员 JWT Token 认证
/// - 查询参数 api_key 认证
/// - API Key 未配置时仅接受管理员 JWT
/// - 未认证返回 401
/// </summary>
public class MetricsApiKeyMiddlewareTests
{
    private readonly ILogger<MetricsApiKeyMiddleware> _logger;

    // 测试用 JWT 配置
    private const string TestSecret = "ThisIsATestSecretKeyThatIsLongEnoughForHS256Algorithm!";
    private const string TestIssuer = "nexus-test";
    private const string TestAudience = "nexus-test-audience";
    private const string TestApiKey = "test-metrics-api-key-12345";

    public MetricsApiKeyMiddlewareTests()
    {
        _logger = Substitute.For<ILogger<MetricsApiKeyMiddleware>>();
    }

    /// <summary>
    /// 创建 HttpContext
    /// </summary>
    private static DefaultHttpContext CreateHttpContext(
        string path = "/metrics",
        string? authorizationHeader = null,
        string? queryApiKey = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (authorizationHeader != null)
        {
            context.Request.Headers.Authorization = authorizationHeader;
        }

        if (queryApiKey != null)
        {
            context.Request.QueryString = new QueryString($"?api_key={queryApiKey}");
        }

        return context;
    }

    /// <summary>
    /// 创建 ObservabilityOptions Monitor
    /// </summary>
    private static IOptionsMonitor<ObservabilityOptions> CreateObservabilityOptions(
        string? metricsApiKey = TestApiKey)
    {
        var options = new ObservabilityOptions { MetricsApiKey = metricsApiKey };
        var monitor = Substitute.For<IOptionsMonitor<ObservabilityOptions>>();
        monitor.CurrentValue.Returns(options);
        return monitor;
    }

    /// <summary>
    /// 创建 JwtSettings Monitor
    /// </summary>
    private static IOptionsMonitor<JwtSettings> CreateJwtSettings()
    {
        var settings = new JwtSettings
        {
            Secret = TestSecret,
            Issuer = TestIssuer,
            Audience = TestAudience
        };
        var monitor = Substitute.For<IOptionsMonitor<JwtSettings>>();
        monitor.CurrentValue.Returns(settings);
        return monitor;
    }

    /// <summary>
    /// 生成有效的管理员 JWT Token
    /// </summary>
    private static string GenerateAdminJwt()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "admin-user-id"),
            new Claim(ClaimTypes.Name, "admin"),
            new Claim(ClaimTypes.Role, "Admin")
        };

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// 生成有效的普通用户 JWT Token（非管理员）
    /// </summary>
    private static string GenerateUserJwt()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "normal-user-id"),
            new Claim(ClaimTypes.Name, "user"),
            new Claim(ClaimTypes.Role, "User")
        };

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// 生成已过期的管理员 JWT Token
    /// </summary>
    private static string GenerateExpiredAdminJwt()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "admin-user-id"),
            new Claim(ClaimTypes.Name, "admin"),
            new Claim(ClaimTypes.Role, "Admin")
        };

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(-1), // 已过期
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // ========================================
    // 非 /metrics 路径 — 直接放行
    // ========================================

    [Theory]
    [InlineData("/api/v1/files")]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/api/v1/users")]
    [InlineData("/")]
    public async Task InvokeAsync_非Metrics路径_应直接放行(string path)
    {
        // Arrange
        var context = CreateHttpContext(path: path);
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("非 /metrics 路径应直接放行");
    }

    // ========================================
    // Bearer API Key 认证
    // ========================================

    [Fact]
    public async Task InvokeAsync_正确的BearerApiKey_应放行()
    {
        // Arrange
        var context = CreateHttpContext(authorizationHeader: $"Bearer {TestApiKey}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("正确的 API Key 应放行");
    }

    [Fact]
    public async Task InvokeAsync_错误的BearerApiKey且非有效JWT_应返回401()
    {
        // Arrange
        var context = CreateHttpContext(authorizationHeader: "Bearer wrong-api-key");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("错误的 API Key 不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    // ========================================
    // 管理员 JWT Token 认证
    // ========================================

    [Fact]
    public async Task InvokeAsync_有效的管理员JWT_应放行()
    {
        // Arrange
        var adminJwt = GenerateAdminJwt();
        var context = CreateHttpContext(authorizationHeader: $"Bearer {adminJwt}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("有效的管理员 JWT 应放行");
    }

    [Fact]
    public async Task InvokeAsync_普通用户JWT_应返回401()
    {
        // Arrange
        var userJwt = GenerateUserJwt();
        var context = CreateHttpContext(authorizationHeader: $"Bearer {userJwt}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("普通用户 JWT 不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_过期的管理员JWT_应返回401()
    {
        // Arrange
        var expiredJwt = GenerateExpiredAdminJwt();
        var context = CreateHttpContext(authorizationHeader: $"Bearer {expiredJwt}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("过期的 JWT 不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    // ========================================
    // 查询参数 api_key 认证
    // ========================================

    [Fact]
    public async Task InvokeAsync_正确的查询参数ApiKey_应放行()
    {
        // Arrange
        var context = CreateHttpContext(queryApiKey: TestApiKey);
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("正确的查询参数 API Key 应放行");
    }

    [Fact]
    public async Task InvokeAsync_错误的查询参数ApiKey_应返回401()
    {
        // Arrange
        var context = CreateHttpContext(queryApiKey: "wrong-key");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("错误的查询参数 API Key 不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    // ========================================
    // API Key 未配置 — 仅接受管理员 JWT
    // ========================================

    [Fact]
    public async Task InvokeAsync_ApiKey未配置_管理员JWT_应放行()
    {
        // Arrange
        var adminJwt = GenerateAdminJwt();
        var context = CreateHttpContext(authorizationHeader: $"Bearer {adminJwt}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act — API Key 为 null
        await middleware.InvokeAsync(context, CreateObservabilityOptions(metricsApiKey: null), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("API Key 未配置时，管理员 JWT 应放行");
    }

    [Fact]
    public async Task InvokeAsync_ApiKey未配置_无认证_应返回401()
    {
        // Arrange
        var context = CreateHttpContext();
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(metricsApiKey: null), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("API Key 未配置且无认证时应返回 401");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_ApiKey未配置_查询参数ApiKey_应返回401()
    {
        // Arrange — 即使提供了查询参数，但 API Key 未配置，查询参数无效
        var context = CreateHttpContext(queryApiKey: "some-key");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(metricsApiKey: null), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("API Key 未配置时，查询参数不应生效");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_ApiKey为空字符串_管理员JWT_应放行()
    {
        // Arrange
        var adminJwt = GenerateAdminJwt();
        var context = CreateHttpContext(authorizationHeader: $"Bearer {adminJwt}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act — API Key 为空字符串，等同于未配置
        await middleware.InvokeAsync(context, CreateObservabilityOptions(metricsApiKey: ""), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeTrue("API Key 为空字符串时，管理员 JWT 应放行");
    }

    // ========================================
    // 无认证信息
    // ========================================

    [Fact]
    public async Task InvokeAsync_无任何认证信息_应返回401()
    {
        // Arrange
        var context = CreateHttpContext();
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("无认证信息应返回 401");
        context.Response.StatusCode.Should().Be(401);
    }

    // ========================================
    // 认证优先级测试
    // ========================================

    [Fact]
    public async Task InvokeAsync_BearerApiKey优先于查询参数_应通过Bearer认证()
    {
        // Arrange — 同时提供 Bearer API Key 和查询参数（错误的）
        var context = CreateHttpContext(
            authorizationHeader: $"Bearer {TestApiKey}",
            queryApiKey: "wrong-key");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert — Bearer API Key 正确，应放行
        nextCalled.Should().BeTrue("Bearer API Key 优先级高于查询参数");
    }

    [Fact]
    public async Task InvokeAsync_Bearer无效但查询参数正确_应通过查询参数认证()
    {
        // Arrange — Bearer 头部为无效值，但查询参数正确
        var context = CreateHttpContext(
            authorizationHeader: "Bearer invalid-token",
            queryApiKey: TestApiKey);
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert — 查询参数正确，应放行
        nextCalled.Should().BeTrue("Bearer 无效时应回退到查询参数认证");
    }

    // ========================================
    // 边界情况
    // ========================================

    [Fact]
    public async Task InvokeAsync_Bearer头部无Token值_应返回401()
    {
        // Arrange — "Bearer " 后面没有值
        var context = CreateHttpContext(authorizationHeader: "Bearer ");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("空 Bearer Token 不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_非Bearer认证方案_应返回401()
    {
        // Arrange — 使用 Basic 认证方案
        var context = CreateHttpContext(authorizationHeader: "Basic dXNlcjpwYXNz");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("非 Bearer 认证方案不应放行");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_Metrics子路径_也应拦截()
    {
        // Arrange — /metrics 的子路径也应被拦截
        var context = CreateHttpContext(path: "/metrics/something");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("/metrics 子路径也应被拦截");
        context.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvokeAsync_ApiKey区分大小写_不同大小写应返回401()
    {
        // Arrange — API Key 比较应区分大小写
        var context = CreateHttpContext(
            authorizationHeader: $"Bearer {TestApiKey.ToUpperInvariant()}");
        var nextCalled = false;
        var middleware = new MetricsApiKeyMiddleware(
            next: _ => { nextCalled = true; return Task.CompletedTask; },
            logger: _logger);

        // Act
        await middleware.InvokeAsync(context, CreateObservabilityOptions(), CreateJwtSettings());

        // Assert
        nextCalled.Should().BeFalse("API Key 比较应区分大小写");
        context.Response.StatusCode.Should().Be(401);
    }

    // ========================================
    // 扩展方法测试
    // ========================================

    [Fact]
    public void UseMetricsApiKeyAuth_应注册中间件()
    {
        // Arrange
        var appBuilder = Substitute.For<IApplicationBuilder>();
        appBuilder.Use(Arg.Any<Func<RequestDelegate, RequestDelegate>>())
            .Returns(appBuilder);

        // Act
        var result = appBuilder.UseMetricsApiKeyAuth();

        // Assert
        result.Should().BeSameAs(appBuilder);
    }
}
