using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.Helpers;

namespace Nexus.Infrastructure.Health;

/// <summary>
/// 磁盘空间信息提供者接口
/// 用于抽象磁盘空间查询，便于单元测试
/// </summary>
public interface IDiskSpaceInfoProvider
{
    /// <summary>
    /// 获取指定路径所在磁盘的可用空间（字节）
    /// </summary>
    long GetAvailableFreeSpace(string path);

    /// <summary>
    /// 获取指定路径所在磁盘的总空间（字节）
    /// </summary>
    long GetTotalSize(string path);
}

/// <summary>
/// 默认磁盘空间信息提供者
/// 使用 DriveInfo API 获取真实磁盘空间信息
/// </summary>
public class DriveInfoDiskSpaceProvider : IDiskSpaceInfoProvider
{
    /// <inheritdoc />
    public long GetAvailableFreeSpace(string path)
    {
        var driveInfo = new DriveInfo(Path.GetPathRoot(path)!);
        return driveInfo.AvailableFreeSpace;
    }

    /// <inheritdoc />
    public long GetTotalSize(string path)
    {
        var driveInfo = new DriveInfo(Path.GetPathRoot(path)!);
        return driveInfo.TotalSize;
    }
}

/// <summary>
/// 磁盘空间健康检查
/// 检查存储根目录所在磁盘的可用空间，根据配置阈值返回不同的健康状态
/// </summary>
public class DiskSpaceHealthCheck : IHealthCheck
{
    private readonly HealthCheckOptions _options;
    private readonly IDiskSpaceInfoProvider _diskSpaceProvider;
    private readonly ILogger<DiskSpaceHealthCheck> _logger;
    private readonly string _storagePath;

    public DiskSpaceHealthCheck(
        IOptions<HealthCheckOptions> options,
        IDiskSpaceInfoProvider diskSpaceProvider,
        ILogger<DiskSpaceHealthCheck> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(diskSpaceProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _diskSpaceProvider = diskSpaceProvider;
        _logger = logger;
        _storagePath = PathHelper.StorageRoot;
    }

    /// <summary>
    /// 内部构造函数，允许测试时注入自定义存储路径
    /// </summary>
    internal DiskSpaceHealthCheck(
        IOptions<HealthCheckOptions> options,
        IDiskSpaceInfoProvider diskSpaceProvider,
        ILogger<DiskSpaceHealthCheck> logger,
        string storagePath)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(diskSpaceProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _diskSpaceProvider = diskSpaceProvider;
        _logger = logger;
        _storagePath = storagePath;
    }

    /// <summary>
    /// 执行磁盘空间健康检查
    /// </summary>
    /// <param name="context">健康检查上下文</param>
    /// <param name="cancellationToken">取消令牌，用于超时控制</param>
    /// <returns>
    /// 健康检查结果：
    /// - 空间充足返回 Healthy
    /// - 低于警告阈值返回 Degraded
    /// - 低于临界阈值返回 Unhealthy
    /// </returns>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var availableBytes = _diskSpaceProvider.GetAvailableFreeSpace(_storagePath);
            var totalBytes = _diskSpaceProvider.GetTotalSize(_storagePath);

            var availableMB = availableBytes / (1024L * 1024L);
            var totalMB = totalBytes / (1024L * 1024L);
            var usagePercent = totalBytes > 0
                ? Math.Round((double)(totalBytes - availableBytes) / totalBytes * 100, 2)
                : 0;

            var data = new Dictionary<string, object>
            {
                ["availableMB"] = availableMB,
                ["totalMB"] = totalMB,
                ["usagePercent"] = usagePercent
            };

            // 低于临界阈值 → Unhealthy
            if (availableMB < _options.DiskSpaceCriticalThresholdMB)
            {
                _logger.LogError(
                    "磁盘空间严重不足：可用 {AvailableMB} MB，临界阈值 {ThresholdMB} MB",
                    availableMB, _options.DiskSpaceCriticalThresholdMB);

                return Task.FromResult(HealthCheckResult.Unhealthy(
                    $"磁盘空间严重不足：可用 {availableMB} MB，低于临界阈值 {_options.DiskSpaceCriticalThresholdMB} MB",
                    data: data));
            }

            // 低于警告阈值 → Degraded
            if (availableMB < _options.DiskSpaceWarningThresholdMB)
            {
                _logger.LogWarning(
                    "磁盘空间不足：可用 {AvailableMB} MB，警告阈值 {ThresholdMB} MB",
                    availableMB, _options.DiskSpaceWarningThresholdMB);

                return Task.FromResult(HealthCheckResult.Degraded(
                    $"磁盘空间不足：可用 {availableMB} MB，低于警告阈值 {_options.DiskSpaceWarningThresholdMB} MB",
                    data: data));
            }

            // 空间充足 → Healthy
            _logger.LogDebug(
                "磁盘空间正常：可用 {AvailableMB} MB / 总计 {TotalMB} MB，使用率 {UsagePercent}%",
                availableMB, totalMB, usagePercent);

            return Task.FromResult(HealthCheckResult.Healthy(
                $"磁盘空间正常：可用 {availableMB} MB / 总计 {totalMB} MB",
                data: data));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("磁盘空间健康检查超时");
            return Task.FromResult(HealthCheckResult.Unhealthy("磁盘空间健康检查超时"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "磁盘空间健康检查失败");
            return Task.FromResult(HealthCheckResult.Unhealthy(
                "磁盘空间健康检查失败",
                exception: ex));
        }
    }
}
