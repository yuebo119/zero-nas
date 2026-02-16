using System.Diagnostics;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using OpenTelemetry;

namespace Nexus.Infrastructure.Observability;

/// <summary>
/// 慢请求标记处理器
/// 当请求处理时间超过配置阈值时，在 Span 上添加 slow_request 标签
/// 继承 BaseProcessor&lt;Activity&gt;，在 Span 结束时检查持续时间
/// </summary>
public class SlowRequestEnricher : BaseProcessor<Activity>
{
    private readonly double _thresholdMs;

    /// <summary>
    /// 通过 IOptions 注入配置（DI 场景）
    /// </summary>
    /// <param name="options">可观测性配置选项</param>
    public SlowRequestEnricher(IOptions<ObservabilityOptions> options)
    {
        _thresholdMs = options.Value.SlowRequestThresholdMs;
    }

    /// <summary>
    /// 直接传入阈值（便于测试和手动构造）
    /// </summary>
    /// <param name="thresholdMs">慢请求阈值（毫秒），非法值回退到默认值</param>
    public SlowRequestEnricher(double thresholdMs)
    {
        _thresholdMs = thresholdMs > 0 ? thresholdMs : ObservabilityOptions.DefaultSlowRequestThresholdMs;
    }

    /// <summary>
    /// 在 Activity（Span）结束时检查持续时间
    /// 超过阈值时添加 slow_request=true 和 slow_request.threshold_ms 标签
    /// </summary>
    /// <param name="data">已结束的 Activity</param>
    public override void OnEnd(Activity data)
    {
        if (data.Duration.TotalMilliseconds > _thresholdMs)
        {
            data.SetTag("slow_request", true);
            data.SetTag("slow_request.threshold_ms", _thresholdMs);
        }

        base.OnEnd(data);
    }
}
