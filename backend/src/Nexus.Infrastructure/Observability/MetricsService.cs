using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Observability;

/// <summary>
/// 指标服务实现
/// 使用 System.Diagnostics.Metrics.Meter 创建自定义指标，
/// 通过 OpenTelemetry Prometheus Exporter 导出到 /metrics 端点
/// 
/// 线程安全：
/// - Counter/Histogram/UpDownCounter 本身是线程安全的
/// - ObservableGauge 通过 ConcurrentDictionary 和 Interlocked 确保并发安全
/// </summary>
public sealed class MetricsService : IMetricsService, IDisposable
{
    /// <summary>
    /// Meter 实例，用于创建所有自定义指标
    /// Meter 名称使用 ObservabilityOptions.ServiceName，便于 OpenTelemetry 注册时匹配
    /// </summary>
    private readonly Meter _meter;

    // ===== HTTP 请求指标 =====

    /// <summary>
    /// HTTP 请求总数计数器，按 method、path、status_code 分组
    /// </summary>
    private readonly Counter<long> _httpRequestsTotal;

    /// <summary>
    /// HTTP 请求持续时间直方图（秒），按 method、path 分组
    /// </summary>
    private readonly Histogram<double> _httpRequestDuration;

    /// <summary>
    /// 当前活跃 HTTP 请求数（可增可减）
    /// </summary>
    private readonly UpDownCounter<long> _httpRequestsInProgress;

    // ===== 业务指标 =====

    /// <summary>
    /// 文件操作总数计数器，按 operation 分组
    /// </summary>
    private readonly Counter<long> _fileOperationsTotal;

    // ===== SignalR 指标 =====

    /// <summary>
    /// SignalR 消息总数计数器，按 hub、direction 分组
    /// </summary>
    private readonly Counter<long> _signalRMessagesTotal;

    // ===== Gauge 指标的内部存储 =====
    // ObservableGauge 通过回调函数读取当前值，因此需要内部字段存储

    /// <summary>
    /// 当前活跃用户会话数
    /// </summary>
    private int _activeUserSessions;

    /// <summary>
    /// 当前存储使用量（字节）
    /// </summary>
    private long _storageUsedBytes;

    /// <summary>
    /// Hangfire 队列深度，按队列名称分组
    /// </summary>
    private readonly ConcurrentDictionary<string, int> _hangfireQueueDepths = new();

    /// <summary>
    /// Hangfire 任务状态计数，按状态分组
    /// </summary>
    private readonly ConcurrentDictionary<string, int> _hangfireJobCounts = new();

    /// <summary>
    /// SignalR 连接数，按 Hub 名称分组
    /// </summary>
    private readonly ConcurrentDictionary<string, int> _signalRConnections = new();

    public MetricsService(IOptions<ObservabilityOptions> options)
    {
        var serviceName = options.Value.ServiceName;
        _meter = new Meter(serviceName);

        // HTTP 请求指标
        _httpRequestsTotal = _meter.CreateCounter<long>(
            name: "nexus_http_requests_total",
            unit: "{request}",
            description: "HTTP 请求总数");

        _httpRequestDuration = _meter.CreateHistogram<double>(
            name: "nexus_http_request_duration_seconds",
            unit: "s",
            description: "HTTP 请求持续时间（秒）");

        _httpRequestsInProgress = _meter.CreateUpDownCounter<long>(
            name: "nexus_http_requests_in_progress",
            unit: "{request}",
            description: "当前活跃 HTTP 请求数");

        // 业务指标 - Counter
        _fileOperationsTotal = _meter.CreateCounter<long>(
            name: "nexus_file_operations_total",
            unit: "{operation}",
            description: "文件操作总数");

        // 业务指标 - ObservableGauge
        _meter.CreateObservableGauge(
            name: "nexus_active_user_sessions",
            observeValue: () => Volatile.Read(ref _activeUserSessions),
            unit: "{session}",
            description: "当前活跃用户会话数");

        _meter.CreateObservableGauge(
            name: "nexus_storage_used_bytes",
            observeValue: () => Interlocked.Read(ref _storageUsedBytes),
            unit: "By",
            description: "当前存储使用量（字节）");

        // Hangfire 指标 - ObservableGauge
        _meter.CreateObservableGauge(
            name: "nexus_hangfire_queue_depth",
            observeValues: ObserveHangfireQueueDepths,
            unit: "{job}",
            description: "Hangfire 任务队列深度");

        _meter.CreateObservableGauge(
            name: "nexus_hangfire_jobs",
            observeValues: ObserveHangfireJobCounts,
            unit: "{job}",
            description: "Hangfire 各状态任务数量");

        // SignalR 指标
        _meter.CreateObservableGauge(
            name: "nexus_signalr_connections",
            observeValues: ObserveSignalRConnections,
            unit: "{connection}",
            description: "SignalR 当前连接数");

        _signalRMessagesTotal = _meter.CreateCounter<long>(
            name: "nexus_signalr_messages_total",
            unit: "{message}",
            description: "SignalR 消息总数");
    }

