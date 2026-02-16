using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexus.Core.Configuration;

namespace Nexus.API.Middleware;

/// <summary>
/// Metrics 端点 API Key 认证中间件
/// 仅对 /metrics 路径生效，支持以下认证方式（按优先级）：
/// 1. Authorization: Bearer &lt;api-key&gt; — API Key 匹配
/// 2. Authorization: Bearer &lt;jwt&gt; — 有效的管理员 JWT Token
/// 3. ?api_key=&lt;key&gt; 查询参数 — API Key 匹配
/// 当 API Key 未配置时，仅接受管理员 JWT
/// </summary>
public class MetricsApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<MetricsApiKeyMiddleware> _logger;

    /// <summary>
    /// 需要保护的路径前缀
    /// </summary>
    private const string MetricsPathPrefix = "/metrics";

    public MetricsApiKeyMiddleware(
        RequestDelegate next,
        ILogger<MetricsApiKeyMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// 中间件执行方法
    /// 仅拦截 /metrics 路径的请求，其他路径直接放行
    /// </summary>
    public async Task InvokeAsync(
        HttpContext context,
        IOptionsMonitor<ObservabilityOptions> observabilityOptions,
        IOptionsMonitor<JwtSettings> jwtSettings)
    {
        // 仅对 /metrics 路径生效
        var path = context.Request.Path.Value ?? "";
        if (!path.StartsWith(MetricsPathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var options = observabilityOptions.CurrentValue;
        var jwt = jwtSettings.CurrentValue;
        var configuredApiKey = options.MetricsApiKey;
        var hasConfiguredApiKey = !string.IsNullOrWhiteSpace(configuredApiKey);

        // 1. 检查 Authorization: Bearer <token> 头部
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(authHeader) &&
            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader["Bearer ".Length..].Trim();

            if (!string.IsNullOrEmpty(token))
            {
                // 1a. 检查是否匹配配置的 API Key
                if (hasConfiguredApiKey &&
                    string.Equals(token, configuredApiKey, StringComparison.Ordinal))
                {
                    _logger.LogDebug("Metrics 端点通过 API Key（Bearer）认证成功");
                    await _next(context);
                    return;
                }

                // 1b. 检查是否为有效的管理员 JWT Token
                if (IsValidAdminJwt(token, jwt))
                {
                    _logger.LogDebug("Metrics 端点通过管理员 JWT 认证成功");
                    await _next(context);
                    return;
                }
            }
        }

        // 2. 检查 ?api_key=<key> 查询参数
        if (hasConfiguredApiKey &&
            context.Request.Query.TryGetValue("api_key", out var queryApiKey) &&
            !string.IsNullOrEmpty(queryApiKey) &&
            string.Equals(queryApiKey.ToString(), configuredApiKey, StringComparison.Ordinal))
        {
            _logger.LogDebug("Metrics 端点通过 API Key（查询参数）认证成功");
            await _next(context);
            return;
        }

        // 3. 未通过任何认证方式，返回 401
        _logger.LogWarning("Metrics 端点认证失败，请求来源: {RemoteIp}",
            context.Connection.RemoteIpAddress);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync("Unauthorized");
    }

    /// <summary>
    /// 验证 JWT Token 是否为有效的管理员 Token
    /// 使用与 Program.cs 中相同的验证参数
    /// </summary>
    /// <param name="token">JWT Token 字符串</param>
    /// <param name="jwtSettings">JWT 配置</param>
    /// <returns>是否为有效的管理员 JWT</returns>
    private bool IsValidAdminJwt(string token, JwtSettings jwtSettings)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(jwtSettings.Secret);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = tokenHandler.ValidateToken(token, validationParameters, out _);

            // 检查是否具有 Admin 角色
            return principal.HasClaim(ClaimTypes.Role, "Admin");
        }
        catch (Exception ex)
        {
            // JWT 验证失败（过期、签名无效等）不记录为错误，仅 Debug 级别
            _logger.LogDebug(ex, "JWT Token 验证失败");
            return false;
        }
    }
}

/// <summary>
/// MetricsApiKeyMiddleware 扩展方法
/// </summary>
public static class MetricsApiKeyMiddlewareExtensions
{
    /// <summary>
    /// 注册 Metrics 端点 API Key 认证中间件
    /// 应放在认证中间件之后，Prometheus 端点映射之前
    /// </summary>
    /// <param name="app">应用程序构建器</param>
    /// <returns>应用程序构建器</returns>
    public static IApplicationBuilder UseMetricsApiKeyAuth(this IApplicationBuilder app)
    {
        return app.UseMiddleware<MetricsApiKeyMiddleware>();
    }
}
