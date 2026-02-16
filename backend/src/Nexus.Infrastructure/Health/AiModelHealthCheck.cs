using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.AI;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// ONNX AI 模型健康检查
/// 通过 OnnxModelManager 验证 AI 模型的加载状态
/// AI 为可选功能，不可用时返回 Degraded（而非 Unhealthy）
/// </summary>
public class AiModelHealthCheck : IHealthCheck
{
    private readonly OnnxModelManager _modelManager;
    private readonly ILogger<AiModelHealthCheck> _logger;

    public AiModelHealthCheck(OnnxModelManager modelManager, ILogger<AiModelHealthCheck> logger)
    {
        _modelManager = modelManager ?? throw new ArgumentNullException(nameof(modelManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// 执行 AI 模型健康检查
    /// </summary>
    /// <param name="context">健康检查上下文</param>
    /// <param name="cancellationToken">取消令牌，用于超时控制</param>
    /// <returns>健康检查结果：已初始化返回 Healthy，未初始化返回 Degraded</returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 获取各模型的加载状态
            var modelStatus = _modelManager.GetModelStatus();

            // 构建 Data 字典，附带各模型的加载状态
            var data = new Dictionary<string, object>();
            foreach (var (modelName, isLoaded) in modelStatus)
            {
                data[modelName] = isLoaded;
            }
            data["isInitialized"] = _modelManager.IsInitialized;

            cancellationToken.ThrowIfCancellationRequested();

            if (_modelManager.IsInitialized)
            {
                _logger.LogDebug("AI 模型服务运行正常，已初始化");
                return Task.FromResult(
                    HealthCheckResult.Healthy("AI 模型服务运行正常", data));
            }

            // AI 功能可选，未初始化返回 Degraded
            _logger.LogWarning("AI 模型服务未初始化，AI 功能不可用");
            return Task.FromResult(
                HealthCheckResult.Degraded("AI 模型服务未初始化，AI 功能不可用", data: data));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("AI 模型健康检查超时");
            return Task.FromResult(
                HealthCheckResult.Degraded("AI 模型健康检查超时"));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI 模型健康检查失败");
            return Task.FromResult(
                HealthCheckResult.Degraded(
                    "AI 模型健康检查失败",
                    exception: ex));
        }
    }
}
