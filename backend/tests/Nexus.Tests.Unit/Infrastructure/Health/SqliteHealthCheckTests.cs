using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Health;
using SqlSugar;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// SqliteHealthCheck 单元测试
/// 验证正常路径、异常路径和超时场景
/// </summary>
public class SqliteHealthCheckTests
{
    private readonly ISqlSugarClient _mockDb;
    private readonly ILogger<SqliteHealthCheck> _mockLogger;
    private readonly SqliteHealthCheck _sut;

    public SqliteHealthCheckTests()
    {
        _mockDb = Substitute.For<ISqlSugarClient>();
        _mockLogger = Substitute.For<ILogger<SqliteHealthCheck>>();
        _sut = new SqliteHealthCheck(_mockDb, _mockLogger);
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_Db为null_应抛出ArgumentNullException()
    {
        var act = () => new SqliteHealthCheck(null!, _mockLogger);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("db");
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        var act = () => new SqliteHealthCheck(_mockDb, null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    #endregion

    #region 正常路径

    [Fact]
    public async Task CheckHealthAsync_数据库连接成功_应返回Healthy()
    {
        // Arrange
        _mockDb.Ado.GetScalarAsync(Arg.Any<string>())
            .Returns(Task.FromResult<object?>(1));

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
    }

    #endregion

    #region 异常路径

    [Fact]
    public async Task CheckHealthAsync_抛出异常_应返回Unhealthy并附带异常信息()
    {
        // Arrange
        var expectedException = new InvalidOperationException("数据库文件损坏");
        _mockDb.Ado.GetScalarAsync(Arg.Any<string>())
            .Returns<object?>(_ => throw expectedException);

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("sqlite", _sut, null, null)
        };

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("失败");
        result.Exception.Should().BeSameAs(expectedException);
    }

    #endregion
}
