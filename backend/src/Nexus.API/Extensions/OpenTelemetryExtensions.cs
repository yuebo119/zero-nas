using Nexus.Core.Configuration;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Observability;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Nexus.API.Extensions;

/// <summary>
/// OpenTelemetry 可观测性扩展方法
/// 负责注册 Metrics Provider、Prometheus 导出器、分布式追踪和自定义指标服务
/// </summary>
public static class OpenTelemetryExtensions
{
    /// <summary>
    /// 注册 OpenTelemetry Metrics 和 Tracing
    /// 包含：
    /// - ObservabilityOptions 配置绑定
    /// - IMetricsService 单例注册
    /// - Metrics: ASP.NET Core / Runtime / Process instrumentation + Prometheus exporter
    /// - Tracing: ASP.NET Core / EF Core / HTTP Client instrumentation + OTLP exporter
    /// </summary>
    /// <param name="services">服务集合</param>
    /// <param name="configuration">应用配置</param>
    /// <returns>服务集合（支持链式调用）</returns>
    public static IServiceCollection AddNexusOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. 绑定 ObservabilityOptions 配置节
        services.Configure<ObservabilityOptions>(
            configuration.GetSection(ObservabilityOptions.SectionName));

        // 2. 读取配置值（用于条件判断和 Meter 名称）
        var options = configuration
            .GetSection(ObservabilityOptions.SectionName)
            .Get<ObservabilityOptions>() ?? new ObservabilityOptions();

        // 3. 注册 IMetricsService 为 Singleton（全局唯一，线程安全）
        services.AddSingleton<IMetricsService, MetricsService>();

        // 4. 创建共享的 OpenTelemetry 构建器（合并 Metrics 和 Tracing 配置）
        var otelBuilder = services.AddOpenTelemetry();

        // 5. 根据配置决定是否启用 Metrics
        if (options.EnableMetrics)
        {
            otelBuilder.WithMetrics(metrics =>
            {
                // ASP.NET Core HTTP 请求指标（请求数、持续时间等）
                metrics.AddAspNetCoreInstrumentation();

                // .NET Runtime 指标（GC 回收、线程池、内存等）
                metrics.AddRuntimeInstrumentation();

                // 进程级指标（CPU 使用率、进程内存等）
                metrics.AddProcessInstrumentation();

                // 注册自定义 Meter（与 MetricsService 中创建的 Meter 名称一致）
                metrics.AddMeter(options.ServiceName);

                // Prometheus 导出器（通过 /metrics 端点暴露指标）
                metrics.AddPrometheusExporter();
            });
        }

        // 6. 根据配置决定是否启用 Tracing
        if (options.EnableTracing)
        {
            otelBuilder.WithTracing(tracing =>
            {
                // 设置服务资源属性（ServiceName + ServiceVersion）
                tracing.SetResourceBuilder(
                    ResourceBuilder.CreateDefault()
                        .AddService(
                            serviceName: options.ServiceName,
                            serviceVersion: options.ServiceVersion));

                // ASP.NET Core HTTP 请求自动 instrumentation
                tracing.AddAspNetCoreInstrumentation(opts =>
                {
                    // 过滤掉健康检查和指标端点的追踪，避免噪音
                    opts.Filter = httpContext =>
                        !httpContext.Request.Path.StartsWithSegments("/health") &&
                        !httpContext.Request.Path.StartsWithSegments("/metrics");
                });

                // EF Core 数据库查询追踪（自动捕获 SQL 语句）
                tracing.AddEntityFrameworkCoreInstrumentation();

                // HTTP 出站请求追踪（HttpClient 调用）
                tracing.AddHttpClientInstrumentation();

                // 慢请求标记处理器（超过阈值的请求在 Span 上添加 slow_request 标签）
                tracing.AddProcessor(new SlowRequestEnricher(options.SlowRequestThresholdMs));

                // 配置 OTLP 导出器（仅当 OtlpEndpoint 已配置时启用）
                if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint))
                {
                    tracing.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.OtlpEndpoint);
                        otlp.Protocol = options.OtlpProtocol.Equals("http", StringComparison.OrdinalIgnoreCase)
                            ? OtlpExportProtocol.HttpProtobuf
                            : OtlpExportProtocol.Grpc;
                    });
                }
            });
        }

        return services;
    }

    /// <summary>
    /// 映射 OpenTelemetry 相关端点
    /// 当前仅映射 Prometheus /metrics 端点，后续可扩展其他端点
    /// </summary>
    /// <param name="app">端点路由构建器</param>
    /// <returns>端点路由构建器（支持链式调用）</returns>
    public static IEndpointRouteBuilder MapNexusOpenTelemetryEndpoints(
        this IEndpointRouteBuilder app)
    {
        // 映射 Prometheus scraping 端点（默认路径 /metrics）
        // 添加 OpenAPI 元数据，确保在 Scalar 文档中正确显示
        // 注意：MapPrometheusScrapingEndpoint() 返回 IEndpointConventionBuilder，
        // 不支持 Produces<T>()。响应 Schema 通过 HealthCheckOpenApiTransformer 补充。
        app.MapPrometheusScrapingEndpoint()
            .WithTags("可观测性")
            .WithName("PrometheusMetrics")
            .WithSummary("Prometheus 指标端点")
            .WithDescription(
                "以 Prometheus 文本格式（text/plain）返回所有系统运行指标。\n\n" +
                "包含以下指标类别：\n" +
                "- **HTTP 请求指标**：nexus_http_requests_total、nexus_http_request_duration_seconds、nexus_http_requests_in_progress\n" +
                "- **系统资源指标**：process_cpu_usage、process_memory_usage_bytes、GC 回收次数、线程池使用情况\n" +
                "- **业务指标**：nexus_file_operations_total、nexus_active_user_sessions、nexus_storage_used_bytes\n" +
                "- **Hangfire 指标**：nexus_hangfire_queue_depth、nexus_hangfire_jobs\n" +
                "- **SignalR 指标**：nexus_signalr_connections、nexus_signalr_messages_total\n\n" +
                "需要管理员认证或配置的 API Key（通过 Authorization: Bearer <api-key> 或 ?api_key=<key>）。");

        return app;
    }
}