    /// <summary>
    /// 暴露 Meter 实例，供测试和 OpenTelemetry 注册使用
    /// </summary>
    internal Meter Meter => _meter;

    /// <inheritdoc />
    public void RecordHttpRequest(string method, string path, int statusCode, double durationMs)
    {
        _httpRequestsTotal.Add(1,
            new KeyValuePair<string, object?>("method", method),
            new KeyValuePair<string, object?>("path", path),
            new KeyValuePair<string, object?>("status_code", statusCode.ToString()));

        // 直方图仅按 method 和 path 分组（不含 status_code，避免高基数）
        // 将毫秒转换为秒，符合 Prometheus 命名约定
        _httpRequestDuration.Record(durationMs / 1000.0,
            new KeyValuePair<string, object?>("method", method),
            new KeyValuePair<string, object?>("path", path));
    }

    /// <inheritdoc />
    public void IncrementActiveRequests()
    {
        _httpRequestsInProgress.Add(1);
    }

    /// <inheritdoc />
    public void DecrementActiveRequests()
    {
        _httpRequestsInProgress.Add(-1);
    }

    /// <inheritdoc />
    public void IncrementFileOperation(string operation)
    {
        _fileOperationsTotal.Add(1,
            new KeyValuePair<string, object?>("operation", operation));
    }

    /// <inheritdoc />
    public void SetActiveUserSessions(int count)
    {
        Volatile.Write(ref _activeUserSessions, count);
    }

    /// <inheritdoc />
    public void SetStorageUsedBytes(long bytes)
    {
        Interlocked.Exchange(ref _storageUsedBytes, bytes);
    }

    /// <inheritdoc />
    public void SetHangfireQueueDepth(string queue, int depth)
    {
        _hangfireQueueDepths.AddOrUpdate(queue, depth, (_, _) => depth);
    }

    /// <inheritdoc />
    public void SetHangfireJobStatus(string status, int count)
    {
        _hangfireJobCounts.AddOrUpdate(status, count, (_, _) => count);
    }

    /// <inheritdoc />
    public void SetSignalRConnections(string hub, int count)
    {
        _signalRConnections.AddOrUpdate(hub, count, (_, _) => count);
    }

    /// <inheritdoc />
    public void IncrementSignalRMessages(string hub, string direction)
    {
        _signalRMessagesTotal.Add(1,
            new KeyValuePair<string, object?>("hub", hub),
            new KeyValuePair<string, object?>("direction", direction));
    }

    /// <summary>
    /// 观察 Hangfire 队列深度的回调函数
    /// 返回每个队列的当前深度值及其标签
    /// </summary>
    private IEnumerable<Measurement<int>> ObserveHangfireQueueDepths()
    {
        foreach (var kvp in _hangfireQueueDepths)
        {
            yield return new Measurement<int>(
                kvp.Value,
                new KeyValuePair<string, object?>("queue", kvp.Key));
        }
    }

    /// <summary>
    /// 观察 Hangfire 任务状态计数的回调函数
    /// 返回每个状态的当前任务数量及其标签
    /// </summary>
    private IEnumerable<Measurement<int>> ObserveHangfireJobCounts()
    {
        foreach (var kvp in _hangfireJobCounts)
        {
            yield return new Measurement<int>(
                kvp.Value,
                new KeyValuePair<string, object?>("status", kvp.Key));
        }
    }

    /// <summary>
    /// 观察 SignalR 连接数的回调函数
    /// 返回每个 Hub 的当前连接数及其标签
    /// </summary>
    private IEnumerable<Measurement<int>> ObserveSignalRConnections()
    {
        foreach (var kvp in _signalRConnections)
        {
            yield return new Measurement<int>(
                kvp.Value,
                new KeyValuePair<string, object?>("hub", kvp.Key));
        }
    }

    /// <summary>
    /// 释放 Meter 资源
    /// </summary>
    public void Dispose()
    {
        _meter.Dispose();
    }
}
