using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// SQLite 数据库健康检查
/// 通过 SqlSugar 验证数据库连接是否可用
/// </summary>
public class SqliteHealthCheck : IHealthCheck
{
    private readonly ISqlSugarClient _db;
    private readonly ILogger<SqliteHealthCheck> _logger;

    public SqliteHealthCheck(ISqlSugarClient db, ILogger<SqliteHealthCheck> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// 执行 SQLite 数据库健康检查
    /// </summary>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // 使用简单 SQL 查询验证连接
            var result = await _db.Ado.GetScalarAsync("SELECT 1");

            if (result != null)
            {
                _logger.LogDebug("SQLite 数据库连接正常");
                return HealthCheckResult.Healthy("SQLite 数据库连接正常");
            }

            _logger.LogWarning("SQLite 数据库无法连接");
            return HealthCheckResult.Unhealthy("SQLite 数据库无法连接");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("SQLite 数据库健康检查超时");
            return HealthCheckResult.Unhealthy("SQLite 数据库健康检查超时");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SQLite 数据库健康检查失败");
            return HealthCheckResult.Unhealthy(
                "SQLite 数据库健康检查失败",
                exception: ex);
        }
    }
}
