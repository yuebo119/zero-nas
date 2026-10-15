using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Health;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// SqliteHealthCheck 单元测试
/// 验证正常路径、异常路径和超时场景。
/// PalORM 迁移说明：DataSessionPool 是具体类无法 mock，改用真实临时 SQLite 库；
/// 异常路径通过指向不存在目录的库路径复现。
/// </summary>
public class SqliteHealthCheckTests : IDisposable
{
    private readonly string _dbFile;
    private readonly DataSessionPool<PalSqliteProvider> _pool;
    private readonly ILogger<SqliteHealthCheck> _mockLogger;
    private readonly SqliteHealthCheck _sut;

    public SqliteHealthCheckTests()
    {
        _dbFile = Path.Combine(Path.GetTempPath(), $"nexus_health_{Guid.NewGuid():N}.db");
        _pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={_dbFile}" }, maxIdleSize: 2);
        _mockLogger = Substitute.For<ILogger<SqliteHealthCheck>>();
        _sut = new SqliteHealthCheck(_pool, _mockLogger);
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_Db为null_应抛出ArgumentNullException()
    {
        var act = () => new SqliteHealthCheck(null!, _mockLogger);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("pool");
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        var act = () => new SqliteHealthCheck(_pool, null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    #endregion

    #region 正常路径

    [Fact]
    public async Task CheckHealthAsync_数据库连接成功_应返回Healthy()
    {
        // Arrange：真实临时库，SELECT 1 应返回 1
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
        // Arrange：指向不存在目录的库路径，租约会话执行 SQL 必然抛错
        var brokenDir = Path.Combine(Path.GetTempPath(), $"no_such_dir_{Guid.NewGuid():N}");
        var brokenPool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={Path.Combine(brokenDir, "broken.db")}" }, maxIdleSize: 1);
        var brokenCheck = new SqliteHealthCheck(brokenPool, _mockLogger);

        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("sqlite", _sut, null, null)
        };

        // Act
        var result = await brokenCheck.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("失败");
        result.Exception.Should().NotBeNull();
    }

    #endregion

    public void Dispose()
    {
        if (_pool is IAsyncDisposable ap) ap.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbFile + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
        GC.SuppressFinalize(this);
    }
}
