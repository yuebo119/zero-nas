namespace Nexus.API.Middleware;

/// <summary>
/// CSRF Double Submit Cookie 验证中间件
/// 对状态变更请求（POST/PUT/PATCH/DELETE）验证 X-CSRF-Token 头与 Cookie 中的值一致
/// 排除：匿名端点（login/register/refresh/client-errors）和 SignalR Hub
/// </summary>
public class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;

    private const string CsrfCookieName = "nexus_csrf_token";
    private const string CsrfHeaderName = "X-CSRF-Token";

    /// <summary>
    /// 不需要 CSRF 验证的路径前缀
    /// </summary>
    private static readonly string[] ExcludedPaths =
    [
        "/api/v1/auth/login",
        "/api/v1/auth/register",
        "/api/v1/auth/refresh",
        "/api/v1/system/client-errors",
        "/hubs/",
        "/health",
        "/metrics"
    ];

    public CsrfMiddleware(RequestDelegate next, ILogger<CsrfMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 只验证状态变更请求
        var method = context.Request.Method;
        if (method is "GET" or "HEAD" or "OPTIONS")
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value ?? "";

        // 排除的路径不需要 CSRF 验证
        if (IsExcludedPath(path))
        {
            await _next(context);
            return;
        }

        // 如果请求没有认证 Cookie（使用 Authorization header），跳过 CSRF 验证
        // 这保证了纯 API 客户端（非浏览器）的兼容性
        if (!context.Request.Cookies.ContainsKey("nexus_access_token"))
        {
            await _next(context);
            return;
        }

        // Double Submit Cookie 验证
        var cookieToken = context.Request.Cookies[CsrfCookieName];
        var headerToken = context.Request.Headers[CsrfHeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken))
        {
            _logger.LogWarning("CSRF 验证失败: Token 缺失, Path={Path}", path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { success = false, error = new { code = "CSRF_001", message = "CSRF Token 缺失" } });
            return;
        }

        if (!string.Equals(cookieToken, headerToken, StringComparison.Ordinal))
        {
            _logger.LogWarning("CSRF 验证失败: Token 不匹配, Path={Path}", path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { success = false, error = new { code = "CSRF_002", message = "CSRF Token 无效" } });
            return;
        }

        await _next(context);
    }

    private static bool IsExcludedPath(string path)
    {
        foreach (var excluded in ExcludedPaths)
        {
            if (path.StartsWith(excluded, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// CsrfMiddleware 扩展方法
/// </summary>
public static class CsrfMiddlewareExtensions
{
    /// <summary>
    /// 注册 CSRF Double Submit Cookie 验证中间件
    /// 应放在认证中间件之后
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CsrfMiddleware>();
    }
}
