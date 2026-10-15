using System.Runtime.CompilerServices;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// SQLite 数据库健康检查（PalORM）
/// 通过 PalORM 会话池验证数据库连接是否可用
/// </summary>
public class SqliteHealthCheck : IHealthCheck
{
    private readonly DataSessionPool<SqliteProvider> _pool;
    private readonly ILogger<SqliteHealthCheck> _logger;

    public SqliteHealthCheck(DataSessionPool<SqliteProvider> pool, ILogger<SqliteHealthCheck> logger)
    {
        _pool = pool ?? throw new ArgumentNullException(nameof(pool));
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
            // 使用简单 SQL 查询验证连接（无插值孔的原样字符串也需 Factory 包装）
            await using var db = await _pool.RentAsync(cancellationToken);
            var result = await db.ScalarAsync<long>(
                FormattableStringFactory.Create("SELECT 1", Array.Empty<object?>()), false, cancellationToken);

            if (result == 1)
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
