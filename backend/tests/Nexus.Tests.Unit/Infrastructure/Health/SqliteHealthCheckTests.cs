using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Health;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// SqliteHealthCheck 单元测试
/// 验证正常路径、异常路径和超时场景
/// </summary>
public class SqliteHealthCheckTests
{
    private readonly AppDbContext _mockDbContext;
    private readonly DatabaseFacade _mockDatabaseFacade;
    private readonly ILogger<SqliteHealthCheck> _mockLogger;
    private readonly SqliteHealthCheck _sut;

    public SqliteHealthCheckTests()
    {
        _mockDbContext = Substitute.For<AppDbContext>(
            new DbContextOptions<AppDbContext>());
        _mockDatabaseFacade = Substitute.For<DatabaseFacade>(_mockDbContext);
        _mockDbContext.Database.Returns(_mockDatabaseFacade);
        _mockLogger = Substitute.For<ILogger<SqliteHealthCheck>>();
        _sut = new SqliteHealthCheck(_mockDbContext, _mockLogger);
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_DbContext为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new SqliteHealthCheck(null!, _mockLogger);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("dbContext");
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new SqliteHealthCheck(_mockDbContext, null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    #endregion

    #region 正常路径

    [Fact]
    public async Task CheckHealthAsync_数据库连接成功_应返回Healthy()
    {
        // Arrange
        _mockDatabaseFacade.CanConnectAsync(Arg.Any<CancellationToken>())
            .Returns(true);

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
    }

    [Fact]
    public async Task CheckHealthAsync_数据库连接失败_应返回Unhealthy()
    {
        // Arrange
        _mockDatabaseFacade.CanConnectAsync(Arg.Any<CancellationToken>())
            .Returns(false);

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("无法连接");
    }

    #endregion

    #region 异常路径

    [Fact]
    public async Task CheckHealthAsync_抛出异常_应返回Unhealthy并附带异常信息()
    {
        // Arrange
        var expectedException = new InvalidOperationException("数据库文件损坏");
        _mockDatabaseFacade.CanConnectAsync(Arg.Any<CancellationToken>())
            .Returns<bool>(_ => throw expectedException);

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("失败");
        result.Exception.Should().BeSameAs(expectedException);
    }

    #endregion

    #region 超时场景

    [Fact]
    public async Task CheckHealthAsync_CancellationToken已取消_应返回Unhealthy超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // 立即取消

        _mockDatabaseFacade.CanConnectAsync(Arg.Any<CancellationToken>())
            .Returns<bool>(callInfo =>
            {
                callInfo.Arg<CancellationToken>().ThrowIfCancellationRequested();
                return true;
            });

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("超时");
    }

    #endregion
}
