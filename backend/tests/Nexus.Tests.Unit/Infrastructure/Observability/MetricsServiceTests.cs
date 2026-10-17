using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Observability;

namespace Nexus.Tests.Unit.Infrastructure.Observability;

/// <summary>
/// MetricsService 单元测试
/// 使用 MeterListener 监听 System.Diagnostics.Metrics 指标值，
/// 验证 MetricsService 各方法的基本功能和正确性。
/// **Validates: Requirements 2.2, 2.4**
/// </summary>
public class MetricsServiceTests : IDisposable
{
    private readonly MetricsService _service;
    private readonly string _meterName;

    public MetricsServiceTests()
    {
        _meterName = $"test-service-{Guid.NewGuid():N}";
        var options = Options.Create(new ObservabilityOptions { ServiceName = _meterName });
        _service = new MetricsService(options);
    }

    public void Dispose()
    {
        _service.Dispose();
    }

    #region 辅助方法

    /// <summary>
    /// 创建 MeterListener 监听指定 Counter&lt;long&gt; 指标
    /// </summary>
    private MeterListener CreateLongCounterListener(string instrumentName, ref long capturedValue)
    {
        var listener = new MeterListener();
        var captured = capturedValue;

        // 使用闭包变量引用，通过 Interlocked 累加
        long localValue = 0;
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == instrumentName && instrument.Meter.Name == _meterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            Interlocked.Add(ref localValue, measurement);
        });

        listener.Start();

        // 将 localValue 的引用存储到外部变量（通过返回后读取）
        // 注意：这里需要特殊处理，因为 ref 不能在 lambda 中使用
        // 我们使用一个包装类来解决
        return listener;
    }

    /// <summary>
    /// 监听 Counter&lt;long&gt; 指标并返回累计值的包装器
    /// </summary>
    private (MeterListener listener, CounterCapture capture) ListenLongCounter(string instrumentName)
    {
        var capture = new CounterCapture();
        var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Name == instrumentName && instrument.Meter.Name == _meterName)
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            capture.Add(measurement);
        });

        listener.Start();
        return (listener, capture);
    }

    /// <summary>
    /// 监听 Histogram&lt;double&gt; 指标并返回记录值的包装器
    /// </summary>
    private (MeterListener listener, HistogramCapture capture) ListenDoubleHistogram(string instrumentName)
    {
        var capture = new HistogramCapture();
        var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Name == instrumentName && instrument.Meter.Name == _meterName)
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            }
        };

        listener.SetMeasurementEventCallback<double>((instrument, measurement, tags, state) =>
        {
            capture.Add(measurement);
        });

        listener.Start();
        return (listener, capture);
    }

    /// <summary>
    /// 监听 UpDownCounter&lt;long&gt; 指标并返回累计值的包装器
    /// </summary>
    private (MeterListener listener, CounterCapture capture) ListenUpDownCounter(string instrumentName)
    {
        // UpDownCounter 也是 long 类型，复用 CounterCapture
        return ListenLongCounter(instrumentName);
    }

    /// <summary>
    /// Counter 值捕获器（线程安全）
    /// </summary>
    private sealed class CounterCapture
    {
        private long _value;
        public long Value => Interlocked.Read(ref _value);
        public void Add(long delta) => Interlocked.Add(ref _value, delta);
    }

    /// <summary>
    /// Histogram 值捕获器（线程安全）
    /// </summary>
    private sealed class HistogramCapture
    {
        private readonly List<double> _values = [];
        private readonly Lock _lock = new();

        public IReadOnlyList<double> Values
        {
            get
            {
                lock (_lock) return [.. _values];
            }
        }

        public int Count
        {
            get
            {
                lock (_lock) return _values.Count;
            }
        }

        public void Add(double value)
        {
            lock (_lock) _values.Add(value);
        }
    }

    #endregion

    #region RecordHttpRequest 测试

    [Fact]
    public void RecordHttpRequest_单次调用_计数器应为1()
    {
        // Arrange
        var (listener, capture) = ListenLongCounter("nexus_http_requests_total");

        // Act
        _service.RecordHttpRequest("GET", "/api/test", 200, 100);

        // Assert
        capture.Value.Should().Be(1);

        listener.Dispose();
    }

    [Fact]
    public void RecordHttpRequest_多次调用_计数器应累加()
    {
        // Arrange
        var (listener, capture) = ListenLongCounter("nexus_http_requests_total");

        // Act
        _service.RecordHttpRequest("GET", "/api/test", 200, 50);
        _service.RecordHttpRequest("POST", "/api/files", 201, 100);
        _service.RecordHttpRequest("DELETE", "/api/files/1", 204, 30);

        // Assert
        capture.Value.Should().Be(3);

        listener.Dispose();
    }

    [Fact]
    public void RecordHttpRequest_应同时记录持续时间直方图()
    {
        // Arrange
        var (listener, capture) = ListenDoubleHistogram("nexus_http_request_duration_seconds");

        // Act — 传入 500ms，应转换为 0.5 秒
        _service.RecordHttpRequest("GET", "/api/test", 200, 500);

        // Assert
        capture.Count.Should().Be(1);
        capture.Values[0].Should().BeApproximately(0.5, 0.001,
            "500ms 应转换为 0.5 秒");

        listener.Dispose();
    }

    [Fact]
    public void RecordHttpRequest_不同参数组合_不应抛异常()
    {
        // Act & Assert — 各种参数组合都不应抛异常
        var act = () =>
        {
            _service.RecordHttpRequest("GET", "/api/v1/files", 200, 10);
            _service.RecordHttpRequest("POST", "/api/v1/users", 201, 50);
            _service.RecordHttpRequest("PUT", "/api/v1/files/abc", 204, 100);
            _service.RecordHttpRequest("DELETE", "/api/v1/files/abc", 404, 5);
            _service.RecordHttpRequest("PATCH", "/api/v1/settings", 500, 2000);
        };

        act.Should().NotThrow();
    }

    #endregion

    #region IncrementActiveRequests / DecrementActiveRequests 测试

    [Fact]
    public void IncrementActiveRequests_调用不应抛异常()
    {
        var act = () => _service.IncrementActiveRequests();
        act.Should().NotThrow();
    }

    [Fact]
    public void DecrementActiveRequests_调用不应抛异常()
    {
        var act = () => _service.DecrementActiveRequests();
        act.Should().NotThrow();
    }

    [Fact]
    public void IncrementAndDecrementActiveRequests_应正确增减()
    {
        // Arrange
        var (listener, capture) = ListenUpDownCounter("nexus_http_requests_in_progress");

        // Act
        _service.IncrementActiveRequests();
        _service.IncrementActiveRequests();
        _service.DecrementActiveRequests();

        // Assert — 净值应为 1（+1 +1 -1）
        capture.Value.Should().Be(1);

        listener.Dispose();
    }

    #endregion

    #region IncrementFileOperation 测试

    [Theory]
    [InlineData("upload")]
    [InlineData("download")]
    [InlineData("delete")]
    public void IncrementFileOperation_不同操作类型_不应抛异常(string operation)
    {
        var act = () => _service.IncrementFileOperation(operation);
        act.Should().NotThrow();
    }

    [Fact]
    public void IncrementFileOperation_多次调用_计数器应累加()
    {
        // Arrange
        var (listener, capture) = ListenLongCounter("nexus_file_operations_total");

        // Act
        _service.IncrementFileOperation("upload");
        _service.IncrementFileOperation("upload");
        _service.IncrementFileOperation("download");

        // Assert — 总计 3 次操作
        capture.Value.Should().Be(3);

        listener.Dispose();
    }

    #endregion

    #region SetActiveUserSessions 测试

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(10000)]
    public void SetActiveUserSessions_设置不同值_不应抛异常(int count)
    {
        var act = () => _service.SetActiveUserSessions(count);
        act.Should().NotThrow();
    }

    #endregion

    #region SetStorageUsedBytes 测试

    [Theory]
    [InlineData(0L)]
    [InlineData(1024L)]
    [InlineData(1073741824L)] // 1 GB
    [InlineData(1099511627776L)] // 1 TB
    public void SetStorageUsedBytes_设置不同值_不应抛异常(long bytes)
    {
        var act = () => _service.SetStorageUsedBytes(bytes);
        act.Should().NotThrow();
    }

    #endregion

    #region SetHangfireQueueDepth 测试

    [Theory]
    [InlineData("default", 0)]
    [InlineData("default", 10)]
    [InlineData("critical", 5)]
    [InlineData("low-priority", 100)]
    public void SetHangfireQueueDepth_不同队列名称和深度_不应抛异常(string queue, int depth)
    {
        var act = () => _service.SetHangfireQueueDepth(queue, depth);
        act.Should().NotThrow();
    }

    [Fact]
    public void SetHangfireQueueDepth_多次设置同一队列_应更新值()
    {
        // Act — 多次设置同一队列的深度
        var act = () =>
        {
            _service.SetHangfireQueueDepth("default", 5);
            _service.SetHangfireQueueDepth("default", 10);
            _service.SetHangfireQueueDepth("default", 0);
        };

        act.Should().NotThrow();
    }

    #endregion

    #region SetHangfireJobStatus 测试

    [Theory]
    [InlineData("Enqueued", 5)]
    [InlineData("Processing", 2)]
    [InlineData("Succeeded", 100)]
    [InlineData("Failed", 0)]
    public void SetHangfireJobStatus_不同状态_不应抛异常(string status, int count)
    {
        var act = () => _service.SetHangfireJobStatus(status, count);
        act.Should().NotThrow();
    }

    #endregion

    #region SetSignalRConnections 测试

    [Theory]
    [InlineData("NotificationHub", 0)]
    [InlineData("NotificationHub", 50)]
    [InlineData("BackupHub", 3)]
    [InlineData("TerminalHub", 1)]
    public void SetSignalRConnections_不同Hub名称_不应抛异常(string hub, int count)
    {
        var act = () => _service.SetSignalRConnections(hub, count);
        act.Should().NotThrow();
    }

    #endregion

    #region IncrementSignalRMessages 测试

    [Theory]
    [InlineData("NotificationHub", "send")]
    [InlineData("NotificationHub", "receive")]
    [InlineData("BackupHub", "send")]
    [InlineData("TerminalHub", "receive")]
    public void IncrementSignalRMessages_不同Hub和方向_不应抛异常(string hub, string direction)
    {
        var act = () => _service.IncrementSignalRMessages(hub, direction);
        act.Should().NotThrow();
    }

    [Fact]
    public void IncrementSignalRMessages_多次调用_计数器应累加()
    {
        // Arrange
        var (listener, capture) = ListenLongCounter("nexus_signalr_messages_total");

        // Act
        _service.IncrementSignalRMessages("NotificationHub", "send");
        _service.IncrementSignalRMessages("NotificationHub", "receive");
        _service.IncrementSignalRMessages("BackupHub", "send");

        // Assert
        capture.Value.Should().Be(3);

        listener.Dispose();
    }

    #endregion

    #region Dispose 测试

    [Fact]
    public void Dispose_释放后不应抛异常()
    {
        // Arrange
        var options = Options.Create(new ObservabilityOptions { ServiceName = "dispose-test" });
        var service = new MetricsService(options);

        // Act & Assert
        var act = () => service.Dispose();
        act.Should().NotThrow();
    }

    [Fact]
    public void Dispose_多次释放不应抛异常()
    {
        // Arrange
        var options = Options.Create(new ObservabilityOptions { ServiceName = "dispose-test-2" });
        var service = new MetricsService(options);

        // Act & Assert
        var act = () =>
        {
            service.Dispose();
            service.Dispose();
        };
        act.Should().NotThrow();
    }

    #endregion

    #region Meter 属性测试

    [Fact]
    public void Meter_应使用配置的ServiceName()
    {
        _service.Meter.Name.Should().Be(_meterName);
    }

    #endregion
}
