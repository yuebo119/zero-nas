using Hangfire;
using Hangfire.Storage;
using Hangfire.Storage.Monitoring;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Health;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// HangfireHealthCheck 单元测试
/// 验证正常路径、异常路径和超时场景
/// 注意：由于 JobStorage.Current 是静态属性，测试通过设置/清理该静态属性来控制行为
/// </summary>
public class HangfireHealthCheckTests : IDisposable
{
    private readonly ILogger<HangfireHealthCheck> _mockLogger;
    private readonly HangfireHealthCheck _sut;
    private readonly JobStorage? _originalStorage;

    public HangfireHealthCheckTests()
    {
        _mockLogger = Substitute.For<ILogger<HangfireHealthCheck>>();
        _sut = new HangfireHealthCheck(_mockLogger);

        // 保存原始的 JobStorage.Current，以便测试后恢复
        try
        {
            _originalStorage = JobStorage.Current;
        }
        catch
        {
            _originalStorage = null;
        }
    }

    public void Dispose()
    {
        // 恢复原始的 JobStorage.Current
        if (_originalStorage != null)
        {
            JobStorage.Current = _originalStorage;
        }
    }

    private static HealthCheckContext CreateContext(HangfireHealthCheck sut)
    {
        return new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "hangfire", sut, failureStatus: null, tags: null)
        };
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new HangfireHealthCheck(null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    #endregion

    #region 正常路径

    [Fact]
    public async Task CheckHealthAsync_Hangfire服务可用_应返回Healthy()
    {
        // Arrange
        var mockStorage = Substitute.For<JobStorage>();
        var mockMonitoringApi = Substitute.For<IMonitoringApi>();
        mockMonitoringApi.GetStatistics().Returns(new StatisticsDto
        {
            Enqueued = 5,
            Processing = 2,
            Succeeded = 100,
            Failed = 1,
            Scheduled = 3,
            Recurring = 2
        });
        mockStorage.GetMonitoringApi().Returns(mockMonitoringApi);
        JobStorage.Current = mockStorage;

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
        result.Data.Should().ContainKey("enqueuedCount");
        result.Data["enqueuedCount"].Should().Be((long)5);
        result.Data.Should().ContainKey("processingCount");
        result.Data["processingCount"].Should().Be((long)2);
    }

    [Fact]
    public async Task CheckHealthAsync_Hangfire服务可用_Data应包含完整统计信息()
    {
        // Arrange
        var mockStorage = Substitute.For<JobStorage>();
        var mockMonitoringApi = Substitute.For<IMonitoringApi>();
        mockMonitoringApi.GetStatistics().Returns(new StatisticsDto
        {
            Enqueued = 10,
            Processing = 3,
            Succeeded = 200,
            Failed = 5,
            Scheduled = 7,
            Recurring = 4
        });
        mockStorage.GetMonitoringApi().Returns(mockMonitoringApi);
        JobStorage.Current = mockStorage;

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().HaveCount(6);
        result.Data.Should().ContainKeys(
            "enqueuedCount", "processingCount", "succeededCount",
            "failedCount", "scheduledCount", "recurringCount");
    }

    #endregion

    #region 异常路径

    [Fact]
    public async Task CheckHealthAsync_JobStorage未初始化_应返回Degraded()
    {
        // Arrange
        // 不设置 JobStorage.Current，让它抛出 InvalidOperationException
        // 通过设置一个会抛异常的 mock 来模拟
        var mockStorage = Substitute.For<JobStorage>();
        mockStorage.GetMonitoringApi()
            .Returns<IMonitoringApi>(_ => throw new InvalidOperationException("JobStorage has not been initialized."));
        JobStorage.Current = mockStorage;

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("不可用");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_GetStatistics抛出异常_应返回Degraded()
    {
        // Arrange
        var mockStorage = Substitute.For<JobStorage>();
        var mockMonitoringApi = Substitute.For<IMonitoringApi>();
        mockMonitoringApi.GetStatistics()
            .Returns<StatisticsDto>(_ => throw new Exception("存储连接失败"));
        mockStorage.GetMonitoringApi().Returns(mockMonitoringApi);
        JobStorage.Current = mockStorage;

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("不可用");
        result.Exception.Should().NotBeNull();
    }

    #endregion

    #region 超时场景

    [Fact]
    public async Task CheckHealthAsync_CancellationToken已取消_应返回Degraded超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // 立即取消

        var mockStorage = Substitute.For<JobStorage>();
        JobStorage.Current = mockStorage;

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("超时");
    }

    #endregion
}
