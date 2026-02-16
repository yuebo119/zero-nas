using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Health;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// DiskSpaceHealthCheck 单元测试
/// 验证正常路径、警告阈值、临界阈值、异常路径和超时场景
/// </summary>
public class DiskSpaceHealthCheckTests
{
    private readonly IDiskSpaceInfoProvider _mockDiskSpaceProvider;
    private readonly ILogger<DiskSpaceHealthCheck> _mockLogger;
    private readonly IOptions<HealthCheckOptions> _defaultOptions;

    /// <summary>
    /// 1 GB = 1024 MB，用于测试的常量
    /// </summary>
    private const long BytesPerMB = 1024L * 1024L;

    public DiskSpaceHealthCheckTests()
    {
        _mockDiskSpaceProvider = Substitute.For<IDiskSpaceInfoProvider>();
        _mockLogger = Substitute.For<ILogger<DiskSpaceHealthCheck>>();
        _defaultOptions = Options.Create(new HealthCheckOptions());
    }

    private DiskSpaceHealthCheck CreateSut(IOptions<HealthCheckOptions>? options = null)
    {
        return new DiskSpaceHealthCheck(
            options ?? _defaultOptions,
            _mockDiskSpaceProvider,
            _mockLogger,
            "/fake/storage/path");
    }

