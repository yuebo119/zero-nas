using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Data;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// SQLite 数据库健康检查
/// 通过 AppDbContext 验证数据库连接是否可用
/// </summary>
public class SqliteHealthCheck : IHealthCheck
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<SqliteHealthCheck> _logger;

    public SqliteHealthCheck(AppDbContext dbContext, ILogger<SqliteHealthCheck> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// 执行 SQLite 数据库健康检查
    /// </summary>
    /// <param name="context">健康检查上下文</param>
    /// <param name="cancellationToken">取消令牌，用于超时控制</param>
    /// <returns>健康检查结果：连接成功返回 Healthy，失败返回 Unhealthy</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);

            if (canConnect)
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
