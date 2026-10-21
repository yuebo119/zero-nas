using Nexus.Core.Interfaces;

namespace Nexus.API.Middleware;

/// <summary>
/// IP 防火墙中间件。
/// 背景：SecurityService.IsIpAllowedAsync 此前没有任何调用点，管理员配置的
/// Block / Allow 规则完全不生效，安全中心的防火墙面板等于装饰。
///
/// 设计取舍：
/// - 放在认证之前：被阻断的 IP 不应有机会尝试登录或消耗认证资源。
/// - 健康检查探针豁免：运维需要在被误封时仍能看到存活状态，且探针不泄露业务数据。
/// - 规则查询走 SecurityService 内部 30 秒快照缓存，正常路径不产生数据库往返。
/// - 仓储异常一律放行并记日志（fail-open）：安全组件故障不应导致整站不可用。
/// </summary>
public class IpFirewallMiddleware(RequestDelegate next, ILogger<IpFirewallMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<IpFirewallMiddleware> _logger = logger;

    /// <summary>
    /// 豁免路径：健康检查与指标抓取属于运维通道
    /// </summary>
    private static readonly string[] ExemptPrefixes =
    [
        "/health",
        "/metrics"
    ];

    public async Task InvokeAsync(HttpContext context, ISecurityService securityService)
    {
        var path = context.Request.Path.Value ?? "";
        if (IsExempt(path))
        {
            await _next(context);
            return;
        }

        var ip = context.Connection.RemoteIpAddress;
        if (ip == null)
        {
            await _next(context);
            return;
        }

        bool allowed;
        try
        {
            allowed = await securityService.IsLoginAllowedAsync(ip.ToString(), context.RequestAborted);
        }
        catch (Exception ex)
        {
            // 安全组件故障不能演变成全站不可用
            _logger.LogError(ex, "IP 防火墙校验失败，放行本次请求: IP={Ip}", ip);
            await _next(context);
            return;
        }

        if (allowed)
        {
            await _next(context);
            return;
        }

        _logger.LogWarning("IP 被防火墙拦截: IP={Ip}, Path={Path}", ip, path);

        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                error = new { code = "FIREWALL_001", message = "请求来源 IP 已被防火墙拦截" },
                timestamp = DateTime.UtcNow
            });
        }
    }

    private static bool IsExempt(string path)
    {
        foreach (var prefix in ExemptPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// IpFirewallMiddleware 扩展方法
/// </summary>
public static class IpFirewallMiddlewareExtensions
{
    /// <summary>
    /// 注册 IP 防火墙中间件。应放在认证之前（被阻断的 IP 不应进入认证流程）。
    /// </summary>
    public static IApplicationBuilder UseIpFirewall(this IApplicationBuilder app)
    {
        return app.UseMiddleware<IpFirewallMiddleware>();
    }
}
