using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using HealthCheckEndpointOptions = Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions;

namespace Nexus.API.Endpoints;

/// <summary>
/// 健康检查端点映射
/// 提供 /health、/health/ready、/health/live、/health/startup 四个标准端点
/// 所有端点在 Scalar API 文档中归类于「健康检查」分组
/// 响应 Schema 和示例通过 HealthCheckOpenApiTransformer 在 OpenAPI 文档生成阶段补充
/// </summary>
public static class HealthCheckEndpoints
{
    /// <summary>
    /// 映射所有健康检查端点
    /// </summary>
    /// <remarks>
    /// 端点权限矩阵：
    /// - /health       — 聚合所有检查，需要管理员认证
    /// - /health/ready  — 就绪探针（SQLite + Hangfire + 磁盘），需要管理员认证
    /// - /health/live   — 存活探针（仅进程存活），匿名访问
    /// - /health/startup — 启动探针（SQLite + AI 模型），匿名访问
    /// 
    /// 注意：MapHealthChecks() 返回 IEndpointConventionBuilder（非 RouteHandlerBuilder），
    /// 不支持 Produces&lt;T&gt;() 扩展方法。响应类型注解通过 HealthCheckOpenApiTransformer 添加。
    /// </remarks>
    public static IEndpointRouteBuilder MapHealthCheckEndpoints(
        this IEndpointRouteBuilder app)
    {
        // /health — 聚合所有检查。匿名只返回聚合状态，管理员才返回组件详情。
        app.MapHealthChecks("/health", new HealthCheckEndpointOptions
        {
            // 不过滤，包含所有已注册的健康检查
            ResponseWriter = WriteHealthResponseAsync
        })
        .AllowAnonymous()
        .WithTags("健康检查")
        .WithName("HealthCheckAll")
        .WithSummary("聚合健康检查")
        .WithDescription(
            "返回所有组件（SQLite、Hangfire、SignalR、磁盘空间、AI 模型）的健康状态聚合结果。\n\n" +
            "- 所有组件 Healthy → 整体 Healthy（200）\n" +
            "- 存在 Degraded 组件 → 整体 Degraded（200）\n" +
            "- 存在 Unhealthy 组件 → 整体 Unhealthy（503）\n\n" +
            "允许匿名访问，前端页面已有路由守卫控制权限。");

        // /health/ready — 就绪探针，允许匿名访问
        // 过滤 tag="ready" 的检查：SQLite + Hangfire + 磁盘空间
        app.MapHealthChecks("/health/ready", new HealthCheckEndpointOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
            ResponseWriter = WriteHealthResponseAsync
        })
        .AllowAnonymous()
        .WithTags("健康检查")
        .WithName("HealthCheckReady")
        .WithSummary("就绪探针")
        .WithDescription(
            "检查系统是否准备好处理业务请求。\n\n" +
            "检查组件：SQLite 数据库连接、Hangfire 后台任务服务、磁盘存储空间。\n\n" +
            "适用于 Kubernetes readinessProbe 或负载均衡器健康检查。\n" +
            "允许匿名访问。");

        // /health/live — 存活探针，匿名访问
        // 过滤 tag="live" 的检查：仅进程存活
        app.MapHealthChecks("/health/live", new HealthCheckEndpointOptions
        {
            Predicate = registration => registration.Tags.Contains("live"),
            ResponseWriter = WriteHealthResponseAsync
        })
        .AllowAnonymous()
        .WithTags("健康检查")
        .WithName("HealthCheckLive")
        .WithSummary("存活探针")
        .WithDescription(
            "检查系统进程是否正常运行，仅验证进程存活状态。\n\n" +
            "允许匿名访问，用于容器编排平台（如 Kubernetes livenessProbe）的存活探测。\n" +
            "不检查外部依赖，仅确认应用进程响应正常。");

        // /health/startup — 启动探针，匿名访问
        // 过滤 tag="startup" 的检查：SQLite + AI 模型初始化
        app.MapHealthChecks("/health/startup", new HealthCheckEndpointOptions
        {
            Predicate = registration => registration.Tags.Contains("startup"),
            ResponseWriter = WriteHealthResponseAsync
        })
        .AllowAnonymous()
        .WithTags("健康检查")
        .WithName("HealthCheckStartup")
        .WithSummary("启动探针")
        .WithDescription(
            "检查系统是否完成初始化。\n\n" +
            "检查组件：SQLite 数据库连接、ONNX AI 模型加载状态。\n\n" +
            "允许匿名访问，用于容器编排平台（如 Kubernetes startupProbe）的启动探测。\n" +
            "启动完成前返回 503，完成后返回 200。");

        return app;
    }

    /// <summary>
    /// 健康检查响应：管理员返回组件级详情，匿名/普通用户只返回聚合状态。
    /// 组件名、错误信息与依赖存在性不应向未认证方披露。
    /// </summary>
    private static Task WriteHealthResponseAsync(HttpContext context, Microsoft.Extensions.Diagnostics.HealthChecks.HealthReport report)
    {
        if (context.User?.IsInRole("Admin") == true)
        {
            return UIResponseWriter.WriteHealthCheckUIResponse(context, report);
        }

        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1)
        });
    }
}
