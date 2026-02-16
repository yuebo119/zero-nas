using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// Hangfire 后台任务服务健康检查
/// 通过 JobStorage.Current 验证 Hangfire 服务是否可用
/// Hangfire 为非核心服务，不可用时返回 Degraded（而非 Unhealthy）
/// </summary>
public class HangfireHealthCheck : IHealthCheck
{
    private readonly ILogger<HangfireHealthCheck> _logger;

    public HangfireHealthCheck(ILogger<HangfireHealthCheck> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// 执行 Hangfire 后台任务服务健康检查
    /// </summary>
    /// <param name="context">健康检查上下文</param>
    /// <param name="cancellationToken">取消令牌，用于超时控制</param>
    /// <returns>健康检查结果：服务可用返回 Healthy，不可用返回 Degraded</returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 通过 JobStorage.Current 获取存储实例
            var storage = JobStorage.Current;

            cancellationToken.ThrowIfCancellationRequested();

            // 调用 GetMonitoringApi() 验证服务可用性
            var monitoringApi = storage.GetMonitoringApi();

            cancellationToken.ThrowIfCancellationRequested();

            // 尝试获取统计信息以验证 API 可用
            var statistics = monitoringApi.GetStatistics();

            _logger.LogDebug(
                "Hangfire 后台任务服务运行正常，排队任务数: {EnqueuedCount}，处理中: {ProcessingCount}",
                statistics.Enqueued,
                statistics.Processing);

            var data = new Dictionary<string, object>
            {
                ["enqueuedCount"] = statistics.Enqueued,
                ["processingCount"] = statistics.Processing,
                ["succeededCount"] = statistics.Succeeded,
                ["failedCount"] = statistics.Failed,
                ["scheduledCount"] = statistics.Scheduled,
                ["recurringCount"] = statistics.Recurring
            };

            return Task.FromResult(
                HealthCheckResult.Healthy("Hangfire 后台任务服务运行正常", data));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Hangfire 健康检查超时");
            return Task.FromResult(
                HealthCheckResult.Degraded("Hangfire 健康检查超时"));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Hangfire 后台任务服务不可用");
            return Task.FromResult(
                HealthCheckResult.Degraded(
                    "Hangfire 后台任务服务不可用",
                    exception: ex));
        }
    }
}
