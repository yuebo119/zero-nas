using System.Security.Claims;
using Serilog.Context;

namespace Nexus.API.Middleware;

/// <summary>
/// Serilog UserId Enricher 中间件
/// 将当前已认证用户的 UserId 推入 Serilog LogContext，
/// 使所有后续日志自动包含 UserId 属性
/// </summary>
public class UserIdEnricherMiddleware
{
    private readonly RequestDelegate _next;

    public UserIdEnricherMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!string.IsNullOrEmpty(userId))
        {
            using (LogContext.PushProperty("UserId", userId))
            {
                await _next(context);
            }
        }
        else
        {
            await _next(context);
        }
    }
}

/// <summary>
/// UserIdEnricherMiddleware 扩展方法
/// </summary>
public static class UserIdEnricherMiddlewareExtensions
{
    /// <summary>
    /// 注册 UserId 日志富化中间件
    /// 应放在认证中间件之后
    /// </summary>
    public static IApplicationBuilder UseUserIdEnricher(this IApplicationBuilder app)
    {
        return app.UseMiddleware<UserIdEnricherMiddleware>();
    }
}
