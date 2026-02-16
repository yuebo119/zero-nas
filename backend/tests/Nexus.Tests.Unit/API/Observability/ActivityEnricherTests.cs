using System.Diagnostics;
using FluentAssertions;
using Nexus.API.Observability;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.InMemory;

namespace Nexus.Tests.Unit.API.Observability;

/// <summary>
/// ActivityEnricher 单元测试
/// 验证 Serilog 日志事件中 TraceId 和 SpanId 的注入行为
/// </summary>
public class ActivityEnricherTests : IDisposable
{
    private readonly ActivitySource _activitySource;
    private readonly ActivityListener _listener;

    public ActivityEnricherTests()
    {
        _activitySource = new ActivitySource("test-source");

        // 注册 ActivityListener 以确保 Activity 被采样
        _listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _activitySource.Dispose();
    }

    [Fact]
    public void Enrich_WithActiveActivity_ShouldAddTraceIdAndSpanId()
    {
        // Arrange
        using var activity = _activitySource.StartActivity("test-operation");
        activity.Should().NotBeNull("ActivityListener 应确保 Activity 被创建");

        var logger = new LoggerConfiguration()
            .Enrich.With(new ActivityEnricher())
            .WriteTo.InMemory()
            .CreateLogger();

        // Act
        logger.Information("测试日志消息");

        // Assert
        var logEvent = InMemorySink.Instance.LogEvents.Should().ContainSingle().Subject;
        logEvent.Properties.Should().ContainKey("TraceId");
        logEvent.Properties.Should().ContainKey("SpanId");

        var traceId = logEvent.Properties["TraceId"].ToString().Trim('"');
        var spanId = logEvent.Properties["SpanId"].ToString().Trim('"');

        traceId.Should().Be(activity!.TraceId.ToString());
        spanId.Should().Be(activity.SpanId.ToString());

        // TraceId 应为 32 位十六进制字符串
        traceId.Should().HaveLength(32);
        // SpanId 应为 16 位十六进制字符串
        spanId.Should().HaveLength(16);

        logger.Dispose();
        InMemorySink.Instance.Dispose();
    }

    [Fact]
    public void Enrich_WithoutActiveActivity_ShouldAddEmptyTraceIdAndSpanId()
    {
        // Arrange — 确保没有活跃的 Activity
        Activity.Current = null;

        var logger = new LoggerConfiguration()
            .Enrich.With(new ActivityEnricher())
            .WriteTo.InMemory()
            .CreateLogger();

        // Act
        logger.Information("无 Activity 的日志消息");

        // Assert
        var logEvent = InMemorySink.Instance.LogEvents.Should().ContainSingle().Subject;
        logEvent.Properties.Should().ContainKey("TraceId");
        logEvent.Properties.Should().ContainKey("SpanId");

        var traceId = logEvent.Properties["TraceId"].ToString().Trim('"');
        var spanId = logEvent.Properties["SpanId"].ToString().Trim('"');

        traceId.Should().BeEmpty();
        spanId.Should().BeEmpty();

        logger.Dispose();
        InMemorySink.Instance.Dispose();
    }

    [Fact]
    public void Enrich_ShouldNotOverrideExistingTraceIdProperty()
    {
        // Arrange
        using var activity = _activitySource.StartActivity("test-operation");
        activity.Should().NotBeNull();

        var logger = new LoggerConfiguration()
            .Enrich.WithProperty("TraceId", "existing-trace-id")
            .Enrich.With(new ActivityEnricher())
            .WriteTo.InMemory()
            .CreateLogger();

        // Act
        logger.Information("已有 TraceId 属性的日志消息");

        // Assert — AddPropertyIfAbsent 不应覆盖已有属性
        var logEvent = InMemorySink.Instance.LogEvents.Should().ContainSingle().Subject;
        var traceId = logEvent.Properties["TraceId"].ToString().Trim('"');
        traceId.Should().Be("existing-trace-id");

        logger.Dispose();
        InMemorySink.Instance.Dispose();
    }

    [Fact]
    public void Enrich_WithMultipleActivities_ShouldTrackCurrentActivity()
    {
        // Arrange
        var logger = new LoggerConfiguration()
            .Enrich.With(new ActivityEnricher())
            .WriteTo.InMemory()
            .CreateLogger();

        // Act — 创建第一个 Activity 并记录日志
        using var activity1 = _activitySource.StartActivity("operation-1");
        activity1.Should().NotBeNull();
        logger.Information("第一个 Activity 的日志");

        var firstTraceId = activity1!.TraceId.ToString();

        // 创建嵌套的第二个 Activity 并记录日志
        using var activity2 = _activitySource.StartActivity("operation-2");
        activity2.Should().NotBeNull();
        logger.Information("第二个 Activity 的日志");

        var secondSpanId = activity2!.SpanId.ToString();

        // Assert
        var logEvents = InMemorySink.Instance.LogEvents.ToList();
        logEvents.Should().HaveCount(2);

        // 第一条日志应包含 activity1 的 TraceId
        var firstLog = logEvents[0];
        firstLog.Properties["TraceId"].ToString().Trim('"').Should().Be(firstTraceId);

        // 第二条日志应包含 activity2 的 SpanId（嵌套 Activity 共享 TraceId）
        var secondLog = logEvents[1];
        secondLog.Properties["SpanId"].ToString().Trim('"').Should().Be(secondSpanId);
        // 嵌套 Activity 共享同一个 TraceId
        secondLog.Properties["TraceId"].ToString().Trim('"').Should().Be(firstTraceId);

        logger.Dispose();
        InMemorySink.Instance.Dispose();
    }
}
