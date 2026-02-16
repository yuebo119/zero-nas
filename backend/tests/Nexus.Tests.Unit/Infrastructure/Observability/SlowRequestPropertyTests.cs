using System.Diagnostics;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Observability;

namespace Nexus.Tests.Unit.Infrastructure.Observability;

/// <summary>
/// SlowRequestEnricher Property-Based 测试
/// 使用 FsCheck 验证慢请求标记处理器的核心正确性属性
/// </summary>
public class SlowRequestPropertyTests : IDisposable
{
    private readonly ActivitySource _activitySource;
    private readonly ActivityListener _listener;

    public SlowRequestPropertyTests()
    {
        _activitySource = new ActivitySource($"pbt-slow-request-{Guid.NewGuid():N}");

        // 注册 ActivityListener 以确保 Activity 被采样
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == _activitySource.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _activitySource.Dispose();
    }

    /// <summary>
    /// 创建具有精确持续时间的 Activity
    /// 通过 SetStartTime + SetEndTime 精确控制 Duration，避免时间漂移
    /// </summary>
    private Activity CreateActivityWithDuration(double durationMs)
    {
        var activity = _activitySource.StartActivity($"pbt-op-{Guid.NewGuid():N}")!;
        var startTime = DateTime.UtcNow;
        activity.SetStartTime(startTime);
        activity.SetEndTime(startTime.AddMilliseconds(durationMs));
        return activity;
    }

    #region Property 5: 慢请求标记正确性

    /// <summary>
    /// Property 5: 慢请求标记正确性
    /// 使用 FsCheck 生成随机的持续时间（0-5000ms）和阈值（100-3000ms），
    /// 创建 Activity 并设置持续时间，验证 SlowRequestEnricher 的标记行为：
    /// - 当 D > T 时，Activity 应包含 slow_request=true 标签
    /// - 当 D <= T 时，Activity 不应包含 slow_request 标签
    /// **Validates: Requirements 3.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 慢请求标记应与持续时间和阈值的比较结果一致(ushort rawDuration, ushort rawThreshold)
    {
        // 将随机 ushort 映射到合理范围
        // 持续时间：0-5000ms
        var durationMs = (double)(rawDuration % 5001);
        // 阈值：100-3000ms
        var thresholdMs = (double)(rawThreshold % 2901) + 100;

        // 创建 enricher 和 activity
        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(durationMs);

        // 执行 OnEnd
        enricher.OnEnd(activity);

        // 验证标记行为
        var hasSlowRequestTag = activity.GetTagItem("slow_request") is true;

        if (durationMs > thresholdMs)
        {
            // D > T：应标记为慢请求，且阈值标签正确
            var thresholdTag = activity.GetTagItem("slow_request.threshold_ms");
            return hasSlowRequestTag && thresholdTag is double t && Math.Abs(t - thresholdMs) < 0.001;
        }
        else
        {
            // D <= T：不应包含慢请求标签
            return !hasSlowRequestTag;
        }
    }

    /// <summary>
    /// Property 5 补充：阈值标签值应始终等于构造时传入的阈值
    /// 当请求被标记为慢请求时，slow_request.threshold_ms 应精确等于配置的阈值
    /// **Validates: Requirements 3.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 慢请求阈值标签应等于配置的阈值(ushort rawThreshold)
    {
        // 阈值：100-3000ms
        var thresholdMs = (double)(rawThreshold % 2901) + 100;
        // 持续时间：确保超过阈值（阈值 + 500ms）
        var durationMs = thresholdMs + 500;

        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(durationMs);

        enricher.OnEnd(activity);

        // 验证阈值标签精确等于配置值
        var tagValue = activity.GetTagItem("slow_request.threshold_ms");
        return tagValue is double recorded && Math.Abs(recorded - thresholdMs) < 0.001;
    }

    /// <summary>
    /// Property 5 补充：未超过阈值的请求不应有任何慢请求相关标签
    /// **Validates: Requirements 3.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 未超过阈值的请求不应有任何慢请求标签(ushort rawThreshold)
    {
        // 阈值：100-3000ms
        var thresholdMs = (double)(rawThreshold % 2901) + 100;
        // 持续时间：确保不超过阈值（阈值的一半）
        var durationMs = thresholdMs / 2.0;

        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(durationMs);

        enricher.OnEnd(activity);

        // 两个标签都不应存在
        return activity.GetTagItem("slow_request") is null
            && activity.GetTagItem("slow_request.threshold_ms") is null;
    }

    #endregion
}
