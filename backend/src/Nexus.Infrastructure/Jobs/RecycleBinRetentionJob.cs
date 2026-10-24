using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 回收站保留期清理任务 - 每天凌晨 3:30 执行。
/// 永久删除超过保留期的回收站项：回收站的物理文件既不占配额也没有上限，
/// 长期不清理会持续占用磁盘。保留天数由系统设置 recycle.retention_days 控制，
/// 0 或负数表示不自动清理（由用户手动清空）。
/// </summary>
public class RecycleBinRetentionJob(
    IFileService fileService,
    ILogger<RecycleBinRetentionJob> logger)
{
    private readonly IFileService _fileService = fileService;
    private readonly ILogger<RecycleBinRetentionJob> _logger = logger;

    /// <summary>
    /// 执行回收站保留期清理
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行回收站保留期清理任务");

        try
        {
            var deleted = await _fileService.CleanupExpiredRecycleBinAsync();
            _logger.LogInformation("回收站保留期清理完成，删除 {Count} 项", deleted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回收站保留期清理任务执行失败");
        }
    }
}