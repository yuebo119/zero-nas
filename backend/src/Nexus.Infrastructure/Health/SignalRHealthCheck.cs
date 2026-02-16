using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// SignalR 实时通信服务健康检查
/// 通过 IServiceProvider 验证 SignalR Hub 服务是否已注册到 DI 容器
/// SignalR 为非核心服务，不可用时返回 Degraded（而非 Unhealthy）
/// </summary>
public class SignalRHealthCheck : IHealthCheck
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SignalRHealthCheck> _logger;

    /// <summary>
    /// 需要检查的 Hub 类型列表
    /// 通过构造函数注入，允许灵活配置需要检查的 Hub
    /// </summary>
    private readonly Type[] _hubTypes;

    public SignalRHealthCheck(
        IServiceProvider serviceProvider,
        ILogger<SignalRHealthCheck> logger,
        IEnumerable<Type>? hubTypes = null)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _hubTypes = hubTypes?.ToArray() ?? [];
    }

    /// <summary>
    /// 执行 SignalR 健康检查
    /// 遍历所有已注册的 Hub 类型，尝试从 DI 容器解析对应的 IHubContext&lt;T&gt;
    /// </summary>
    /// <param name="context">健康检查上下文</param>
    /// <param name="cancellationToken">取消令牌，用于超时控制</param>
    /// <returns>健康检查结果：所有 Hub 可解析返回 Healthy，部分或全部不可解析返回 Degraded</returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_hubTypes.Length == 0)
            {
                _logger.LogWarning("未配置需要检查的 SignalR Hub 类型");
                return Task.FromResult(
                    HealthCheckResult.Healthy("SignalR 健康检查跳过：未配置 Hub 类型"));
            }

            var resolvedHubs = new List<string>();
            var failedHubs = new List<string>();

            foreach (var hubType in _hubTypes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 构造 IHubContext<THubType> 的泛型类型
                var hubContextType = typeof(IHubContext<>).MakeGenericType(hubType);

                try
                {
                    var hubContext = _serviceProvider.GetService(hubContextType);
                    if (hubContext != null)
                    {
                        resolvedHubs.Add(hubType.Name);
                    }
                    else
                    {
                        failedHubs.Add(hubType.Name);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "解析 Hub {HubType} 的 IHubContext 失败", hubType.Name);
                    failedHubs.Add(hubType.Name);
                }
            }

            var data = new Dictionary<string, object>
            {
                ["registeredHubs"] = resolvedHubs.ToArray(),
                ["failedHubs"] = failedHubs.ToArray(),
                ["totalChecked"] = _hubTypes.Length,
                ["resolvedCount"] = resolvedHubs.Count,
                ["failedCount"] = failedHubs.Count
            };

            if (failedHubs.Count > 0)
            {
                var failedList = string.Join(", ", failedHubs);
                _logger.LogWarning(
                    "SignalR Hub 服务部分不可用，失败: {FailedHubs}，成功: {ResolvedCount}/{TotalCount}",
                    failedList, resolvedHubs.Count, _hubTypes.Length);

                return Task.FromResult(
                    HealthCheckResult.Degraded(
                        $"SignalR Hub 服务部分不可用，失败: {failedList}",
                        data: data));
            }

            _logger.LogDebug(
                "SignalR Hub 服务全部正常，已注册 {Count} 个 Hub",
                resolvedHubs.Count);

            return Task.FromResult(
                HealthCheckResult.Healthy(
                    $"SignalR Hub 服务运行正常，已注册 {resolvedHubs.Count} 个 Hub",
                    data));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("SignalR 健康检查超时");
            return Task.FromResult(
                HealthCheckResult.Degraded("SignalR 健康检查超时"));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR 健康检查失败");
            return Task.FromResult(
                HealthCheckResult.Degraded(
                    "SignalR 健康检查失败",
                    exception: ex));
        }
    }
}
