namespace Nexus.API.Middleware;

/// <summary>
/// 安全响应头中间件
/// 为所有响应添加安全相关的 HTTP 头，防止常见 Web 攻击
/// </summary>
public class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment env)
{
    private readonly RequestDelegate _next = next;
    private readonly bool _isProduction = env.IsProduction();

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // 防止 MIME 类型嗅探
        headers["X-Content-Type-Options"] = "nosniff";

        // 禁止第三方站点嵌入（防止点击劫持）。
        // SAMEORIGIN 而非 DENY：文件 PDF 预览走同源 iframe（前端 Next 代理 /api/v1），
        // DENY 会连自己的预览页一起拦掉。
        headers["X-Frame-Options"] = "SAMEORIGIN";

        // 现代浏览器不再需要 XSS 过滤器，设为 0 避免旧版浏览器误伤
        headers["X-XSS-Protection"] = "0";

        // 控制 Referer 头的发送策略
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // 限制浏览器功能访问
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        // CSP: API 服务仅设置 frame-ancestors 防止被第三方嵌入；
        // 同源 iframe 需要放行（PDF 预览）。connect-src 等指令不应由 API 响应设置。
        headers["Content-Security-Policy"] = "frame-ancestors 'self'";

        // 跨源隔离策略：防止跨源窗口引用和资源泄漏
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        // HSTS：生产环境强制 HTTPS（max-age=1年，含子域名）
        if (_isProduction)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }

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
