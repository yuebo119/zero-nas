namespace Nexus.API.Middleware;

/// <summary>
/// 安全响应头中间件
/// 为所有响应添加安全相关的 HTTP 头，防止常见 Web 攻击
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 防止 MIME 类型嗅探
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";

        // 禁止页面被 iframe 嵌入（防止点击劫持）
        context.Response.Headers["X-Frame-Options"] = "DENY";

        // 现代浏览器不再需要 XSS 过滤器，设为 0 避免旧版浏览器误伤
        context.Response.Headers["X-XSS-Protection"] = "0";

        // 控制 Referer 头的发送策略
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // 限制浏览器功能访问
        context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        // CSP: API 服务仅设置 frame-ancestors 防止被嵌入
        // 注意：connect-src 等指令不应由 API 响应设置，否则会阻止前端跨域请求
        context.Response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";

        await _next(context);
    }
}

/// <summary>
/// SecurityHeadersMiddleware 扩展方法
/// </summary>
public static class SecurityHeadersMiddlewareExtensions
{
    /// <summary>
    /// 注册安全响应头中间件
    /// 应放在管道最前端（ErrorMiddleware 之后）
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SecurityHeadersMiddleware>();
    }
}
