using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 分片上传孤儿文件清理后台任务
/// 定期扫描分片临时目录，删除超过 24 小时未修改的分片目录
/// 解决客户端上传中断后分片文件永远不会被清理的问题
/// </summary>
public class ChunkCleanupJob(ILogger<ChunkCleanupJob> logger, IQuotaService? quotaService = null)
{
    private readonly ILogger<ChunkCleanupJob> _logger = logger;
    private readonly IQuotaService? _quotaService = quotaService;

    /// <summary>
    /// 分片临时目录（与 FileService.ChunkTempDir 保持一致）
    /// </summary>
    private static readonly string ChunkTempDir = Path.Combine(Path.GetTempPath(), "nexus-chunks");

    /// <summary>
    /// 超过此时间未修改的分片目录将被清理
    /// </summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    /// <summary>
    /// 执行分片孤儿清理
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行分片孤儿清理任务");

        try
        {
            if (!Directory.Exists(ChunkTempDir))
            {
                _logger.LogInformation("分片临时目录不存在，跳过清理");
                return;
            }

            var cutoff = DateTime.UtcNow - MaxAge;
            var cleanedCount = 0;
            var totalSize = 0L;

            // 遍历用户目录
            foreach (var userDir in Directory.GetDirectories(ChunkTempDir))
            {
                // 遍历用户下的分片目录（每个 fileId 一个子目录）
                foreach (var chunkDir in Directory.GetDirectories(userDir))
                {
                    try
                    {
                        var dirInfo = new DirectoryInfo(chunkDir);
                        var lastWrite = dirInfo.GetFiles()
                            .Select(f => f.LastWriteTimeUtc)
                            .DefaultIfEmpty(dirInfo.LastWriteTimeUtc)
                            .Max();

                        if (lastWrite < cutoff)
                        {
                            // 计算目录大小
                            var dirSize = dirInfo.GetFiles("*", SearchOption.AllDirectories)
                                .Sum(f => f.Length);

                            Directory.Delete(chunkDir, recursive: true);
                            cleanedCount++;
                            totalSize += dirSize;

                            _logger.LogDebug("清理孤儿分片目录: {Dir}, 大小: {Size} bytes", chunkDir, dirSize);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "清理分片目录失败: {Dir}", chunkDir);
                    }
                }

                // 如果用户目录已空，也清理掉
                try
                {
                    if (Directory.Exists(userDir) && !Directory.EnumerateFileSystemEntries(userDir).Any())
                    {
                        Directory.Delete(userDir);
                    }
                }
                catch { /* 忽略 */ }
            }

            if (_quotaService != null)
            {
                await ChunkQuotaReservations.CleanupExpiredAsync(_quotaService, MaxAge);
            }

            _logger.LogInformation(
                "分片孤儿清理任务完成: 清理 {Count} 个目录，释放 {Size} bytes",
                cleanedCount, totalSize);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "分片孤儿清理任务执行失败");
            throw;
        }

    }
}
