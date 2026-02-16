using Microsoft.Extensions.Logging;

namespace Nexus.Core.Configuration;

/// <summary>
/// 可观测性配置选项
/// 支持通过 appsettings.json 配置 OpenTelemetry 追踪、指标和 OTLP 导出行为
/// </summary>
public class ObservabilityOptions
{
    /// <summary>
    /// 配置节名称
    /// </summary>
    public const string SectionName = "Observability";

    // 默认值常量，便于验证回退和测试引用
    public const string DefaultServiceName = "nexus-nas";
    public const string DefaultServiceVersion = "1.0.0";
    public const bool DefaultEnableTracing = true;
    public const bool DefaultEnableMetrics = true;
    public const double DefaultSlowRequestThresholdMs = 1000;
    public const string DefaultOtlpProtocol = "grpc";

    private double _slowRequestThresholdMs = DefaultSlowRequestThresholdMs;

    /// <summary>
    /// 服务名称，用于 OpenTelemetry 资源标识
    /// </summary>
    public string ServiceName { get; set; } = DefaultServiceName;

    /// <summary>
    /// 服务版本号，用于 OpenTelemetry 资源标识
    /// </summary>
    public string ServiceVersion { get; set; } = DefaultServiceVersion;

    /// <summary>
    /// 是否启用分布式追踪
    /// </summary>
    public bool EnableTracing { get; set; } = DefaultEnableTracing;

    /// <summary>
    /// 是否启用指标收集
    /// </summary>
    public bool EnableMetrics { get; set; } = DefaultEnableMetrics;

    /// <summary>
    /// 慢请求阈值（毫秒），超过此值的请求将被标记为慢请求
    /// 非法值（≤0）将回退到默认值 1000
    /// </summary>
    public double SlowRequestThresholdMs
    {
        get => _slowRequestThresholdMs;
        set => _slowRequestThresholdMs = value > 0 ? value : DefaultSlowRequestThresholdMs;
    }

    /// <summary>
    /// OTLP 导出端点地址（可选）
    /// 为 null 时不启用 OTLP 导出
    /// </summary>
    public string? OtlpEndpoint { get; set; }

    /// <summary>
    /// OTLP 导出协议：grpc 或 http
    /// 非法值将回退到默认值 grpc
    /// </summary>
    public string OtlpProtocol
    {
        get => _otlpProtocol;
        set => _otlpProtocol = IsValidProtocol(value) ? value.ToLowerInvariant() : DefaultOtlpProtocol;
    }

    private string _otlpProtocol = DefaultOtlpProtocol;

    /// <summary>
    /// Metrics 端点 API Key（可选）
    /// 为 null 时 /metrics 端点仅接受管理员 JWT 认证
    /// </summary>
    public string? MetricsApiKey { get; set; }

    /// <summary>
    /// 验证配置值并记录警告日志
    /// 在 DI 容器中通过 PostConfigure 调用，确保绑定后的值合法
    /// </summary>
    /// <param name="logger">日志记录器</param>
    /// <param name="rawSlowRequestThresholdMs">原始慢请求阈值配置值</param>
    /// <param name="rawOtlpProtocol">原始 OTLP 协议配置值</param>
    public static void ValidateAndLog(
        ILogger logger,
        double? rawSlowRequestThresholdMs,
        string? rawOtlpProtocol)
    {
        if (rawSlowRequestThresholdMs.HasValue && rawSlowRequestThresholdMs.Value <= 0)
        {
            logger.LogWarning(
                "Observability.SlowRequestThresholdMs 配置值 {Value} 不合法（必须为正数），已回退到默认值 {Default}",
                rawSlowRequestThresholdMs.Value, DefaultSlowRequestThresholdMs);
        }

        if (rawOtlpProtocol is not null && !IsValidProtocol(rawOtlpProtocol))
        {
            logger.LogWarning(
                "Observability.OtlpProtocol 配置值 '{Value}' 不合法（仅支持 grpc 或 http），已回退到默认值 '{Default}'",
                rawOtlpProtocol, DefaultOtlpProtocol);
        }
    }

    /// <summary>
    /// 检查 OTLP 协议值是否合法
    /// </summary>
    private static bool IsValidProtocol(string? protocol) =>
        protocol is not null &&
        (protocol.Equals("grpc", StringComparison.OrdinalIgnoreCase) ||
         protocol.Equals("http", StringComparison.OrdinalIgnoreCase));
}
