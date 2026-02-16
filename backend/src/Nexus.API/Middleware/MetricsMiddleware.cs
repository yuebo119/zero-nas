using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nexus.Core.Interfaces;

namespace Nexus.API.Middleware;

/// <summary>
/// 指标收集中间件
/// 自动收集 HTTP 请求指标：方法、路径模板、状态码、耗时
/// 使用路径模板（而非具体路径）避免高基数问题
/// </summary>
public class MetricsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<MetricsMiddleware> _logger;

    /// <summary>
    /// 需要排除指标记录的内部端点路径前缀
    /// 这些端点本身就是监控基础设施的一部分，记录它们会产生噪音
    /// </summary>
    private static readonly string[] ExcludedPathPrefixes =
    [
        "/health",
        "/metrics"
    ];

    public MetricsMiddleware(RequestDelegate next, ILogger<MetricsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// 中间件执行方法
    /// 在请求开始时递增活跃请求计数，请求结束时递减并记录指标
    /// 使用 Stopwatch.GetTimestamp() 实现高精度计时
    /// </summary>
    public async Task InvokeAsync(HttpContext context, IMetricsService metricsService)
    {
        // 检查是否为需要排除的内部端点
        var requestPath = context.Request.Path.Value ?? "";
        if (ShouldExclude(requestPath))
        {
            await _next(context);
            return;
        }

        // 使用 Stopwatch.GetTimestamp() 获取高精度时间戳
        var startTimestamp = Stopwatch.GetTimestamp();

        // 递增活跃请求计数
        metricsService.IncrementActiveRequests();

        try
        {
            await _next(context);
        }
        finally
        {
            // 在 finally 块中确保递减活跃请求计数和记录指标
            // 即使请求处理过程中发生异常也能正确执行
            metricsService.DecrementActiveRequests();

            try
            {
                // 计算请求耗时（毫秒）
                var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
                var durationMs = elapsed.TotalMilliseconds;

                // 获取路径模板（避免高基数）
                var pathTemplate = GetRouteTemplate(context);

                // 记录 HTTP 请求指标
                metricsService.RecordHttpRequest(
                    method: context.Request.Method,
                    path: pathTemplate,
                    statusCode: context.Response.StatusCode,
                    durationMs: durationMs);
            }
            catch (Exception ex)
            {
                // 指标记录失败不应影响正常请求处理
                _logger.LogWarning(ex, "记录 HTTP 请求指标失败");
            }
        }
    }

    /// <summary>
    /// 获取路由模板字符串
    /// 优先使用 ASP.NET Core 路由系统提供的路径模板（如 /api/v1/files/{id}），
    /// 避免使用具体路径（如 /api/v1/files/abc-123）导致高基数问题
    /// </summary>
    /// <param name="context">HTTP 上下文</param>
    /// <returns>路由模板字符串，无法获取时返回 "unknown"</returns>
    private static string GetRouteTemplate(HttpContext context)
    {
        // 尝试从端点元数据获取路由模板
        var endpoint = context.GetEndpoint();
        if (endpoint is RouteEndpoint routeEndpoint)
        {
            var rawText = routeEndpoint.RoutePattern.RawText;
            if (!string.IsNullOrEmpty(rawText))
            {
                // 确保路径以 / 开头
                return rawText.StartsWith('/') ? rawText : $"/{rawText}";
            }
        }

        // 无法获取路由模板时返回 "unknown"
        // 这通常发生在请求未匹配到任何端点时（如 404）
        return "unknown";
    }

    /// <summary>
    /// 检查请求路径是否应排除指标记录
    /// </summary>
    /// <param name="path">请求路径</param>
    /// <returns>是否排除</returns>
    private static bool ShouldExclude(string path)
    {
        foreach (var prefix in ExcludedPathPrefixes)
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
/// MetricsMiddleware 扩展方法
/// </summary>
public static class MetricsMiddlewareExtensions
{
    /// <summary>
    /// 注册指标收集中间件
    /// 应放在认证中间件之前，以便记录所有请求（包括未认证的）
    /// </summary>
    /// <param name="app">应用程序构建器</param>
    /// <returns>应用程序构建器</returns>
    public static IApplicationBuilder UseMetricsCollection(this IApplicationBuilder app)
    {
        return app.UseMiddleware<MetricsMiddleware>();
    }
}
