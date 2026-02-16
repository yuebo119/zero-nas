using System.Diagnostics;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Observability;

namespace Nexus.Tests.Unit.Infrastructure.Observability;

/// <summary>
/// SlowRequestEnricher 单元测试
/// 验证慢请求标记处理器的阈值判断逻辑和构造函数行为
/// **Validates: Requirements 3.4**
/// </summary>
public class SlowRequestEnricherTests : IDisposable
{
    private readonly ActivitySource _activitySource;
    private readonly ActivityListener _listener;

    public SlowRequestEnricherTests()
    {
        _activitySource = new ActivitySource($"test-slow-request-{Guid.NewGuid():N}");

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
    /// 通过 SetStartTime + SetEndTime 精确控制 Duration
    /// </summary>
    private Activity CreateActivityWithDuration(double durationMs)
    {
        var activity = _activitySource.StartActivity("test-operation")!;
        var startTime = DateTime.UtcNow;
        activity.SetStartTime(startTime);
        activity.SetEndTime(startTime.AddMilliseconds(durationMs));
        return activity;
    }

    #region 阈值判断逻辑测试

    [Fact]
    public void OnEnd_持续时间超过阈值_应添加慢请求标签()
    {
        // Arrange
        var thresholdMs = 500.0;
        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(800); // 800ms > 500ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().Be(true,
            "持续时间 800ms 超过阈值 500ms，应标记为慢请求");
        activity.GetTagItem("slow_request.threshold_ms").Should().Be(thresholdMs,
            "应记录使用的阈值");
    }

    [Fact]
    public void OnEnd_持续时间等于阈值_不应添加标签()
    {
        // Arrange — 严格大于才标记
        var thresholdMs = 1000.0;
        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(1000); // 1000ms == 1000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().BeNull(
            "持续时间等于阈值时不应标记为慢请求（严格大于）");
        activity.GetTagItem("slow_request.threshold_ms").Should().BeNull();
    }

    [Fact]
    public void OnEnd_持续时间低于阈值_不应添加标签()
    {
        // Arrange
        var thresholdMs = 1000.0;
        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(200); // 200ms < 1000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().BeNull(
            "持续时间低于阈值时不应标记为慢请求");
        activity.GetTagItem("slow_request.threshold_ms").Should().BeNull();
    }

    [Fact]
    public void OnEnd_持续时间刚好超过阈值1ms_应添加标签()
    {
        // Arrange — 边界测试：阈值 + 1ms
        var thresholdMs = 1000.0;
        var enricher = new SlowRequestEnricher(thresholdMs);
        using var activity = CreateActivityWithDuration(1001); // 1001ms > 1000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().Be(true,
            "持续时间 1001ms 刚好超过阈值 1000ms，应标记为慢请求");
    }

    [Fact]
    public void OnEnd_持续时间为零_不应添加标签()
    {
        // Arrange
        var enricher = new SlowRequestEnricher(1000.0);
        using var activity = CreateActivityWithDuration(0);

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().BeNull();
    }

    #endregion

    #region IOptions 构造函数测试

    [Fact]
    public void IOptions构造函数_应正确读取阈值()
    {
        // Arrange
        var options = Options.Create(new ObservabilityOptions
        {
            SlowRequestThresholdMs = 2000
        });
        var enricher = new SlowRequestEnricher(options);
        using var activity = CreateActivityWithDuration(2500); // 2500ms > 2000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().Be(true,
            "IOptions 构造函数应正确读取 2000ms 阈值");
        activity.GetTagItem("slow_request.threshold_ms").Should().Be(2000.0);
    }

    [Fact]
    public void IOptions构造函数_阈值低于配置值_不应标记()
    {
        // Arrange
        var options = Options.Create(new ObservabilityOptions
        {
            SlowRequestThresholdMs = 3000
        });
        var enricher = new SlowRequestEnricher(options);
        using var activity = CreateActivityWithDuration(1500); // 1500ms < 3000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().BeNull();
    }

    #endregion

    #region 非法阈值回退测试

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(-0.001)]
    public void 直接构造函数_非法阈值_应回退到默认值(double invalidThreshold)
    {
        // Arrange — 非法阈值应回退到默认值 1000ms
        var enricher = new SlowRequestEnricher(invalidThreshold);

        // 使用超过默认阈值 1000ms 的持续时间
        using var activity = CreateActivityWithDuration(1500);

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().Be(true,
            $"非法阈值 {invalidThreshold} 应回退到默认值 {ObservabilityOptions.DefaultSlowRequestThresholdMs}ms");
        activity.GetTagItem("slow_request.threshold_ms").Should().Be(
            ObservabilityOptions.DefaultSlowRequestThresholdMs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void 直接构造函数_非法阈值回退后_低于默认阈值不应标记(double invalidThreshold)
    {
        // Arrange — 非法阈值回退到默认值 1000ms，持续时间低于默认阈值
        var enricher = new SlowRequestEnricher(invalidThreshold);
        using var activity = CreateActivityWithDuration(500); // 500ms < 1000ms

        // Act
        enricher.OnEnd(activity);

        // Assert
        activity.GetTagItem("slow_request").Should().BeNull(
            "回退到默认阈值后，500ms 不应被标记为慢请求");
    }

    #endregion
}
