using Nexus.Core.Configuration;

namespace Nexus.Tests.Unit.Configuration;

/// <summary>
/// 配置模型 Property-Based 测试
/// Property 6: 配置验证与回退
/// 使用 FsCheck 生成随机配置值（含负数、零、极大值），
/// 验证绑定后的 Options 对象所有字段均为正数。
/// **Validates: Requirements 4.1, 4.3**
/// </summary>
public class ConfigurationPropertyTests
{
    #region Property 6: HealthCheckOptions

    /// <summary>
    /// Property 6: DefaultTimeoutSeconds 对任意 int 值设置后始终为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_DefaultTimeoutSeconds_AlwaysPositive(int value)
    {
        var options = new HealthCheckOptions { DefaultTimeoutSeconds = value };
        return options.DefaultTimeoutSeconds > 0;
    }

    /// <summary>
    /// Property 6: CheckIntervalSeconds 对任意 int 值设置后始终为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_CheckIntervalSeconds_AlwaysPositive(int value)
    {
        var options = new HealthCheckOptions { CheckIntervalSeconds = value };
        return options.CheckIntervalSeconds > 0;
    }

    /// <summary>
    /// Property 6: DiskSpaceWarningThresholdMB 对任意 long 值设置后始终为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_DiskSpaceWarningThresholdMB_AlwaysPositive(long value)
    {
        var options = new HealthCheckOptions { DiskSpaceWarningThresholdMB = value };
        return options.DiskSpaceWarningThresholdMB > 0;
    }

    /// <summary>
    /// Property 6: DiskSpaceCriticalThresholdMB 对任意 long 值设置后始终为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_DiskSpaceCriticalThresholdMB_AlwaysPositive(long value)
    {
        var options = new HealthCheckOptions { DiskSpaceCriticalThresholdMB = value };
        return options.DiskSpaceCriticalThresholdMB > 0;
    }

    /// <summary>
    /// Property 6: HealthCheckOptions 所有字段同时设置随机值后均为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_AllFields_AlwaysPositive(
        int timeout, int interval, long warningMB, long criticalMB)
    {
        var options = new HealthCheckOptions
        {
            DefaultTimeoutSeconds = timeout,
            CheckIntervalSeconds = interval,
            DiskSpaceWarningThresholdMB = warningMB,
            DiskSpaceCriticalThresholdMB = criticalMB,
        };

        return options.DefaultTimeoutSeconds > 0
            && options.CheckIntervalSeconds > 0
            && options.DiskSpaceWarningThresholdMB > 0
            && options.DiskSpaceCriticalThresholdMB > 0;
    }

    /// <summary>
    /// Property 6: HealthCheckOptions 合法正数值应被原样保留。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_PositiveValues_Preserved(PositiveInt timeout, PositiveInt interval)
    {
        var timeoutVal = timeout.Get;
        var intervalVal = interval.Get;

        var options = new HealthCheckOptions
        {
            DefaultTimeoutSeconds = timeoutVal,
            CheckIntervalSeconds = intervalVal,
        };

        return options.DefaultTimeoutSeconds == timeoutVal
            && options.CheckIntervalSeconds == intervalVal;
    }

    /// <summary>
    /// Property 6: HealthCheckOptions 非法值（负数）应回退到默认值。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HealthCheckOptions_NegativeValues_FallbackToDefaults(NegativeInt timeout, NegativeInt interval)
    {
        var options = new HealthCheckOptions
        {
            DefaultTimeoutSeconds = timeout.Get,
            CheckIntervalSeconds = interval.Get,
        };

        return options.DefaultTimeoutSeconds == HealthCheckOptions.DefaultDefaultTimeoutSeconds
            && options.CheckIntervalSeconds == HealthCheckOptions.DefaultCheckIntervalSeconds;
    }

    #endregion

    #region Property 6: ObservabilityOptions

    /// <summary>
    /// Property 6: SlowRequestThresholdMs 对任意 NormalFloat 值设置后始终为正数。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool ObservabilityOptions_SlowRequestThresholdMs_AlwaysPositive(NormalFloat value)
    {
        var options = new ObservabilityOptions { SlowRequestThresholdMs = value.Get };
        return options.SlowRequestThresholdMs > 0;
    }

    /// <summary>
    /// Property 6: OtlpProtocol 对任意非空字符串值设置后始终为合法协议。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool ObservabilityOptions_OtlpProtocol_AlwaysValid(NonNull<string> value)
    {
        var options = new ObservabilityOptions { OtlpProtocol = value.Get };
        return options.OtlpProtocol == "grpc" || options.OtlpProtocol == "http";
    }

    /// <summary>
    /// Property 6: 合法正数 SlowRequestThresholdMs 应被原样保留。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool ObservabilityOptions_PositiveThreshold_Preserved(PositiveInt rawValue)
    {
        var value = (double)rawValue.Get;
        var options = new ObservabilityOptions { SlowRequestThresholdMs = value };
        return Math.Abs(options.SlowRequestThresholdMs - value) < 0.001;
    }

    #endregion

    #region Property 6: 综合验证

    /// <summary>
    /// Property 6: 综合验证 — 同时对两个 Options 设置随机值后，
    /// 所有数值字段均为正数，所有协议字段均为合法值。
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool Combined_AllConfigModels_AllFieldsValid(
        int timeout, int interval, long warningMB, long criticalMB, NormalFloat threshold)
    {
        var healthOptions = new HealthCheckOptions
        {
            DefaultTimeoutSeconds = timeout,
            CheckIntervalSeconds = interval,
            DiskSpaceWarningThresholdMB = warningMB,
            DiskSpaceCriticalThresholdMB = criticalMB,
        };

        var obsOptions = new ObservabilityOptions
        {
            SlowRequestThresholdMs = threshold.Get,
        };

        return healthOptions.DefaultTimeoutSeconds > 0
            && healthOptions.CheckIntervalSeconds > 0
            && healthOptions.DiskSpaceWarningThresholdMB > 0
            && healthOptions.DiskSpaceCriticalThresholdMB > 0
            && obsOptions.SlowRequestThresholdMs > 0
            && (obsOptions.OtlpProtocol == "grpc" || obsOptions.OtlpProtocol == "http");
    }

    #endregion
}
