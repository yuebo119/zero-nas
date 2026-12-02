using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// 备份进度服务实现
/// 使用内存存储管理备份/恢复任务的实时进度
/// 需求: 3.1, 3.2, 3.3, 3.4
/// </summary>
public class BackupProgressService(ILogger<BackupProgressService> logger) : IBackupProgressService
{
    private readonly ILogger<BackupProgressService> _logger = logger;
    
    /// <summary>
    /// 任务进度存储（线程安全）
    /// </summary>
    private readonly ConcurrentDictionary<string, BackupProgressDto> _progressStore = new();
    
    /// <summary>
    /// 任务取消令牌源存储（线程安全）
    /// </summary>
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokenSources = new();
    
    /// <summary>
    /// 任务开始时间存储（用于计算速度）
    /// </summary>
    private readonly ConcurrentDictionary<string, DateTime> _taskStartTimes = new();
    
    /// <summary>
    /// 任务上次更新时间存储（用于计算速度）
    /// </summary>
    private readonly ConcurrentDictionary<string, (DateTime Time, long ProcessedSize)> _lastUpdateInfo = new();

    /// <inheritdoc />
    public BackupProgressDto? GetProgress(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return null;
        }
        
        return _progressStore.TryGetValue(taskId, out var progress) ? progress : null;
    }

    /// <inheritdoc />
    public void UpdateProgress(BackupProgressDto progress)
    {
        if (string.IsNullOrEmpty(progress.TaskId))
        {
            _logger.LogWarning("尝试更新进度时任务 ID 为空");
            return;
        }
        
        // 计算速度和预估剩余时间
        var updatedProgress = CalculateSpeedAndEta(progress);
        
        _progressStore.AddOrUpdate(
            progress.TaskId,
            updatedProgress,
            (_, _) => updatedProgress);
        
        // 更新上次更新信息
        _lastUpdateInfo.AddOrUpdate(
            progress.TaskId,
            (DateTime.UtcNow, progress.ProcessedSize),
            (_, _) => (DateTime.UtcNow, progress.ProcessedSize));
        
        _logger.LogDebug(
            "更新任务进度: TaskId={TaskId}, Progress={Progress:F1}%, Files={ProcessedFiles}/{TotalFiles}",
            progress.TaskId, updatedProgress.Progress, progress.ProcessedFiles, progress.TotalFiles);
    }

    /// <inheritdoc />
    public void StartTracking(string taskId, string planId, string planName, int totalFiles, long totalSize)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("尝试开始跟踪时任务 ID 为空");
            return;
        }
        
        var startTime = DateTime.UtcNow;
        var cts = new CancellationTokenSource();
        
        var initialProgress = new BackupProgressDto
        {
            TaskId = taskId,
            PlanId = planId,
            PlanName = planName,
            Status = BackupStatus.Running,
            TotalFiles = totalFiles,
            ProcessedFiles = 0,
            TotalSize = totalSize,
            ProcessedSize = 0,
            Progress = 0,
            CurrentFile = null,
            Speed = 0,
            EstimatedTimeRemaining = 0,
            StartTime = startTime,
            Errors = []
        };
        
        _progressStore.TryAdd(taskId, initialProgress);
        _cancellationTokenSources.TryAdd(taskId, cts);
        _taskStartTimes.TryAdd(taskId, startTime);
        _lastUpdateInfo.TryAdd(taskId, (startTime, 0));
        
        _logger.LogInformation(
            "开始跟踪备份任务: TaskId={TaskId}, PlanId={PlanId}, PlanName={PlanName}, TotalFiles={TotalFiles}, TotalSize={TotalSize}",
            taskId, planId, planName, totalFiles, totalSize);
    }

    /// <inheritdoc />
    public void StopTracking(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return;
        }
        
        // 清理取消令牌源
        if (_cancellationTokenSources.TryRemove(taskId, out var cts))
        {
            cts.Dispose();
        }
        
        // 移除进度信息（延迟移除，以便客户端获取最终状态）
        // 实际项目中可能需要设置一个定时器来延迟清理
        _progressStore.TryRemove(taskId, out _);
        _taskStartTimes.TryRemove(taskId, out _);
        _lastUpdateInfo.TryRemove(taskId, out _);
        
        _logger.LogInformation("停止跟踪备份任务: TaskId={TaskId}", taskId);
    }

    /// <inheritdoc />
    public void CompleteTracking(string taskId, BackupStatus status, string? errorMessage = null)
    {
        if (_cancellationTokenSources.TryRemove(taskId, out var cts))
        {
            cts.Dispose();
        }

        if (_progressStore.TryGetValue(taskId, out var progress))
        {
            var errors = string.IsNullOrWhiteSpace(errorMessage)
                ? progress.Errors
                : [.. progress.Errors, errorMessage];
            _progressStore[taskId] = progress with
            {
                Status = status,
                Progress = status == BackupStatus.Completed ? 100 : progress.Progress,
                Speed = 0,
                EstimatedTimeRemaining = 0,
                Errors = errors
            };
        }

        _taskStartTimes.TryRemove(taskId, out _);
        _lastUpdateInfo.TryRemove(taskId, out _);
    }

    /// <inheritdoc />
    public List<RunningTaskDto> GetRunningTasks()
    {
        return [.. _progressStore.Values
            .Where(p => p.Status == BackupStatus.Running)
            .Select(p => new RunningTaskDto
            {
                TaskId = p.TaskId,
                Type = "backup",
                PlanName = p.PlanName,
                Progress = p.Progress,
                StartTime = p.StartTime,
                Status = p.Status.ToString()
            })];
    }

    /// <inheritdoc />
    public bool IsTaskRunning(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return false;
        }
        
        return _progressStore.TryGetValue(taskId, out var progress) 
               && progress.Status == BackupStatus.Running;
    }

    /// <inheritdoc />
    public void MarkAsCancelled(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return;
        }
        
        // 触发取消令牌
        if (_cancellationTokenSources.TryGetValue(taskId, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 令牌源已被释放，忽略
            }
        }
        
        // 更新进度状态
        if (_progressStore.TryGetValue(taskId, out var progress))
        {
            var cancelledProgress = progress with { Status = BackupStatus.Cancelled };
            _progressStore.TryUpdate(taskId, cancelledProgress, progress);
        }
        
        _logger.LogInformation("任务已标记为取消: TaskId={TaskId}", taskId);
    }

    /// <inheritdoc />
    public bool IsCancellationRequested(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return false;
        }
        
        if (_cancellationTokenSources.TryGetValue(taskId, out var cts))
        {
            return cts.IsCancellationRequested;
        }
        
        return false;
    }

    /// <inheritdoc />
    public CancellationToken GetCancellationToken(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return CancellationToken.None;
        }
        
        if (_cancellationTokenSources.TryGetValue(taskId, out var cts))
        {
            return cts.Token;
        }
        
        return CancellationToken.None;
    }

    /// <summary>
    /// 计算传输速度和预估剩余时间
    /// </summary>
    /// <param name="progress">当前进度</param>
    /// <returns>包含速度和预估时间的进度</returns>
    private BackupProgressDto CalculateSpeedAndEta(BackupProgressDto progress)
    {
        double speed = 0;
        double estimatedTimeRemaining = 0;
        
        // 获取任务开始时间
        if (_taskStartTimes.TryGetValue(progress.TaskId, out var startTime))
        {
            var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;
            
            if (elapsed > 0 && progress.ProcessedSize > 0)
            {
                // 计算平均速度
                speed = progress.ProcessedSize / elapsed;
                
                // 计算预估剩余时间
                var remainingSize = progress.TotalSize - progress.ProcessedSize;
                if (speed > 0 && remainingSize > 0)
                {
                    estimatedTimeRemaining = remainingSize / speed;
                }
            }
        }
        
        // 如果有上次更新信息，使用瞬时速度进行平滑
        if (_lastUpdateInfo.TryGetValue(progress.TaskId, out var lastInfo))
        {
            var timeDiff = (DateTime.UtcNow - lastInfo.Time).TotalSeconds;
            var sizeDiff = progress.ProcessedSize - lastInfo.ProcessedSize;
            
            if (timeDiff > 0 && sizeDiff > 0)
            {
                var instantSpeed = sizeDiff / timeDiff;
                // 使用加权平均：70% 平均速度 + 30% 瞬时速度
                speed = speed * 0.7 + instantSpeed * 0.3;
                
                // 重新计算预估剩余时间
                var remainingSize = progress.TotalSize - progress.ProcessedSize;
                if (speed > 0 && remainingSize > 0)
                {
                    estimatedTimeRemaining = remainingSize / speed;
                }
            }
        }
        
        return progress with
        {
            Speed = speed,
            EstimatedTimeRemaining = estimatedTimeRemaining
        };
    }
}
