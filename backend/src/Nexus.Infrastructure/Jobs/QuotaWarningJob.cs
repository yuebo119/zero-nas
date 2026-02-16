using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 配额警告通知后台任务
/// 定期检查所有用户的配额使用情况，发送警告通知
/// </summary>
public class QuotaWarningJob
{
    private readonly IQuotaService _quotaService;
    private readonly IUserRepository _userRepository;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<QuotaWarningJob> _logger;

    // 警告阈值
    private const double WarningThreshold = 80.0;  // 80% 警告
    private const double CriticalThreshold = 95.0; // 95% 紧急警告

    public QuotaWarningJob(
        IQuotaService quotaService,
        IUserRepository userRepository,
        IAuditService auditService,
        INotificationService notificationService,
        ILogger<QuotaWarningJob> logger)
    {
        _quotaService = quotaService;
        _userRepository = userRepository;
        _auditService = auditService;
        _notificationService = notificationService;
        _logger = logger;
    }

    /// <summary>
    /// 执行配额警告检查
    /// 检查所有用户的配额使用情况，发送 80% 和 95% 阈值通知
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行配额警告检查任务");

        try
        {
            // 获取所有活跃用户
            var users = await _userRepository.GetAllActiveUsersAsync();
            var userList = users.ToList();

            _logger.LogInformation("需要检查配额的用户数: {Count}", userList.Count);

            var warningCount = 0;
            var criticalCount = 0;

            foreach (var user in userList)
            {
                try
                {
                    var quota = await _quotaService.GetUserQuotaAsync(user.Id);
                    
                    // 跳过无限存储用户
                    if (quota == null || quota.UnlimitedStorage || quota.StorageLimit <= 0)
                    {
                        continue;
                    }

                    var usagePercent = quota.UsagePercent;

                    // 检查是否达到紧急阈值
                    if (usagePercent >= CriticalThreshold)
                    {
                        criticalCount++;
                        await SendCriticalWarningAsync(user.Id, user.Username, usagePercent, quota.StorageUsed, quota.StorageLimit);
                    }
                    // 检查是否达到警告阈值
                    else if (usagePercent >= WarningThreshold)
                    {
                        warningCount++;
                        await SendWarningAsync(user.Id, user.Username, usagePercent, quota.StorageUsed, quota.StorageLimit);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "检查用户 {UserId} 的配额警告失败", user.Id);
                }
            }

            _logger.LogInformation(
                "配额警告检查任务完成: 警告 {Warning} 人，紧急警告 {Critical} 人",
                warningCount, criticalCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "配额警告检查任务执行失败");
            throw;
        }
    }

    /// <summary>
    /// 发送警告通知（80% 阈值）
    /// </summary>
    private async Task SendWarningAsync(string userId, string username, double usagePercent, long storageUsed, long storageLimit)
    {
        _logger.LogWarning(
            "配额警告: 用户 {Username} ({UserId}) 存储使用率达到 {Percent:F1}%",
            username, userId, usagePercent);

        // 记录审计日志
        await _auditService.LogQuotaWarningAsync(userId, usagePercent, storageUsed, storageLimit);

        // 通过 SignalR 发送警告通知给用户
        var usedMB = storageUsed / (1024.0 * 1024.0);
        var limitMB = storageLimit / (1024.0 * 1024.0);
        await _notificationService.NotifyUserAsync(
            userId,
            "存储空间警告",
            $"您的存储空间已使用 {usagePercent:F1}%（{usedMB:F0} MB / {limitMB:F0} MB），请及时清理文件。",
            NotificationLevel.Warning);
    }

    /// <summary>
    /// 发送紧急警告通知（95% 阈值）
    /// </summary>
    private async Task SendCriticalWarningAsync(string userId, string username, double usagePercent, long storageUsed, long storageLimit)
    {
        _logger.LogError(
            "配额紧急警告: 用户 {Username} ({UserId}) 存储使用率达到 {Percent:F1}%，即将耗尽",
            username, userId, usagePercent);

        // 记录审计日志
        await _auditService.LogQuotaWarningAsync(userId, usagePercent, storageUsed, storageLimit);

        // 通过 SignalR 发送紧急通知给用户和管理员
        var usedMB = storageUsed / (1024.0 * 1024.0);
        var limitMB = storageLimit / (1024.0 * 1024.0);
        await _notificationService.NotifyUserAsync(
            userId,
            "存储空间紧急警告",
            $"您的存储空间已使用 {usagePercent:F1}%（{usedMB:F0} MB / {limitMB:F0} MB），即将耗尽！请立即清理文件。",
            NotificationLevel.Error);

        // 同时通知管理员
        await _notificationService.NotifyAdminsAsync(
            "用户存储空间紧急警告",
            $"用户 {username} 的存储空间已使用 {usagePercent:F1}%（{usedMB:F0} MB / {limitMB:F0} MB），即将耗尽。",
            NotificationLevel.Error);
    }
}
