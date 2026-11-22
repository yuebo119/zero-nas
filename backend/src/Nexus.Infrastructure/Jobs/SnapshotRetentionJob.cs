using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 过期快照清理任务 - 每天凌晨 4:30 执行
/// 保留期内与 WORM 锁定中的快照跳过
/// </summary>
public class SnapshotRetentionJob(
    ISnapshotService snapshotService,
    ILogger<SnapshotRetentionJob> logger)
{
    private readonly ISnapshotService _snapshotService = snapshotService;
    private readonly ILogger<SnapshotRetentionJob> _logger = logger;

    /// <summary>
    /// 执行过期快照清理
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行过期快照清理任务");

        try
        {
            var deleted = await _snapshotService.CleanupExpiredAsync();
            _logger.LogInformation("过期快照清理完成，删除 {Count} 个", deleted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "过期快照清理任务执行失败");
        }
    }
}
