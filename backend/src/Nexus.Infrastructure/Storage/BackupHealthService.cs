using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// 备份健康检查服务实现
/// 用于监控备份系统的整体健康状态
/// 需求: 7.1, 7.2, 7.3, 7.4, 7.6
/// </summary>
public class BackupHealthService : IBackupHealthService
{
    private readonly ILogger<BackupHealthService> _logger;
    private readonly IBackupRepository _backupRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly IMemoryCache _cache;
    
    /// <summary>
    /// 存储空间警告阈值（10GB）
    /// </summary>
    private const long StorageWarningThreshold = 10L * 1024 * 1024 * 1024;
    
    /// <summary>
    /// 存储空间错误阈值（1GB）
    /// </summary>
    private const long StorageErrorThreshold = 1L * 1024 * 1024 * 1024;
    
    /// <summary>
    /// 备份超时倍数（超过预期间隔的倍数视为超时）
    /// </summary>
    private const int BackupTimeoutMultiplier = 2;
    
    /// <summary>
    /// 检查失败任务的历史记录数量
    /// </summary>
    private const int FailedTaskCheckCount = 5;
    
    /// <summary>
    /// 缓存键
    /// </summary>
    private const string HealthStatusCacheKey = "backup-health-status";
    
    /// <summary>
    /// 缓存有效期（秒）
    /// </summary>
    private const int CacheDurationSeconds = 300;

