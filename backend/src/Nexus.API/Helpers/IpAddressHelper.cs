using Microsoft.AspNetCore.Http;

namespace Nexus.API.Helpers;

/// <summary>
/// IP 地址获取辅助类
/// 统一从 HttpContext 中提取客户端真实 IP，避免各中间件重复实现
/// 优先使用 ForwardedHeadersMiddleware 解析后的 RemoteIpAddress（已验证 KnownProxies）
/// </summary>
public static class IpAddressHelper
{
    /// <summary>
    /// 获取客户端 IP 地址
    /// ForwardedHeadersMiddleware 已将 X-Forwarded-For 解析到 RemoteIpAddress，
    /// 此处直接读取，不再手动解析 header（避免 IP 欺骗）
    /// </summary>
    public static string? GetClientIpAddress(HttpContext context)
    {
        return context.Connection.RemoteIpAddress?.ToString();
    }
}
