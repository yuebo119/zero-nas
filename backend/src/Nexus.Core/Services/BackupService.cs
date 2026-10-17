using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 备份服务实现
/// </summary>
public class BackupService(IBackupRepository repository, ILogger<BackupService> logger) : IBackupService
{
    private readonly IBackupRepository _repository = repository;
    private readonly ILogger<BackupService> _logger = logger;
    private readonly ConcurrentDictionary<string, RestoreProgressDto> _restoreProgress = new();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _runningTasks = new();

    public async Task<PagedResult<BackupPlanDto>> GetPlansAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var (plans, total) = await _repository.GetPlansPagedAsync(page, pageSize, cancellationToken);
        var items = plans.Select(MapToDto);
        return new PagedResult<BackupPlanDto>(items, PaginationDto.Create(page, pageSize, total));
    }

    public async Task<BackupPlanDto?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken);
        return plan == null ? null : MapToDto(plan);
    }

    public async Task<BackupPlanDto> CreatePlanAsync(CreateBackupPlanRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var plan = new BackupPlan
        {
            Name = request.Name,
            SourcePath = request.SourcePath,
            DestinationPath = request.DestinationPath,
            Type = request.Type.ToString(),
            ScheduleJson = JsonSerializer.Serialize(request.Schedule),
            RetentionDays = request.RetentionDays,
            MaxVersions = request.MaxVersions,
            CreatedBy = userId,
            NextRunTime = CalculateNextRunTime(request.Schedule)
        };

        var created = await _repository.CreatePlanAsync(plan, cancellationToken);
        _logger.LogInformation("创建备份计划: {PlanName}", plan.Name);
        return MapToDto(created);
    }

    public async Task<BackupPlanDto> UpdatePlanAsync(string id, UpdateBackupPlanRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"备份计划不存在: {id}");

        if (request.Name != null) plan.Name = request.Name;
        if (request.SourcePath != null) plan.SourcePath = request.SourcePath;
        if (request.DestinationPath != null) plan.DestinationPath = request.DestinationPath;
        if (request.Type != null) plan.Type = request.Type.Value.ToString();
        if (request.Schedule != null)
        {
            plan.ScheduleJson = JsonSerializer.Serialize(request.Schedule);
            plan.NextRunTime = CalculateNextRunTime(request.Schedule);
        }
        if (request.IsEnabled != null) plan.IsEnabled = request.IsEnabled.Value;
        if (request.RetentionDays != null) plan.RetentionDays = request.RetentionDays.Value;
        if (request.MaxVersions != null) plan.MaxVersions = request.MaxVersions.Value;
        
        plan.UpdatedAt = DateTime.UtcNow;

        var updated = await _repository.UpdatePlanAsync(plan, cancellationToken);
        _logger.LogInformation("更新备份计划: {PlanId}", id);
        return MapToDto(updated);
    }

    public async Task DeletePlanAsync(string id, CancellationToken cancellationToken = default)
    {
        await _repository.DeletePlanAsync(id, cancellationToken);
        _logger.LogInformation("删除备份计划: {PlanId}", id);
    }

    public async Task<BackupPlanDto> TogglePlanAsync(string id, bool enabled, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"备份计划不存在: {id}");

        plan.IsEnabled = enabled;
        plan.UpdatedAt = DateTime.UtcNow;
        
        if (enabled)
        {
            var schedule = JsonSerializer.Deserialize<BackupSchedule>(plan.ScheduleJson) ?? new BackupSchedule();
            plan.NextRunTime = CalculateNextRunTime(schedule);
        }

        var updated = await _repository.UpdatePlanAsync(plan, cancellationToken);
        _logger.LogInformation("切换备份计划状态: {PlanId} -> {Enabled}", id, enabled);
        return MapToDto(updated);
    }

    public async Task<BackupHistoryDto> RunBackupAsync(string planId, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(planId, cancellationToken)
            ?? throw new InvalidOperationException($"备份计划不存在: {planId}");

        var versionCount = await _repository.GetHistoryCountAsync(planId, cancellationToken);
        
        var history = new BackupHistory
        {
            PlanId = planId,
            Type = plan.Type,
            Status = "Running",
            StartTime = DateTime.UtcNow,
            VersionNumber = versionCount + 1,
            BackupPath = Path.Combine(plan.DestinationPath, $"backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}")
        };

        history = await _repository.CreateHistoryAsync(history, cancellationToken);
        
        var cts = new CancellationTokenSource();
        _runningTasks[history.Id] = cts;

        // 异步执行备份
        _ = Task.Run(async () =>
        {
            try
            {
                await ExecuteBackupAsync(plan, history, cts.Token);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "备份执行失败: {HistoryId}", history.Id);
            }
            finally
            {
                _runningTasks.TryRemove(history.Id, out _);
            }
        }, cancellationToken);

        return MapHistoryToDto(history, plan.Name);
    }

    private async Task ExecuteBackupAsync(BackupPlan plan, BackupHistory history, CancellationToken cancellationToken)
    {
        try
        {
            if (!Directory.Exists(plan.SourcePath))
            {
                throw new DirectoryNotFoundException($"源目录不存在: {plan.SourcePath}");
            }

            Directory.CreateDirectory(history.BackupPath);

            var files = Directory.GetFiles(plan.SourcePath, "*", SearchOption.AllDirectories);
            history.FileCount = files.Length;
            long totalSize = 0;

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                var relativePath = Path.GetRelativePath(plan.SourcePath, file);
                var destPath = Path.Combine(history.BackupPath, relativePath);
                
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                File.Copy(file, destPath, true);
                
                totalSize += new FileInfo(file).Length;
            }

            history.TotalSize = totalSize;
            history.Status = "Completed";
            history.EndTime = DateTime.UtcNow;

            // 更新计划状态
            plan.LastRunTime = DateTime.UtcNow;
            plan.LastStatus = "Completed";
            var schedule = JsonSerializer.Deserialize<BackupSchedule>(plan.ScheduleJson) ?? new BackupSchedule();
            plan.NextRunTime = CalculateNextRunTime(schedule);
            await _repository.UpdatePlanAsync(plan, cancellationToken);

            // 清理旧版本
            await CleanupOldVersionsAsync(plan, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            history.Status = "Cancelled";
            history.EndTime = DateTime.UtcNow;
            plan.LastStatus = "Cancelled";
        }
        catch (Exception ex)
        {
            history.Status = "Failed";
            history.ErrorMessage = ex.Message;
            history.EndTime = DateTime.UtcNow;
            plan.LastStatus = "Failed";
            plan.LastErrorMessage = ex.Message;
            await _repository.UpdatePlanAsync(plan, cancellationToken);
            _logger.LogError(ex, "备份失败: {PlanId}", plan.Id);
        }

        await _repository.UpdateHistoryAsync(history, cancellationToken);
    }

    public async Task CancelBackupAsync(string historyId, CancellationToken cancellationToken = default)
    {
        if (_runningTasks.TryGetValue(historyId, out var cts))
        {
            // 触发取消
            cts.Cancel();
            _logger.LogInformation("取消备份任务: {HistoryId}", historyId);
            
            // 更新历史记录状态
            var history = await _repository.GetHistoryByIdAsync(historyId, cancellationToken);
            if (history != null)
            {
                history.Status = "Cancelled";
                history.EndTime = DateTime.UtcNow;
                history.ErrorMessage = "用户取消了备份任务";
                await _repository.UpdateHistoryAsync(history, cancellationToken);
                
                // 清理临时文件（如果存在）
                await CleanupTempFilesAsync(history.BackupPath, cancellationToken);
                
                _logger.LogInformation("备份任务已取消并清理: {HistoryId}", historyId);
            }
            
            // 从运行中任务列表移除
            _runningTasks.TryRemove(historyId, out _);
        }
    }
    
    /// <summary>
    /// 清理临时文件
    /// 需求: 8.2 - 安全的任务取消，清理临时文件
    /// </summary>
    private async Task CleanupTempFilesAsync(string backupPath, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(backupPath))
            {
                return;
            }
            
            // 检查是否存在临时目录
            var tempPath = Path.Combine(backupPath, ".temp");
            if (Directory.Exists(tempPath))
            {
                await Task.Run(() => Directory.Delete(tempPath, true), cancellationToken);
                _logger.LogInformation("已清理临时目录: {TempPath}", tempPath);
            }
            
            // 检查是否存在不完整的备份文件
            var incompleteFiles = Directory.GetFiles(backupPath, "*.incomplete", SearchOption.AllDirectories);
            foreach (var file in incompleteFiles)
            {
                try
                {
                    File.Delete(file);
                    _logger.LogDebug("已删除不完整文件: {File}", file);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "删除不完整文件失败: {File}", file);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "清理临时文件时发生错误: {BackupPath}", backupPath);
        }
    }

    public async Task<PagedResult<BackupHistoryDto>> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var (histories, total) = await _repository.GetHistoryAsync(planId, page, pageSize, cancellationToken);
        var plans = await _repository.GetPlansAsync(cancellationToken);
        var planDict = plans.ToDictionary(p => p.Id, p => p.Name);

        var items = histories.Select(h => MapHistoryToDto(h, planDict.GetValueOrDefault(h.PlanId, "未知")));
        return new PagedResult<BackupHistoryDto>(items, PaginationDto.Create(page, pageSize, total));
    }

    public async Task<BackupHistoryDto?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(id, cancellationToken);
        if (history == null) return null;
        
        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);
        return MapHistoryToDto(history, plan?.Name ?? "未知");
    }

    public async Task DeleteHistoryAsync(string id, bool deleteFiles = false, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(id, cancellationToken);
        if (history != null && deleteFiles && Directory.Exists(history.BackupPath))
        {
            Directory.Delete(history.BackupPath, true);
        }
        
        await _repository.DeleteHistoryAsync(id, cancellationToken);
        _logger.LogInformation("删除备份历史: {HistoryId}, 删除文件: {DeleteFiles}", id, deleteFiles);
    }

    public async Task<List<BackupVersionDto>> GetVersionsAsync(string planId, CancellationToken cancellationToken = default)
    {
        var histories = await _repository.GetHistoryByPlanAsync(planId, cancellationToken);
        return [.. histories
            .Where(h => h.Status == "Completed")
            .OrderByDescending(h => h.VersionNumber)
            .Select(h => new BackupVersionDto
            {
                Id = h.Id,
                PlanId = h.PlanId,
                VersionNumber = h.VersionNumber,
                CreatedAt = h.StartTime,
                Size = h.TotalSize,
                FileCount = h.FileCount,
                Path = h.BackupPath,
                IsIncremental = h.Type == "Incremental",
                ParentVersionId = null, // 暂时不支持增量备份的父版本关联
                ChangesSummary = new VersionChangesSummary
                {
                    AddedFiles = h.FileCount, // 完整备份时，所有文件都是新增
                    ModifiedFiles = 0,
                    DeletedFiles = 0
                }
            })];
    }

    /// <summary>
    /// 根据 ID 获取备份版本
    /// 需求: 5.1
    /// </summary>
    public async Task<BackupVersionDto?> GetVersionByIdAsync(string versionId, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken);
        if (history == null || history.Status != "Completed")
            return null;

        return new BackupVersionDto
        {
            Id = history.Id,
            PlanId = history.PlanId,
            VersionNumber = history.VersionNumber,
            CreatedAt = history.StartTime,
            Size = history.TotalSize,
            FileCount = history.FileCount,
            Path = history.BackupPath,
            IsIncremental = history.Type == "Incremental",
            ParentVersionId = null,
            ChangesSummary = new VersionChangesSummary
            {
                AddedFiles = history.FileCount,
                ModifiedFiles = 0,
                DeletedFiles = 0
            }
        };
    }

    /// <summary>
    /// 获取版本文件树
    /// 需求: 5.1
    /// </summary>
    public async Task<BackupFileTreeDto> GetVersionFilesAsync(string versionId, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken)
            ?? throw new InvalidOperationException($"备份版本不存在: {versionId}");

        if (!Directory.Exists(history.BackupPath))
        {
            throw new DirectoryNotFoundException($"备份目录不存在: {history.BackupPath}");
        }

        return BuildFileTree(history.BackupPath, Path.GetFileName(history.BackupPath));
    }

    /// <summary>
    /// 递归构建文件树
    /// </summary>
    private BackupFileTreeDto BuildFileTree(string path, string name)
    {
        var isDirectory = Directory.Exists(path);
        
        if (!isDirectory)
        {
            var fileInfo = new FileInfo(path);
            return new BackupFileTreeDto
            {
                Name = name,
                Path = path,
                Type = "file",
                Size = fileInfo.Exists ? fileInfo.Length : 0,
                Children = null
            };
        }

        var children = new List<BackupFileTreeDto>();
        long totalSize = 0;

        // 添加子目录
        foreach (var dir in Directory.GetDirectories(path))
        {
            var childTree = BuildFileTree(dir, Path.GetFileName(dir));
            children.Add(childTree);
            totalSize += childTree.Size;
        }

        // 添加文件
        foreach (var file in Directory.GetFiles(path))
        {
            var fileInfo = new FileInfo(file);
            children.Add(new BackupFileTreeDto
            {
                Name = fileInfo.Name,
                Path = file,
                Type = "file",
                Size = fileInfo.Length,
                Children = null
            });
            totalSize += fileInfo.Length;
        }

        return new BackupFileTreeDto
        {
            Name = name,
            Path = path,
            Type = "directory",
            Size = totalSize,
            Children = [.. children.OrderBy(c => c.Type == "file" ? 1 : 0).ThenBy(c => c.Name)]
        };
    }

    /// <summary>
    /// 删除备份版本
    /// 需求: 5.4
    /// </summary>
    public async Task DeleteVersionAsync(string versionId, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken)
            ?? throw new InvalidOperationException($"备份版本不存在: {versionId}");

        // 删除备份文件
        if (Directory.Exists(history.BackupPath))
        {
            try
            {
                Directory.Delete(history.BackupPath, true);
                _logger.LogInformation("删除备份目录: {Path}", history.BackupPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除备份目录失败: {Path}", history.BackupPath);
                throw new InvalidOperationException($"删除备份目录失败: {ex.Message}");
            }
        }

        // 删除数据库记录
        await _repository.DeleteHistoryAsync(versionId, cancellationToken);
        _logger.LogInformation("删除备份版本: {VersionId}", versionId);
    }

    /// <summary>
    /// 比较两个版本之间的差异
    /// 需求: 5.5
    /// </summary>
    public async Task<VersionComparisonDto> CompareVersionsAsync(string versionId1, string versionId2, CancellationToken cancellationToken = default)
    {
        var history1 = await _repository.GetHistoryByIdAsync(versionId1, cancellationToken)
            ?? throw new InvalidOperationException($"备份版本不存在: {versionId1}");
        var history2 = await _repository.GetHistoryByIdAsync(versionId2, cancellationToken)
            ?? throw new InvalidOperationException($"备份版本不存在: {versionId2}");

        if (!Directory.Exists(history1.BackupPath))
            throw new DirectoryNotFoundException($"备份目录不存在: {history1.BackupPath}");
        if (!Directory.Exists(history2.BackupPath))
            throw new DirectoryNotFoundException($"备份目录不存在: {history2.BackupPath}");

        // 获取两个版本的文件列表（相对路径）
        var files1 = GetRelativeFiles(history1.BackupPath);
        var files2 = GetRelativeFiles(history2.BackupPath);

        // 计算差异
        var addedFiles = files2.Keys.Except(files1.Keys).ToList();
        var removedFiles = files1.Keys.Except(files2.Keys).ToList();
        var commonFiles = files1.Keys.Intersect(files2.Keys);
        
        // 检查修改的文件（通过大小和最后修改时间判断）
        var modifiedFiles = new List<string>();
        foreach (var file in commonFiles)
        {
            var (Size, LastModified) = files1[file];
            var info2 = files2[file];
            
            // 如果大小不同，认为是修改过的
            if (Size != info2.Size)
            {
                modifiedFiles.Add(file);
            }
        }

        // 计算大小变化
        long addedSize = addedFiles.Sum(f => files2[f].Size);
        long removedSize = removedFiles.Sum(f => files1[f].Size);

        return new VersionComparisonDto
        {
            AddedFiles = addedFiles,
            RemovedFiles = removedFiles,
            ModifiedFiles = modifiedFiles,
            AddedSize = addedSize,
            RemovedSize = removedSize
        };
    }

    /// <summary>
    /// 获取目录下所有文件的相对路径和信息
    /// </summary>
    private Dictionary<string, (long Size, DateTime LastModified)> GetRelativeFiles(string basePath)
    {
        var result = new Dictionary<string, (long Size, DateTime LastModified)>();
        
        foreach (var file in Directory.GetFiles(basePath, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(basePath, file);
            var fileInfo = new FileInfo(file);
            result[relativePath] = (fileInfo.Length, fileInfo.LastWriteTimeUtc);
        }
        
        return result;
    }

    public async Task<RestoreProgressDto> RestoreAsync(RestoreRequest request, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(request.BackupId, cancellationToken)
            ?? throw new InvalidOperationException($"备份记录不存在: {request.BackupId}");

        if (!Directory.Exists(history.BackupPath))
        {
            throw new DirectoryNotFoundException($"备份目录不存在: {history.BackupPath}");
        }

        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);
        var targetPath = request.TargetPath ?? plan?.SourcePath ?? throw new InvalidOperationException("无法确定恢复目标路径");

        var taskId = Guid.NewGuid().ToString();
        var progress = new RestoreProgressDto
        {
            TaskId = taskId,
            Status = RestoreStatus.Running,
            TotalFiles = history.FileCount,
            TotalSize = history.TotalSize
        };
        
        _restoreProgress[taskId] = progress;
        
        var cts = new CancellationTokenSource();
        _runningTasks[taskId] = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await ExecuteRestoreAsync(history.BackupPath, targetPath, request, taskId, cts.Token);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "恢复执行失败: {TaskId}", taskId);
                if (_restoreProgress.TryGetValue(taskId, out var p))
                {
                    _restoreProgress[taskId] = p with { Status = RestoreStatus.Failed, ErrorMessage = ex.Message };
                }
            }
            finally
            {
                _runningTasks.TryRemove(taskId, out _);
            }
        }, cancellationToken);

        return progress;
    }

    private async Task ExecuteRestoreAsync(string backupPath, string targetPath, RestoreRequest request, string taskId, CancellationToken cancellationToken)
    {
        var files = Directory.GetFiles(backupPath, "*", SearchOption.AllDirectories);
        var selectedFiles = request.SelectedFiles?.ToHashSet();
        
        int processedFiles = 0;
        long processedSize = 0;

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            var relativePath = Path.GetRelativePath(backupPath, file);
            
            if (selectedFiles != null && !selectedFiles.Contains(relativePath))
                continue;

            var destPath = Path.Combine(targetPath, relativePath);
            
            if (File.Exists(destPath) && !request.OverwriteExisting)
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            File.Copy(file, destPath, request.OverwriteExisting);
            
            processedFiles++;
            processedSize += new FileInfo(file).Length;

            if (_restoreProgress.TryGetValue(taskId, out var progress))
            {
                _restoreProgress[taskId] = progress with
                {
                    ProcessedFiles = processedFiles,
                    ProcessedSize = processedSize,
                    Progress = progress.TotalFiles > 0 ? (double)processedFiles / progress.TotalFiles * 100 : 0,
                    CurrentFile = relativePath
                };
            }
        }

        if (_restoreProgress.TryGetValue(taskId, out var finalProgress))
        {
            _restoreProgress[taskId] = finalProgress with { Status = RestoreStatus.Completed, Progress = 100 };
        }
        
        _logger.LogInformation("恢复完成: {TaskId}, 文件数: {FileCount}", taskId, processedFiles);
    }

    public Task<RestoreProgressDto?> GetRestoreProgressAsync(string taskId, CancellationToken cancellationToken = default)
    {
        _restoreProgress.TryGetValue(taskId, out var progress);
        return Task.FromResult(progress);
    }

    public Task CancelRestoreAsync(string taskId, CancellationToken cancellationToken = default)
    {
        if (_runningTasks.TryGetValue(taskId, out var cts))
        {
            cts.Cancel();
            if (_restoreProgress.TryGetValue(taskId, out var progress))
            {
                _restoreProgress[taskId] = progress with { Status = RestoreStatus.Cancelled };
            }
            _logger.LogInformation("取消恢复任务: {TaskId}", taskId);
        }
        return Task.CompletedTask;
    }

    public async Task<BackupStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var plans = await _repository.GetPlansAsync(cancellationToken);
        var nextScheduled = plans
            .Where(p => p.IsEnabled && p.NextRunTime.HasValue)
            .OrderBy(p => p.NextRunTime)
            .FirstOrDefault()?.NextRunTime;

        return new BackupStatsDto
        {
            TotalPlans = await _repository.GetTotalPlansCountAsync(cancellationToken),
            ActivePlans = await _repository.GetActivePlansCountAsync(cancellationToken),
            TotalBackups = await _repository.GetTotalBackupsCountAsync(cancellationToken),
            TotalBackupSize = await _repository.GetTotalBackupSizeAsync(cancellationToken),
            SuccessfulBackups = await _repository.GetSuccessfulBackupsCountAsync(cancellationToken),
            FailedBackups = await _repository.GetFailedBackupsCountAsync(cancellationToken),
            LastBackupTime = plans.Max(p => p.LastRunTime),
            NextScheduledBackup = nextScheduled
        };
    }

    public async Task CleanupOldBackupsAsync(CancellationToken cancellationToken = default)
    {
        var plans = await _repository.GetPlansAsync(cancellationToken);
        
        foreach (var plan in plans)
        {
            await CleanupOldVersionsAsync(plan, cancellationToken);
        }
    }

    private async Task CleanupOldVersionsAsync(BackupPlan plan, CancellationToken cancellationToken)
    {
        var oldHistories = await _repository.GetOldHistoriesAsync(plan.Id, plan.MaxVersions, cancellationToken);
        
        foreach (var history in oldHistories)
        {
            if (Directory.Exists(history.BackupPath))
            {
                try
                {
                    Directory.Delete(history.BackupPath, true);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "删除旧备份目录失败: {Path}", history.BackupPath);
                }
            }
            
            await _repository.DeleteHistoryAsync(history.Id, cancellationToken);
        }
        
        if (oldHistories.Any())
        {
            _logger.LogInformation("清理旧备份: {PlanId}, 删除 {Count} 个版本", plan.Id, oldHistories.Count);
        }
    }

    private DateTime? CalculateNextRunTime(BackupSchedule schedule)
    {
        var now = DateTime.UtcNow;
        var next = now.Date.AddHours(schedule.Hour).AddMinutes(schedule.Minute);
        
        if (next <= now)
        {
            next = schedule.Frequency switch
            {
                ScheduleFrequency.Hourly => now.AddHours(1).Date.AddHours(now.Hour + 1).AddMinutes(schedule.Minute),
                ScheduleFrequency.Daily => next.AddDays(1),
                ScheduleFrequency.Weekly => GetNextWeekday(next, schedule.DayOfWeek ?? DayOfWeek.Sunday),
                ScheduleFrequency.Monthly => GetNextMonthDay(next, schedule.DayOfMonth ?? 1),
                _ => next.AddDays(1)
            };
        }
        
        return next;
    }

    private DateTime GetNextWeekday(DateTime from, DayOfWeek dayOfWeek)
    {
        var daysUntil = ((int)dayOfWeek - (int)from.DayOfWeek + 7) % 7;
        if (daysUntil == 0) daysUntil = 7;
        return from.AddDays(daysUntil);
    }

    private DateTime GetNextMonthDay(DateTime from, int dayOfMonth)
    {
        var next = new DateTime(from.Year, from.Month, Math.Min(dayOfMonth, DateTime.DaysInMonth(from.Year, from.Month)));
        if (next <= from)
        {
            next = next.AddMonths(1);
            next = new DateTime(next.Year, next.Month, Math.Min(dayOfMonth, DateTime.DaysInMonth(next.Year, next.Month)));
        }
        return next;
    }

    private BackupPlanDto MapToDto(BackupPlan plan)
    {
        var schedule = JsonSerializer.Deserialize<BackupSchedule>(plan.ScheduleJson) ?? new BackupSchedule();
        return new BackupPlanDto
        {
            Id = plan.Id,
            Name = plan.Name,
            SourcePath = plan.SourcePath,
            DestinationPath = plan.DestinationPath,
            Type = Enum.Parse<BackupType>(plan.Type),
            Schedule = schedule,
            IsEnabled = plan.IsEnabled,
            RetentionDays = plan.RetentionDays,
            MaxVersions = plan.MaxVersions,
            LastRunTime = plan.LastRunTime,
            NextRunTime = plan.NextRunTime,
            LastStatus = Enum.Parse<BackupStatus>(plan.LastStatus),
            CreatedAt = plan.CreatedAt
        };
    }

    private BackupHistoryDto MapHistoryToDto(BackupHistory history, string planName)
    {
        return new BackupHistoryDto
        {
            Id = history.Id,
            PlanId = history.PlanId,
            PlanName = planName,
            Type = Enum.Parse<BackupType>(history.Type),
            Status = Enum.Parse<BackupStatus>(history.Status),
            StartTime = history.StartTime,
            EndTime = history.EndTime,
            TotalSize = history.TotalSize,
            FileCount = history.FileCount,
            ErrorMessage = history.ErrorMessage,
            BackupPath = history.BackupPath
        };
    }
}