    public BackupHealthService(
        ILogger<BackupHealthService> logger,
        IBackupRepository backupRepository,
        IStorageProvider storageProvider,
        IMemoryCache cache)
    {
        _logger = logger;
        _backupRepository = backupRepository;
        _storageProvider = storageProvider;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<HealthStatusDto> GetHealthStatusAsync(CancellationToken cancellationToken = default)
    {
        // 使用 IMemoryCache 缓存（Scoped 服务每次请求新实例，实例字段无法跨请求缓存）
        if (_cache.TryGetValue(HealthStatusCacheKey, out HealthStatusDto? cached) && cached != null)
        {
            return cached;
        }
        
        // 执行健康检查
        return await RunHealthCheckAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<HealthStatusDto> RunHealthCheckAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("开始执行备份系统健康检查");
        
        var checks = new List<HealthCheckDto>();
        var checkTime = DateTime.UtcNow;
        
        try
        {
            // 并行执行所有健康检查
            var checkTasks = new[]
            {
                CheckStorageSpaceAsync(cancellationToken),
                CheckBackupPlanTimeoutAsync(cancellationToken),
                CheckFailedTasksAsync(cancellationToken),
                CheckBackupTargetsAccessibleAsync(cancellationToken)
            };
            
            var results = await Task.WhenAll(checkTasks);
            checks.AddRange(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "执行健康检查时发生错误");
            checks.Add(new HealthCheckDto
            {
                Name = "系统检查",
                Status = HealthCheckStatus.Fail,
                Message = "健康检查执行失败",
                Suggestion = "请检查系统日志获取详细错误信息",
                CheckTime = checkTime
            });
        }
        
        // 计算整体状态
        var overall = AggregateHealthStatus(checks);
        
        // 计算摘要
        var summary = new HealthSummaryDto
        {
            PassCount = checks.Count(c => c.Status == HealthCheckStatus.Pass),
            WarningCount = checks.Count(c => c.Status == HealthCheckStatus.Warning),
            FailCount = checks.Count(c => c.Status == HealthCheckStatus.Fail),
            TotalCount = checks.Count
        };
        
        var healthStatus = new HealthStatusDto
        {
            Overall = overall,
            Checks = checks,
            LastCheckTime = checkTime,
            Summary = summary
        };
        
        // 更新缓存（使用 IMemoryCache，跨请求生效）
        _cache.Set(HealthStatusCacheKey, healthStatus, TimeSpan.FromSeconds(CacheDurationSeconds));
        
        _logger.LogInformation(
            "健康检查完成: Overall={Overall}, Pass={Pass}, Warning={Warning}, Fail={Fail}",
            overall, summary.PassCount, summary.WarningCount, summary.FailCount);
        
        return healthStatus;
    }


    /// <inheritdoc />
    public async Task<HealthCheckDto> CheckStorageSpaceAsync(CancellationToken cancellationToken = default)
    {
        var checkTime = DateTime.UtcNow;
        
        try
        {
            // 获取所有备份计划的目标路径
            var plans = await _backupRepository.GetPlansAsync(cancellationToken);
            var destinationPaths = plans
                .Select(p => p.DestinationPath)
                .Distinct()
                .ToList();
            
            if (!destinationPaths.Any())
            {
                return new HealthCheckDto
                {
                    Name = "存储空间",
                    Status = HealthCheckStatus.Pass,
                    Message = "没有配置备份计划",
                    CheckTime = checkTime
                };
            }
            
            // 检查每个目标路径的可用空间
            var minAvailableSpace = long.MaxValue;
            var criticalPath = string.Empty;
            
            foreach (var path in destinationPaths)
            {
                try
                {
                    var driveInfo = new DriveInfo(Path.GetPathRoot(path) ?? path);
                    if (driveInfo.AvailableFreeSpace < minAvailableSpace)
                    {
                        minAvailableSpace = driveInfo.AvailableFreeSpace;
                        criticalPath = path;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "无法获取路径 {Path} 的存储空间信息", path);
                }
            }
            
            if (minAvailableSpace == long.MaxValue)
            {
                return new HealthCheckDto
                {
                    Name = "存储空间",
                    Status = HealthCheckStatus.Warning,
                    Message = "无法获取存储空间信息",
                    Suggestion = "请检查备份目标路径是否可访问",
                    CheckTime = checkTime
                };
            }
            
            // 根据可用空间判断状态
            string status;
            string message;
            string? suggestion = null;
            
            if (minAvailableSpace < StorageErrorThreshold)
            {
                status = HealthCheckStatus.Fail;
                message = $"存储空间严重不足: {FormatSize(minAvailableSpace)} 可用";
                suggestion = "请立即清理磁盘空间或更换存储位置";
            }
            else if (minAvailableSpace < StorageWarningThreshold)
            {
                status = HealthCheckStatus.Warning;
                message = $"存储空间不足: {FormatSize(minAvailableSpace)} 可用";
                suggestion = "建议清理旧备份或扩展存储空间";
            }
            else
            {
                status = HealthCheckStatus.Pass;
                message = $"存储空间充足: {FormatSize(minAvailableSpace)} 可用";
            }
            
            return new HealthCheckDto
            {
                Name = "存储空间",
                Status = status,
                Message = message,
                Suggestion = suggestion,
                CheckTime = checkTime,
                Data = new Dictionary<string, object>
                {
                    ["availableSpace"] = minAvailableSpace,
                    ["criticalPath"] = criticalPath
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查存储空间时发生错误");
            return new HealthCheckDto
            {
                Name = "存储空间",
                Status = HealthCheckStatus.Fail,
                Message = "存储空间检查失败",
                Suggestion = "请检查系统日志获取详细错误信息",
                CheckTime = checkTime
            };
        }
    }

    /// <inheritdoc />
    public async Task<HealthCheckDto> CheckBackupPlanTimeoutAsync(CancellationToken cancellationToken = default)
    {
        var checkTime = DateTime.UtcNow;
        
        try
        {
            var enabledPlans = await _backupRepository.GetEnabledPlansAsync(cancellationToken);
            
            if (!enabledPlans.Any())
            {
                return new HealthCheckDto
                {
                    Name = "备份计划超时",
                    Status = HealthCheckStatus.Pass,
                    Message = "没有启用的备份计划",
                    CheckTime = checkTime
                };
            }
            
            var timeoutPlans = new List<string>();
            
            foreach (var plan in enabledPlans)
            {
                if (plan.LastRunTime == null)
                {
                    // 从未执行过的计划，检查是否超过预期时间
                    continue;
                }
                
                var expectedInterval = GetExpectedIntervalFromJson(plan.ScheduleJson);
                var timeSinceLastRun = DateTime.UtcNow - plan.LastRunTime.Value;
                
                // 如果超过预期间隔的2倍，视为超时
                if (timeSinceLastRun.TotalSeconds > expectedInterval.TotalSeconds * BackupTimeoutMultiplier)
                {
                    timeoutPlans.Add(plan.Name);
                }
            }
            
            if (timeoutPlans.Any())
            {
                return new HealthCheckDto
                {
                    Name = "备份计划超时",
                    Status = HealthCheckStatus.Warning,
                    Message = $"{timeoutPlans.Count} 个备份计划超时未执行",
                    Suggestion = $"请检查以下计划: {string.Join(", ", timeoutPlans)}",
                    CheckTime = checkTime,
                    Data = new Dictionary<string, object>
                    {
                        ["timeoutPlans"] = timeoutPlans
                    }
                };
            }
            
            return new HealthCheckDto
            {
                Name = "备份计划超时",
                Status = HealthCheckStatus.Pass,
                Message = "所有备份计划按时执行",
                CheckTime = checkTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查备份计划超时时发生错误");
            return new HealthCheckDto
            {
                Name = "备份计划超时",
                Status = HealthCheckStatus.Fail,
                Message = "备份计划超时检查失败",
                Suggestion = "请检查系统日志获取详细错误信息",
                CheckTime = checkTime
            };
        }
    }


    /// <inheritdoc />
    public async Task<HealthCheckDto> CheckFailedTasksAsync(CancellationToken cancellationToken = default)
    {
        var checkTime = DateTime.UtcNow;
        
        try
        {
            var plans = await _backupRepository.GetPlansAsync(cancellationToken);
            var plansWithFailures = new List<string>();
            var totalFailures = 0;
            
            // 并行查询所有计划的历史记录，避免 N+1 串行查询
            var historyTasks = plans.Select(plan => 
                _backupRepository.GetHistoryByPlanAsync(plan.Id, cancellationToken));
            var allHistories = await Task.WhenAll(historyTasks);
            
            for (var i = 0; i < plans.Count; i++)
            {
                var recentHistory = allHistories[i]
                    .OrderByDescending(h => h.StartTime)
                    .Take(FailedTaskCheckCount)
                    .ToList();
                
                var failedCount = recentHistory.Count(h => h.Status == "Failed");
                
                if (failedCount > 0)
                {
                    plansWithFailures.Add($"{plans[i].Name} ({failedCount}/{recentHistory.Count} 失败)");
                    totalFailures += failedCount;
                }
            }
            
            if (plansWithFailures.Any())
            {
                var status = totalFailures >= 3 ? HealthCheckStatus.Fail : HealthCheckStatus.Warning;
                
                return new HealthCheckDto
                {
                    Name = "失败任务",
                    Status = status,
                    Message = $"最近 {FailedTaskCheckCount} 次执行中有 {totalFailures} 次失败",
                    Suggestion = $"请检查以下计划: {string.Join("; ", plansWithFailures)}",
                    CheckTime = checkTime,
                    Data = new Dictionary<string, object>
                    {
                        ["totalFailures"] = totalFailures,
                        ["plansWithFailures"] = plansWithFailures
                    }
                };
            }
            
            return new HealthCheckDto
            {
                Name = "失败任务",
                Status = HealthCheckStatus.Pass,
                Message = "最近备份任务全部成功",
                CheckTime = checkTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查失败任务时发生错误");
            return new HealthCheckDto
            {
                Name = "失败任务",
                Status = HealthCheckStatus.Fail,
                Message = "失败任务检查失败",
                Suggestion = "请检查系统日志获取详细错误信息",
                CheckTime = checkTime
            };
        }
    }

    /// <inheritdoc />
    public async Task<HealthCheckDto> CheckBackupTargetsAccessibleAsync(CancellationToken cancellationToken = default)
    {
        var checkTime = DateTime.UtcNow;
        
        try
        {
            var plans = await _backupRepository.GetPlansAsync(cancellationToken);
            var inaccessiblePaths = new List<string>();
            
            var destinationPaths = plans
                .Select(p => p.DestinationPath)
                .Distinct()
                .ToList();
            
            foreach (var path in destinationPaths)
            {
                try
                {
                    // 检查目录是否存在且可写
                    if (!Directory.Exists(path))
                    {
                        inaccessiblePaths.Add($"{path} (不存在)");
                        continue;
                    }
                    
                    // 尝试创建临时文件测试写入权限
                    var testFile = Path.Combine(path, $".health_check_{Guid.NewGuid():N}");
                    try
                    {
                        await File.WriteAllTextAsync(testFile, "test", cancellationToken);
                        File.Delete(testFile);
                    }
                    catch
                    {
                        inaccessiblePaths.Add($"{path} (无写入权限)");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "检查路径 {Path} 可访问性时发生错误", path);
                    inaccessiblePaths.Add($"{path} (访问错误)");
                }
            }
            
            if (inaccessiblePaths.Any())
            {
                return new HealthCheckDto
                {
                    Name = "备份目标可访问性",
                    Status = HealthCheckStatus.Fail,
                    Message = $"{inaccessiblePaths.Count} 个备份目标不可访问",
                    Suggestion = $"请检查以下路径: {string.Join("; ", inaccessiblePaths)}",
                    CheckTime = checkTime,
                    Data = new Dictionary<string, object>
                    {
                        ["inaccessiblePaths"] = inaccessiblePaths
                    }
                };
            }
            
            return new HealthCheckDto
            {
                Name = "备份目标可访问性",
                Status = HealthCheckStatus.Pass,
                Message = "所有备份目标可正常访问",
                CheckTime = checkTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查备份目标可访问性时发生错误");
            return new HealthCheckDto
            {
                Name = "备份目标可访问性",
                Status = HealthCheckStatus.Fail,
                Message = "备份目标可访问性检查失败",
                Suggestion = "请检查系统日志获取详细错误信息",
                CheckTime = checkTime
            };
        }
    }

    /// <summary>
    /// 聚合健康状态
    /// 需求: 属性 16 - 健康状态聚合正确性
    /// </summary>
    /// <param name="checks">检查结果列表</param>
    /// <returns>整体状态</returns>
    private static string AggregateHealthStatus(List<HealthCheckDto> checks)
    {
        // 如果存在任何失败，整体状态为 error
        if (checks.Any(c => c.Status == HealthCheckStatus.Fail))
        {
            return OverallHealthStatus.Error;
        }
        
        // 如果存在任何警告，整体状态为 warning
        if (checks.Any(c => c.Status == HealthCheckStatus.Warning))
        {
            return OverallHealthStatus.Warning;
        }
        
        // 所有检查都通过，整体状态为 healthy
        return OverallHealthStatus.Healthy;
    }

    /// <summary>
    /// 获取备份计划的预期执行间隔（从 JSON 配置）
    /// </summary>
    /// <param name="scheduleJson">调度配置 JSON</param>
    /// <returns>预期间隔</returns>
    private static TimeSpan GetExpectedIntervalFromJson(string scheduleJson)
    {
        try
        {
            if (string.IsNullOrEmpty(scheduleJson) || scheduleJson == "{}")
            {
                return TimeSpan.FromDays(1); // 默认每天
            }
            
            var schedule = System.Text.Json.JsonSerializer.Deserialize<ScheduleConfig>(
                scheduleJson,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );
            
            if (schedule == null)
            {
                return TimeSpan.FromDays(1);
            }
            
            return schedule.Frequency?.ToLowerInvariant() switch
            {
                "hourly" => TimeSpan.FromHours(1),
                "daily" => TimeSpan.FromDays(1),
                "weekly" => TimeSpan.FromDays(7),
                "monthly" => TimeSpan.FromDays(30),
                _ => TimeSpan.FromDays(1)
            };
        }
        catch
        {
            return TimeSpan.FromDays(1);
        }
    }
    
    /// <summary>
    /// 调度配置（用于 JSON 反序列化）
    /// </summary>
    private class ScheduleConfig
    {
        public string? Frequency { get; set; }
        public int Hour { get; set; }
        public int Minute { get; set; }
        public int? DayOfWeek { get; set; }
        public int? DayOfMonth { get; set; }
    }

    /// <summary>
    /// 格式化文件大小
    /// </summary>
    /// <param name="bytes">字节数</param>
    /// <returns>格式化后的字符串</returns>
    private static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        
        return $"{len:0.##} {sizes[order]}";
    }
}
