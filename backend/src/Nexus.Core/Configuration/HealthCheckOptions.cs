using Microsoft.Extensions.Logging;

namespace Nexus.Core.Configuration;

/// <summary>
/// 健康检查配置选项
/// 支持通过 appsettings.json 配置健康检查行为参数
/// </summary>
public class HealthCheckOptions
{
    /// <summary>
    /// 配置节名称
    /// </summary>
    public const string SectionName = "HealthChecks";

    // 默认值常量，便于验证回退和测试引用
    public const int DefaultDefaultTimeoutSeconds = 5;
    public const int DefaultCheckIntervalSeconds = 30;
    public const long DefaultDiskSpaceWarningThresholdMB = 1024;
    public const long DefaultDiskSpaceCriticalThresholdMB = 256;

    private int _defaultTimeoutSeconds = DefaultDefaultTimeoutSeconds;
    private int _checkIntervalSeconds = DefaultCheckIntervalSeconds;
    private long _diskSpaceWarningThresholdMB = DefaultDiskSpaceWarningThresholdMB;
    private long _diskSpaceCriticalThresholdMB = DefaultDiskSpaceCriticalThresholdMB;

    /// <summary>
    /// 各组件健康检查的默认超时时间（秒）
    /// 非法值（≤0）将回退到默认值 5
    /// </summary>
    public int DefaultTimeoutSeconds
    {
        get => _defaultTimeoutSeconds;
        set => _defaultTimeoutSeconds = value > 0 ? value : DefaultDefaultTimeoutSeconds;
    }

    /// <summary>
    /// 健康检查执行间隔（秒）
    /// 非法值（≤0）将回退到默认值 30
    /// </summary>
    public int CheckIntervalSeconds
    {
        get => _checkIntervalSeconds;
        set => _checkIntervalSeconds = value > 0 ? value : DefaultCheckIntervalSeconds;
    }

    /// <summary>
    /// 磁盘空间警告阈值（MB），低于此值返回 Degraded
    /// 非法值（≤0）将回退到默认值 1024
    /// </summary>
    public long DiskSpaceWarningThresholdMB
    {
        get => _diskSpaceWarningThresholdMB;
        set => _diskSpaceWarningThresholdMB = value > 0 ? value : DefaultDiskSpaceWarningThresholdMB;
    }

    /// <summary>
    /// 磁盘空间临界阈值（MB），低于此值返回 Unhealthy
    /// 非法值（≤0）将回退到默认值 256
    /// </summary>
    public long DiskSpaceCriticalThresholdMB
    {
        get => _diskSpaceCriticalThresholdMB;
        set => _diskSpaceCriticalThresholdMB = value > 0 ? value : DefaultDiskSpaceCriticalThresholdMB;
    }

    /// <summary>
    /// 验证配置值并记录警告日志
    /// 在 DI 容器中通过 PostConfigure 调用，确保绑定后的值合法
    /// </summary>
    /// <param name="logger">日志记录器</param>
    /// <param name="rawOptions">原始配置值（绑定前的快照，用于检测非法值）</param>
    public static void ValidateAndLog(
        ILogger logger,
        int? rawTimeoutSeconds,
        int? rawCheckIntervalSeconds,
        long? rawDiskSpaceWarningMB,
        long? rawDiskSpaceCriticalMB)
    {
        if (rawTimeoutSeconds.HasValue && rawTimeoutSeconds.Value <= 0)
        {
            logger.LogWarning(
                "HealthChecks.DefaultTimeoutSeconds 配置值 {Value} 不合法（必须为正数），已回退到默认值 {Default}",
                rawTimeoutSeconds.Value, DefaultDefaultTimeoutSeconds);
        }

        if (rawCheckIntervalSeconds.HasValue && rawCheckIntervalSeconds.Value <= 0)
        {
            logger.LogWarning(
                "HealthChecks.CheckIntervalSeconds 配置值 {Value} 不合法（必须为正数），已回退到默认值 {Default}",
                rawCheckIntervalSeconds.Value, DefaultCheckIntervalSeconds);
        }

        if (rawDiskSpaceWarningMB.HasValue && rawDiskSpaceWarningMB.Value <= 0)
        {
            logger.LogWarning(
                "HealthChecks.DiskSpaceWarningThresholdMB 配置值 {Value} 不合法（必须为正数），已回退到默认值 {Default}",
                rawDiskSpaceWarningMB.Value, DefaultDiskSpaceWarningThresholdMB);
        }

        if (rawDiskSpaceCriticalMB.HasValue && rawDiskSpaceCriticalMB.Value <= 0)
        {
            logger.LogWarning(
                "HealthChecks.DiskSpaceCriticalThresholdMB 配置值 {Value} 不合法（必须为正数），已回退到默认值 {Default}",
                rawDiskSpaceCriticalMB.Value, DefaultDiskSpaceCriticalThresholdMB);
        }
    }
}
