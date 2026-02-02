using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 审计日志清理后台任务
/// 定期清理超过保留期限的审计日志
/// </summary>
public class AuditCleanupJob
{
    private readonly IAuditService _auditService;
    private readonly ILogger<AuditCleanupJob> _logger;

    public AuditCleanupJob(
        IAuditService auditService,
        ILogger<AuditCleanupJob> logger)
    {
        _auditService = auditService;
        _logger = logger;
    }

    /// <summary>
    /// 执行审计日志清理
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行审计日志清理任务");

        try
        {
            // 获取清理设置
            var settings = await _auditService.GetCleanupSettingsAsync();

            if (!settings.Enabled)
            {
                _logger.LogInformation("审计日志自动清理已禁用，跳过执行");
                return;
            }

            // 执行清理
            var deletedCount = await _auditService.CleanupLogsAsync();

            _logger.LogInformation(
                "审计日志清理任务完成: 删除 {Count} 条日志，保留期限 {Days} 天",
                deletedCount, settings.RetentionDays);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "审计日志清理任务执行失败");
            throw;
        }
    }
}

