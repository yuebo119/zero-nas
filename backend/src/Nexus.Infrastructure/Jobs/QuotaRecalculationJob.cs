using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 配额重新计算后台任务
/// 定期重新计算所有用户的存储使用量，确保配额数据准确
/// </summary>
public class QuotaRecalculationJob
{
    private readonly IQuotaService _quotaService;
    private readonly IUserRepository _userRepository;
    private readonly ILogger<QuotaRecalculationJob> _logger;

    public QuotaRecalculationJob(
        IQuotaService quotaService,
        IUserRepository userRepository,
        ILogger<QuotaRecalculationJob> logger)
    {
        _quotaService = quotaService;
        _userRepository = userRepository;
        _logger = logger;
    }

    /// <summary>
    /// 执行配额重新计算
    /// 每小时执行一次，批量重新计算所有用户的存储使用量
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行配额重新计算任务");

        try
        {
            // 获取所有活跃用户
            var users = await _userRepository.GetAllActiveUsersAsync();
            var userList = users.ToList();
            
            _logger.LogInformation("需要重新计算配额的用户数: {Count}", userList.Count);

            var successCount = 0;
            var failedCount = 0;
            var totalDifference = 0L;

            foreach (var user in userList)
            {
                try
                {
                    // 获取当前记录的使用量
                    var currentQuota = await _quotaService.GetUserQuotaAsync(user.Id);
                    var oldUsed = currentQuota?.StorageUsed ?? 0;

                    // 重新计算实际使用量
                    var actualUsed = await _quotaService.RecalculateStorageUsedAsync(user.Id);

                    // 记录差异
                    var difference = actualUsed - oldUsed;
                    if (difference != 0)
                    {
                        totalDifference += Math.Abs(difference);
                        _logger.LogDebug(
                            "用户 {UserId} 配额差异: 记录值 {Old} 字节，实际值 {Actual} 字节，差异 {Diff} 字节",
                            user.Id, oldUsed, actualUsed, difference);
                    }

                    successCount++;
                }
                catch (Exception ex)
                {
                    failedCount++;
                    _logger.LogWarning(ex, "重新计算用户 {UserId} 的配额失败", user.Id);
                }
            }

            _logger.LogInformation(
                "配额重新计算任务完成: 成功 {Success}，失败 {Failed}，总差异 {Diff} 字节",
                successCount, failedCount, totalDifference);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "配额重新计算任务执行失败");
            throw;
        }
    }
}
