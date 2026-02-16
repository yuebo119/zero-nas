using System.Diagnostics;
using Serilog.Core;
using Serilog.Events;

namespace Nexus.API.Observability;

/// <summary>
/// Activity Enricher
/// 从 Activity.Current 读取 TraceId 和 SpanId，注入到 Serilog 日志事件中
/// 实现 Serilog 结构化日志与 OpenTelemetry Trace 的关联
/// </summary>
public class ActivityEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var activity = Activity.Current;
        if (activity is not null)
        {
            logEvent.AddPropertyIfAbsent(
                propertyFactory.CreateProperty("TraceId", activity.TraceId.ToString()));
            logEvent.AddPropertyIfAbsent(
                propertyFactory.CreateProperty("SpanId", activity.SpanId.ToString()));
        }
        else
        {
            // 无活跃 Activity 时填充空字符串，保持日志模板一致性
            logEvent.AddPropertyIfAbsent(
                propertyFactory.CreateProperty("TraceId", string.Empty));
            logEvent.AddPropertyIfAbsent(
                propertyFactory.CreateProperty("SpanId", string.Empty));
        }
    }
}