    private static HealthCheckContext CreateContext(DiskSpaceHealthCheck sut)
    {
        return new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "disk-space", sut, null, null)
        };
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_Options为null_应抛出ArgumentNullException()
    {
        var act = () => new DiskSpaceHealthCheck(
            null!, _mockDiskSpaceProvider, _mockLogger, "/path");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void 构造函数_DiskSpaceProvider为null_应抛出ArgumentNullException()
    {
        var act = () => new DiskSpaceHealthCheck(
            _defaultOptions, null!, _mockLogger, "/path");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        var act = () => new DiskSpaceHealthCheck(
            _defaultOptions, _mockDiskSpaceProvider, null!, "/path");
        act.Should().Throw<ArgumentNullException>();
    }

    #endregion

    #region 正常路径 - Healthy

    [Fact]
    public async Task CheckHealthAsync_空间充足_应返回Healthy()
    {
        // Arrange: 可用 2048 MB，总计 10240 MB，默认警告阈值 1024 MB
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(2048L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
        result.Data.Should().ContainKey("availableMB").WhoseValue.Should().Be(2048L);
        result.Data.Should().ContainKey("totalMB").WhoseValue.Should().Be(10240L);
        result.Data.Should().ContainKey("usagePercent");
    }

    [Fact]
    public async Task CheckHealthAsync_空间充足_Data字典应包含正确的使用率()
    {
        // Arrange: 可用 5000 MB，总计 10000 MB → 使用率 50%
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(5000L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10000L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["usagePercent"].Should().Be(50.0);
    }

    #endregion

    #region 警告阈值 - Degraded

    [Fact]
    public async Task CheckHealthAsync_低于警告阈值_应返回Degraded()
    {
        // Arrange: 可用 512 MB，默认警告阈值 1024 MB，临界阈值 256 MB
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(512L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("不足");
        result.Data.Should().ContainKey("availableMB").WhoseValue.Should().Be(512L);
    }

    [Fact]
    public async Task CheckHealthAsync_恰好等于警告阈值_应返回Degraded()
    {
        // Arrange: 可用恰好等于警告阈值（1024 MB），但 < 不满足，所以应该是 Healthy
        // 注意：条件是 availableMB < warningThreshold，等于时不触发
        // 修正：可用 1023 MB，刚好低于 1024 MB 警告阈值
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(1023L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
    }

    [Fact]
    public async Task CheckHealthAsync_恰好等于警告阈值边界_应返回Healthy()
    {
        // Arrange: 可用恰好等于警告阈值 1024 MB，不低于阈值
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(1024L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
    }

    #endregion

    #region 临界阈值 - Unhealthy

    [Fact]
    public async Task CheckHealthAsync_低于临界阈值_应返回Unhealthy()
    {
        // Arrange: 可用 100 MB，默认临界阈值 256 MB
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(100L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("严重不足");
        result.Data.Should().ContainKey("availableMB").WhoseValue.Should().Be(100L);
    }

    [Fact]
    public async Task CheckHealthAsync_可用空间为零_应返回Unhealthy()
    {
        // Arrange
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(0L);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["availableMB"].Should().Be(0L);
    }

    [Fact]
    public async Task CheckHealthAsync_恰好等于临界阈值边界_应返回Degraded()
    {
        // Arrange: 可用恰好等于临界阈值 256 MB，不低于临界阈值，但低于警告阈值
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(256L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
    }

    #endregion

    #region 自定义阈值配置

    [Fact]
    public async Task CheckHealthAsync_自定义阈值_应使用配置的阈值判断()
    {
        // Arrange: 自定义警告阈值 500 MB，临界阈值 100 MB
        var options = Options.Create(new HealthCheckOptions
        {
            DiskSpaceWarningThresholdMB = 500,
            DiskSpaceCriticalThresholdMB = 100
        });

        // 可用 200 MB → 低于警告阈值 500，高于临界阈值 100 → Degraded
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(200L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10240L * BytesPerMB);

        var sut = CreateSut(options);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
    }

    #endregion

    #region 异常路径

    [Fact]
    public async Task CheckHealthAsync_抛出异常_应返回Unhealthy并附带异常信息()
    {
        // Arrange
        var expectedException = new IOException("磁盘不可访问");
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns<long>(_ => throw expectedException);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("失败");
        result.Exception.Should().BeSameAs(expectedException);
    }

    [Fact]
    public async Task CheckHealthAsync_GetTotalSize抛出异常_应返回Unhealthy()
    {
        // Arrange
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(5000L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns<long>(_ => throw new UnauthorizedAccessException("权限不足"));

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Exception.Should().BeOfType<UnauthorizedAccessException>();
    }

    #endregion

    #region 超时场景

    [Fact]
    public async Task CheckHealthAsync_CancellationToken已取消_应返回Unhealthy超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("超时");
    }

    #endregion

    #region Data 字典验证

    [Fact]
    public async Task CheckHealthAsync_所有状态_Data字典应包含三个必需字段()
    {
        // Arrange: 测试 Healthy 状态
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(5000L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10000L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKey("availableMB");
        result.Data.Should().ContainKey("totalMB");
        result.Data.Should().ContainKey("usagePercent");
        result.Data.Should().HaveCount(3);
    }

    [Fact]
    public async Task CheckHealthAsync_Degraded状态_Data字典也应包含三个必需字段()
    {
        // Arrange
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(500L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10000L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKey("availableMB");
        result.Data.Should().ContainKey("totalMB");
        result.Data.Should().ContainKey("usagePercent");
    }

    [Fact]
    public async Task CheckHealthAsync_Unhealthy状态_Data字典也应包含三个必需字段()
    {
        // Arrange
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(50L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10000L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKey("availableMB");
        result.Data.Should().ContainKey("totalMB");
        result.Data.Should().ContainKey("usagePercent");
    }

    [Fact]
    public async Task CheckHealthAsync_使用率计算_应正确四舍五入到两位小数()
    {
        // Arrange: 可用 3333 MB，总计 10000 MB → 使用率 = (10000-3333)/10000 * 100 = 66.67%
        _mockDiskSpaceProvider.GetAvailableFreeSpace(Arg.Any<string>())
            .Returns(3333L * BytesPerMB);
        _mockDiskSpaceProvider.GetTotalSize(Arg.Any<string>())
            .Returns(10000L * BytesPerMB);

        var sut = CreateSut();
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        var usagePercent = (double)result.Data["usagePercent"]!;
        usagePercent.Should().Be(66.67);
    }

    #endregion
}
