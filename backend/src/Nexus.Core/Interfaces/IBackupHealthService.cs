using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 备份健康检查服务接口
/// 用于监控备份系统的整体健康状态
/// 需求: 7.1, 7.2, 7.3, 7.4, 7.6
/// </summary>
public interface IBackupHealthService
{
    /// <summary>
    /// 获取当前健康状态
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>健康状态</returns>
    Task<HealthStatusDto> GetHealthStatusAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 执行健康检查
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>健康状态</returns>
    Task<HealthStatusDto> RunHealthCheckAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 检查存储空间
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>存储空间检查结果</returns>
    Task<HealthCheckDto> CheckStorageSpaceAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 检查备份计划超时
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>备份计划超时检查结果</returns>
    Task<HealthCheckDto> CheckBackupPlanTimeoutAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 检查失败任务
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>失败任务检查结果</returns>
    Task<HealthCheckDto> CheckFailedTasksAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 检查备份目标可访问性
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>目标可访问性检查结果</returns>
    Task<HealthCheckDto> CheckBackupTargetsAccessibleAsync(CancellationToken cancellationToken = default);
}
