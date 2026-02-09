using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 存储使用历史记录后台任务
/// 每天记录所有用户的存储使用量，用于趋势统计
/// </summary>
public class StorageUsageHistoryJob
{
    private readonly IQuotaRepository _quotaRepository;
    private readonly IUserRepository _userRepository;
    private readonly ILogger<StorageUsageHistoryJob> _logger;

    public StorageUsageHistoryJob(
        IQuotaRepository quotaRepository,
        IUserRepository userRepository,
        ILogger<StorageUsageHistoryJob> logger)
    {
        _quotaRepository = quotaRepository;
        _userRepository = userRepository;
        _logger = logger;
    }

    /// <summary>
    /// 执行存储使用历史记录
    /// 每天执行一次，记录所有用户的存储使用量
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行存储使用历史记录任务");

        try
        {
            var today = DateTime.UtcNow.Date;

            // 获取所有活跃用户
            var users = await _userRepository.GetAllActiveUsersAsync();
            var userList = users.ToList();

            _logger.LogInformation("需要记录存储历史的用户数: {Count}", userList.Count);

            var successCount = 0;
            var failedCount = 0;
            var skippedCount = 0;

            foreach (var user in userList)
            {
                try
                {
                    // 检查今天是否已经记录过
                    var existingRecord = await _quotaRepository.GetStorageUsageHistoryAsync(user.Id, today, today.AddDays(1));
                    if (existingRecord.Any())
                    {
                        skippedCount++;
                        continue;
                    }

                    // 获取用户当前配额
                    var quota = await _quotaRepository.GetByUserIdAsync(user.Id);
                    if (quota == null)
                    {
                        skippedCount++;
                        continue;
                    }

                    // 记录存储使用历史
                    await _quotaRepository.AddStorageUsageHistoryAsync(user.Id, quota.StorageUsed, today);
                    successCount++;
                }
                catch (Exception ex)
                {
                    failedCount++;
                    _logger.LogWarning(ex, "记录用户 {UserId} 的存储历史失败", user.Id);
                }
            }

            _logger.LogInformation(
                "存储使用历史记录任务完成: 成功 {Success}，失败 {Failed}，跳过 {Skipped}",
                successCount, failedCount, skippedCount);

            // 清理旧的历史记录（保留 90 天）
            await CleanupOldHistoryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "存储使用历史记录任务执行失败");
            throw;
        }
    }

    /// <summary>
    /// 清理旧的历史记录
    /// </summary>
    private async Task CleanupOldHistoryAsync()
    {
        try
        {
            var cutoffDate = DateTime.UtcNow.Date.AddDays(-90);
            var deletedCount = await _quotaRepository.DeleteStorageUsageHistoryBeforeDateAsync(cutoffDate);

            if (deletedCount > 0)
            {
                _logger.LogInformation("清理了 {Count} 条 90 天前的存储历史记录", deletedCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "清理旧的存储历史记录失败");
        }
    }
}
