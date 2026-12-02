using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 备份服务实现
/// </summary>
public class BackupService(
    IBackupRepository repository,
    IExecutionLogService executionLogService,
    ILogger<BackupService> logger,
    IBackupPathPolicy? pathPolicy = null,
    IBackupProgressService? progressService = null) : IBackupService
{
    private readonly IBackupRepository _repository = repository;
    private readonly IExecutionLogService _executionLogService = executionLogService;
    private readonly ILogger<BackupService> _logger = logger;
    private readonly IBackupPathPolicy? _pathPolicy = pathPolicy;
    private readonly IBackupProgressService? _progressService = progressService;
    private readonly ConcurrentDictionary<string, RestoreProgressDto> _restoreProgress = new();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _runningTasks = new();

    /// <summary>
    /// 写入执行日志。日志写失败只记警告不外抛：否则会中断备份/恢复主流程，
    /// 把历史状态留在 Running（例如失败分支里抛异常会跳过 UpdateHistoryAsync）
    /// </summary>
    private async Task LogSafeAsync(Task writeTask)
    {
        try
        {
            await writeTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "写入执行日志失败");
        }
    }

    public async Task<PagedResult<BackupPlanDto>> GetPlansAsync(
        int page = 1, int pageSize = 20, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var (plans, total) = await _repository.GetPlansPagedAsync(page, pageSize, cancellationToken);

        // 委托角色只看自己创建的计划（BackupView 在默认角色里只有管理员有，
        // 但自定义委托角色可以拿到，不能顺带读全量备份计划与历史）
        if (ownerId != null)
        {
            plans = plans.Where(p => string.Equals(p.CreatedBy, ownerId, StringComparison.Ordinal)).ToList();
            total = plans.Count;
        }

        var items = plans.Select(MapToDto);
        return new PagedResult<BackupPlanDto>(items, PaginationDto.Create(page, pageSize, total));
    }

    public async Task<BackupPlanDto?> GetPlanByIdAsync(
        string id, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken);
        if (plan == null || !IsOwnedBy(plan, ownerId))
        {
            return null;
        }

        return MapToDto(plan);
    }

    /// <summary>
    /// 委托角色（ownerId 非空）只能操作自己创建的计划；管理员不受限。
    /// 越权与不存在返回同一结果，避免用计划 ID 探测他人计划是否存在。
    /// </summary>
    private static bool IsOwnedBy(BackupPlan plan, string? ownerId) =>
        ownerId == null || string.Equals(plan.CreatedBy, ownerId, StringComparison.Ordinal);

    private static void EnsureOwned(BackupPlan? plan, string? ownerId, string message)
    {
        if (ownerId != null && (plan == null || !IsOwnedBy(plan, ownerId)))
        {
            throw new UnauthorizedAccessException(message);
        }
    }

    public async Task<BackupPlanDto> CreatePlanAsync(
        CreateBackupPlanRequest request, string userId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        // 源/目标必须落在受管存储根或备份目录内，且目标不能在源目录内部；
        // 委托角色（ownerId 非空）进一步收窄到自己的用户子树
        if (_pathPolicy != null)
        {
            await _pathPolicy.EnsureBackupLayoutAsync(
                request.SourcePath, request.DestinationPath, ownerId, cancellationToken);
        }

        var plan = new BackupPlan
        {
            Name = request.Name,
            SourcePath = request.SourcePath,
            DestinationPath = request.DestinationPath,
            Type = request.Type.ToString(),
            ScheduleJson = JsonSerializer.Serialize(request.Schedule),
            RetentionDays = request.RetentionDays,
            MaxVersions = request.MaxVersions,
            CompressionEnabled = request.CompressionEnabled,
            EncryptionPassword = string.IsNullOrEmpty(request.EncryptionPassword) ? null : request.EncryptionPassword,
            CreatedBy = userId,
            NextRunTime = CalculateNextRunTime(request.Schedule)
        };

        var created = await _repository.CreatePlanAsync(plan, cancellationToken);
        _logger.LogInformation("创建备份计划: {PlanName}", plan.Name);
        return MapToDto(created);
    }

    public async Task<BackupPlanDto> UpdatePlanAsync(
        string id, UpdateBackupPlanRequest request, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken);
        EnsureOwned(plan, ownerId, "备份计划不存在或无权访问");
        if (plan == null)
        {
            throw new InvalidOperationException($"备份计划不存在: {id}");
        }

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
        if (request.CompressionEnabled != null) plan.CompressionEnabled = request.CompressionEnabled.Value;
        // 口令更新：null 不修改，空字符串清除加密；口令不记日志
        if (request.EncryptionPassword != null)
        {
            plan.EncryptionPassword = string.IsNullOrEmpty(request.EncryptionPassword)
                ? null
                : request.EncryptionPassword;
        }
        
        plan.UpdatedAt = DateTime.UtcNow;

        if (_pathPolicy != null && (request.SourcePath != null || request.DestinationPath != null))
        {
            await _pathPolicy.EnsureBackupLayoutAsync(plan.SourcePath, plan.DestinationPath, ownerId, cancellationToken);
        }

        var updated = await _repository.UpdatePlanAsync(plan, cancellationToken);
        _logger.LogInformation("更新备份计划: {PlanId}", id);
        return MapToDto(updated);
    }

    public async Task DeletePlanAsync(string id, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken);
        EnsureOwned(plan, ownerId, "备份计划不存在或无权访问");

        await _repository.DeletePlanAsync(id, cancellationToken);
        _logger.LogInformation("删除备份计划: {PlanId}", id);
    }

    public async Task<BackupPlanDto> TogglePlanAsync(
        string id, bool enabled, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(id, cancellationToken);
        EnsureOwned(plan, ownerId, "备份计划不存在或无权访问");
        if (plan == null)
        {
            throw new InvalidOperationException($"备份计划不存在: {id}");
        }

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

    public async Task<BackupHistoryDto> RunBackupAsync(
        string planId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(planId, cancellationToken);
        EnsureOwned(plan, ownerId, "备份计划不存在或无权访问");
        if (plan == null)
        {
            throw new InvalidOperationException($"备份计划不存在: {planId}");
        }

        // 防御历史计划：策略收紧前创建的任意路径计划在运行时同样拒绝
        if (_pathPolicy != null)
        {
            await _pathPolicy.EnsureBackupLayoutAsync(plan.SourcePath, plan.DestinationPath, ownerId, cancellationToken);
        }

        var versionCount = await _repository.GetHistoryCountAsync(planId, cancellationToken);
        
        var history = new BackupHistory
        {
            PlanId = planId,
            Type = plan.Type,
            Status = "Running",
            StartTime = DateTime.UtcNow,
            VersionNumber = versionCount + 1,
            BackupPath = Path.Combine(
                plan.DestinationPath,
                BackupArchive.BuildArchiveFileName(DateTime.UtcNow, !string.IsNullOrEmpty(plan.EncryptionPassword)))
        };

        history = await _repository.CreateHistoryAsync(history, cancellationToken);

        await LogSafeAsync(_executionLogService.AddInfoAsync(
            history.Id, "backup", $"开始执行备份计划「{plan.Name}」（{plan.Type}）", cancellationToken));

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

            // 增量基线：上一完成版本的 manifest。读取失败（口令变更/文件损坏）时退化为完整备份
            BackupManifest? previousManifest = null;
            if (plan.Type == BackupTypes.Incremental)
            {
                var histories = await _repository.GetHistoryByPlanAsync(plan.Id, cancellationToken);
                var latest = histories
                    .Where(h => h.Status == BackupStatuses.Completed && h.Id != history.Id)
                    .OrderByDescending(h => h.VersionNumber)
                    .FirstOrDefault();

                if (latest != null)
                {
                    try
                    {
                        previousManifest = await BackupArchive.ReadManifestAsync(
                            latest.BackupPath, plan.EncryptionPassword, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "读取上一版本 manifest 失败，本次退化为完整备份: {Path}", latest.BackupPath);
                    }
                }
            }

            var isFull = plan.Type != BackupTypes.Incremental || previousManifest == null;
            var manifest = BackupArchive.BuildManifest(plan.SourcePath, previousManifest, isFull, cancellationToken);
            _progressService?.StartTracking(
                history.Id,
                plan.Id,
                plan.Name,
                manifest.Entries.Count,
                manifest.Entries.Sum(e => e.Size));

            var archivePath = Path.Combine(
                plan.DestinationPath,
                BackupArchive.BuildArchiveFileName(DateTime.UtcNow, !string.IsNullOrEmpty(plan.EncryptionPassword)));

            await BackupArchive.WriteArchiveAsync(
                plan.SourcePath, manifest, archivePath, plan.CompressionEnabled, plan.EncryptionPassword, cancellationToken);

            history.BackupPath = archivePath;
            history.Type = manifest.Type; // 记录实际类型（无基线退化的完整备份也是 Full，否则恢复链断裂）
            history.FileCount = manifest.Entries.Count;
            history.TotalSize = manifest.Entries.Sum(e => e.Size);

            // 变更统计（执行时记录，版本列表页免解密读取 manifest）
            if (previousManifest != null)
            {
                var previousPaths = previousManifest.AllFiles
                    .Select(f => f.Path)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                history.AddedFiles = manifest.Entries.Count(e => !previousPaths.Contains(e.Path));
                history.ModifiedFiles = manifest.Entries.Count - history.AddedFiles;
                history.DeletedFiles = manifest.DeletedPaths.Count;
            }
            else
            {
                history.AddedFiles = manifest.Entries.Count;
            }

            history.Status = "Completed";
            history.EndTime = DateTime.UtcNow;

            _logger.LogInformation(
                "备份完成: {PlanId}, 类型={Type}, 入包文件={FileCount}, 原始大小={Size} 字节",
                plan.Id, manifest.Type, history.FileCount, history.TotalSize);

            await LogSafeAsync(_executionLogService.AddInfoAsync(
                history.Id, "backup",
                $"备份完成：{manifest.Type}，入包 {history.FileCount} 个文件，原始大小 {history.TotalSize} 字节",
                cancellationToken));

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
            await LogSafeAsync(_executionLogService.AddWarningAsync(
                history.Id, "backup", "备份已被取消", cancellationToken: cancellationToken));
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
            await LogSafeAsync(_executionLogService.AddErrorAsync(
                history.Id, "backup", $"备份失败：{ex.Message}", ex.ToString(), cancellationToken));
        }

        await _repository.UpdateHistoryAsync(history, cancellationToken);
        _progressService?.CompleteTracking(
            history.Id,
            Enum.TryParse<BackupStatus>(history.Status, out var status) ? status : BackupStatus.Failed,
            history.ErrorMessage);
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
                
                _progressService?.CompleteTracking(historyId, BackupStatus.Cancelled, history.ErrorMessage);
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

    /// <summary>
    /// 备份记录归属校验：版本/历史都属于某个计划，委托角色只能访问自己计划的记录
    /// </summary>
    private async Task EnsureHistoryOwnedAsync(
        BackupHistory? history, string? ownerId, CancellationToken cancellationToken)
    {
        if (ownerId == null)
        {
            return;
        }

        if (history == null)
        {
            throw new UnauthorizedAccessException("备份记录不存在或无权访问");
        }

        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);
        if (plan == null || !IsOwnedBy(plan, ownerId))
        {
            throw new UnauthorizedAccessException("备份记录不存在或无权访问");
        }
    }

    public async Task<PagedResult<BackupHistoryDto>> GetHistoryAsync(
        string? planId = null, int page = 1, int pageSize = 20, string? ownerId = null,
        CancellationToken cancellationToken = default)
    {
        var (histories, total) = await _repository.GetHistoryAsync(planId, page, pageSize, cancellationToken);
        var plans = await _repository.GetPlansAsync(cancellationToken);

        if (ownerId != null)
        {
            var ownedPlanIds = plans
                .Where(p => string.Equals(p.CreatedBy, ownerId, StringComparison.Ordinal))
                .Select(p => p.Id)
                .ToHashSet(StringComparer.Ordinal);
            histories = histories.Where(h => ownedPlanIds.Contains(h.PlanId)).ToList();
            total = histories.Count;
        }

        var planDict = plans.ToDictionary(p => p.Id, p => p.Name);

        var items = histories.Select(h => MapHistoryToDto(h, planDict.GetValueOrDefault(h.PlanId, "未知")));
        return new PagedResult<BackupHistoryDto>(items, PaginationDto.Create(page, pageSize, total));
    }

    public async Task<BackupHistoryDto?> GetHistoryByIdAsync(
        string id, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(id, cancellationToken);
        if (history == null) return null;

        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);

        // 委托角色只能看自己计划的记录；越权与不存在同结果
        if (ownerId != null && (plan == null || !IsOwnedBy(plan, ownerId)))
        {
            return null;
        }

        return MapHistoryToDto(history, plan?.Name ?? "未知");
    }

    public async Task DeleteHistoryAsync(
        string id, bool deleteFiles = false, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(id, cancellationToken);
        await EnsureHistoryOwnedAsync(history, ownerId, cancellationToken);
        if (history != null && deleteFiles)
        {
            // 归档格式删文件；旧版目录格式删目录
            if (File.Exists(history.BackupPath))
            {
                File.Delete(history.BackupPath);
            }
            else if (Directory.Exists(history.BackupPath))
            {
                Directory.Delete(history.BackupPath, true);
            }
        }
        
        await _repository.DeleteHistoryAsync(id, cancellationToken);
        _logger.LogInformation("删除备份历史: {HistoryId}, 删除文件: {DeleteFiles}", id, deleteFiles);
    }

    public async Task<List<BackupVersionDto>> GetVersionsAsync(
        string planId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var plan = await _repository.GetPlanByIdAsync(planId, cancellationToken);
        EnsureOwned(plan, ownerId, "备份计划不存在或无权访问");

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
                IsIncremental = h.Type == BackupTypes.Incremental,
                ParentVersionId = null,
                ChangesSummary = new VersionChangesSummary
                {
                    AddedFiles = h.AddedFiles,
                    ModifiedFiles = h.ModifiedFiles,
                    DeletedFiles = h.DeletedFiles
                }
            })];
    }

    /// <summary>
    /// 根据 ID 获取备份版本
    /// 需求: 5.1
    /// </summary>
    public async Task<BackupVersionDto?> GetVersionByIdAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken);
        await EnsureHistoryOwnedAsync(history, ownerId, cancellationToken);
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
            IsIncremental = history.Type == BackupTypes.Incremental,
            ParentVersionId = null,
            ChangesSummary = new VersionChangesSummary
            {
                AddedFiles = history.AddedFiles,
                ModifiedFiles = history.ModifiedFiles,
                DeletedFiles = history.DeletedFiles
            }
        };
    }

    /// <summary>
    /// 获取版本文件树
    /// 需求: 5.1
    ///
    /// 归档格式从 manifest 的完整文件清单构建；旧版目录格式（迁移前数据）走原枚举逻辑
    /// </summary>
    public async Task<BackupFileTreeDto> GetVersionFilesAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken);
        await EnsureHistoryOwnedAsync(history, ownerId, cancellationToken);
        if (history == null)
        {
            throw new InvalidOperationException($"备份版本不存在: {versionId}");
        }

        // 旧版目录格式兼容
        if (Directory.Exists(history.BackupPath))
        {
            return BuildFileTree(history.BackupPath, Path.GetFileName(history.BackupPath));
        }

        var manifest = await ReadManifestForHistoryAsync(history, cancellationToken)
            ?? throw new DirectoryNotFoundException($"备份归档不存在: {history.BackupPath}");

        return BuildFileTreeFromManifest(manifest, Path.GetFileName(history.BackupPath));
    }

    /// <summary>
    /// 从 manifest 完整文件清单构建文件树（增量版本同样包含未入包文件，反映该时间点的完整状态）
    /// </summary>
    private BackupFileTreeDto BuildFileTreeFromManifest(BackupManifest manifest, string rootName)
    {
        var root = new BackupFileTreeDto
        {
            Name = rootName,
            Path = rootName,
            Type = "directory",
            Children = []
        };

        foreach (var file in manifest.AllFiles.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var segments = file.Path.Split('/', '\\');
            var current = root;

            for (var i = 0; i < segments.Length - 1; i++)
            {
                var existing = current.Children!.FirstOrDefault(c => c.Type == "directory" && c.Name == segments[i]);
                if (existing == null)
                {
                    existing = new BackupFileTreeDto
                    {
                        Name = segments[i],
                        Path = string.Join('/', segments.Take(i + 1)),
                        Type = "directory",
                        Children = []
                    };
                    current.Children!.Add(existing);
                }
                current = existing;
            }

            current.Children!.Add(new BackupFileTreeDto
            {
                Name = segments[^1],
                Path = file.Path,
                Type = "file",
                Size = file.Size,
                Children = null
            });
        }

        return WithComputedDirectorySizes(root);
    }

    /// <summary>
    /// 自底向上汇总目录大小（记录类型用 with 重建）
    /// </summary>
    private static BackupFileTreeDto WithComputedDirectorySizes(BackupFileTreeDto node)
    {
        if (node.Type != "directory" || node.Children == null) return node;

        var children = node.Children.Select(WithComputedDirectorySizes).ToList();
        return node with { Children = children, Size = children.Sum(c => c.Size) };
    }

    /// <summary>
    /// 读取历史记录对应归档的 manifest（自动取计划口令；旧目录格式返回 null）
    /// </summary>
    private async Task<BackupManifest?> ReadManifestForHistoryAsync(
        BackupHistory history,
        CancellationToken cancellationToken)
    {
        if (Directory.Exists(history.BackupPath)) return null;
        if (!File.Exists(history.BackupPath)) return null;

        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);
        return await BackupArchive.ReadManifestAsync(history.BackupPath, plan?.EncryptionPassword, cancellationToken);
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
    public async Task DeleteVersionAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(versionId, cancellationToken);
        await EnsureHistoryOwnedAsync(history, ownerId, cancellationToken);
        if (history == null)
        {
            throw new InvalidOperationException($"备份版本不存在: {versionId}");
        }

        // 删除备份文件（归档格式）；旧版目录格式走目录删除
        if (File.Exists(history.BackupPath))
        {
            try
            {
                File.Delete(history.BackupPath);
                _logger.LogInformation("删除备份归档: {Path}", history.BackupPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除备份归档失败: {Path}", history.BackupPath);
                throw new InvalidOperationException($"删除备份归档失败: {ex.Message}");
            }
        }
        else if (Directory.Exists(history.BackupPath))
        {
            try
            {
                Directory.Delete(history.BackupPath, true);
                _logger.LogInformation("删除旧版备份目录: {Path}", history.BackupPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除旧版备份目录失败: {Path}", history.BackupPath);
                throw new InvalidOperationException($"删除旧版备份目录失败: {ex.Message}");
            }
        }

        // 删除数据库记录
        await _repository.DeleteHistoryAsync(versionId, cancellationToken);
        _logger.LogInformation("删除备份版本: {VersionId}", versionId);
    }

    /// <summary>
    /// 比较两个版本之间的差异
    /// 需求: 5.5
    ///
    /// 归档格式按 manifest 完整清单的 SHA-256 比对（比旧版按大小判断更准）；
    /// 旧版目录格式走原枚举逻辑
    /// </summary>
    public async Task<VersionComparisonDto> CompareVersionsAsync(
        string versionId1, string versionId2, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history1 = await _repository.GetHistoryByIdAsync(versionId1, cancellationToken);
        await EnsureHistoryOwnedAsync(history1, ownerId, cancellationToken);
        var history2 = await _repository.GetHistoryByIdAsync(versionId2, cancellationToken);
        await EnsureHistoryOwnedAsync(history2, ownerId, cancellationToken);
        if (history1 == null || history2 == null)
        {
            throw new InvalidOperationException("备份版本不存在");
        }

        // 旧版目录格式兼容
        if (Directory.Exists(history1.BackupPath) || Directory.Exists(history2.BackupPath))
        {
            if (!Directory.Exists(history1.BackupPath))
                throw new DirectoryNotFoundException($"备份目录不存在: {history1.BackupPath}");
            if (!Directory.Exists(history2.BackupPath))
                throw new DirectoryNotFoundException($"备份目录不存在: {history2.BackupPath}");

            var legacyFiles1 = GetRelativeFiles(history1.BackupPath);
            var legacyFiles2 = GetRelativeFiles(history2.BackupPath);

            var legacyAdded = legacyFiles2.Keys.Except(legacyFiles1.Keys).ToList();
            var legacyRemoved = legacyFiles1.Keys.Except(legacyFiles2.Keys).ToList();
            var legacyModified = legacyFiles1.Keys
                .Intersect(legacyFiles2.Keys)
                .Where(f => legacyFiles1[f].Size != legacyFiles2[f].Size)
                .ToList();

            return new VersionComparisonDto
            {
                AddedFiles = legacyAdded,
                RemovedFiles = legacyRemoved,
                ModifiedFiles = legacyModified,
                AddedSize = legacyAdded.Sum(f => legacyFiles2[f].Size),
                RemovedSize = legacyRemoved.Sum(f => legacyFiles1[f].Size)
            };
        }

        var manifest1 = await ReadManifestForHistoryAsync(history1, cancellationToken)
            ?? throw new DirectoryNotFoundException($"备份归档不存在: {history1.BackupPath}");
        var manifest2 = await ReadManifestForHistoryAsync(history2, cancellationToken)
            ?? throw new DirectoryNotFoundException($"备份归档不存在: {history2.BackupPath}");

        var files1 = manifest1.AllFiles.ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
        var files2 = manifest2.AllFiles.ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);

        var addedFiles = files2.Keys.Except(files1.Keys, StringComparer.OrdinalIgnoreCase).ToList();
        var removedFiles = files1.Keys.Except(files2.Keys, StringComparer.OrdinalIgnoreCase).ToList();
        var modifiedFiles = files1.Keys
            .Intersect(files2.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(f => !string.Equals(files1[f].Sha256, files2[f].Sha256, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return new VersionComparisonDto
        {
            AddedFiles = addedFiles,
            RemovedFiles = removedFiles,
            ModifiedFiles = modifiedFiles,
            AddedSize = addedFiles.Sum(f => files2[f].Size),
            RemovedSize = removedFiles.Sum(f => files1[f].Size)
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

    public async Task<RestoreProgressDto> RestoreAsync(
        RestoreRequest request, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        var history = await _repository.GetHistoryByIdAsync(request.BackupId, cancellationToken)
            ?? throw new InvalidOperationException($"备份记录不存在: {request.BackupId}");

        var plan = await _repository.GetPlanByIdAsync(history.PlanId, cancellationToken);
        if (ownerId != null && (plan == null || !IsOwnedBy(plan, ownerId)))
        {
            throw new UnauthorizedAccessException("备份记录不存在或无权访问");
        }

        var targetPath = request.TargetPath ?? plan?.SourcePath ?? throw new InvalidOperationException("无法确定恢复目标路径");

        if (_pathPolicy != null)
        {
            await _pathPolicy.EnsureAllowedAsync(targetPath, "恢复目标", ownerId, cancellationToken);
            await _pathPolicy.EnsureAllowedAsync(history.BackupPath, "备份归档", ownerId, cancellationToken);
        }

        // 旧版目录格式（迁移前数据）：直接按目录拷贝
        if (Directory.Exists(history.BackupPath) && !File.Exists(history.BackupPath))
        {
            var legacyProgress = new RestoreProgressDto
            {
                TaskId = Guid.NewGuid().ToString(),
                OwnerId = ownerId,
                Status = RestoreStatus.Running,
                TotalFiles = history.FileCount,
                TotalSize = history.TotalSize
            };

            _restoreProgress[legacyProgress.TaskId] = legacyProgress;

            await LogSafeAsync(_executionLogService.AddInfoAsync(
                legacyProgress.TaskId, "restore", $"开始恢复到 {targetPath}（旧版目录格式）", cancellationToken));

            var legacyCts = new CancellationTokenSource();
            _runningTasks[legacyProgress.TaskId] = legacyCts;

            _ = Task.Run(async () =>
            {
                try
                {
                    await ExecuteRestoreFromDirectoryAsync(history.BackupPath, targetPath, request, legacyProgress.TaskId, legacyCts.Token);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "恢复执行失败: {TaskId}", legacyProgress.TaskId);
                    await LogSafeAsync(_executionLogService.AddErrorAsync(
                        legacyProgress.TaskId, "restore", $"恢复失败：{ex.Message}", ex.ToString()));
                    if (_restoreProgress.TryGetValue(legacyProgress.TaskId, out var p))
                    {
                        _restoreProgress[legacyProgress.TaskId] = p with { Status = RestoreStatus.Failed, ErrorMessage = ex.Message };
                    }
                }
                finally
                {
                    _runningTasks.TryRemove(legacyProgress.TaskId, out _);
                }
            }, cancellationToken);

            return legacyProgress;
        }

        // 归档格式：规划恢复链（目标版本向前最近的完整备份 + 其间增量）
        var histories = await _repository.GetHistoryByPlanAsync(history.PlanId, cancellationToken);
        var chain = BackupArchive.PlanRestoreChain(histories, request.BackupId);
        if (chain.Count == 0)
        {
            throw new InvalidOperationException("备份记录不存在或未完成");
        }

        if (_pathPolicy != null)
        {
            foreach (var link in chain)
            {
                await _pathPolicy.EnsureAllowedAsync(link.BackupPath, "备份归档", ownerId, cancellationToken);
            }
        }

        // 进度分母取目标版本的完整文件清单（反映该时间点的全量状态）
        var targetManifest = await BackupArchive.ReadManifestAsync(
            history.BackupPath, plan?.EncryptionPassword, cancellationToken);
        var totalFiles = targetManifest?.AllFiles.Count ?? history.FileCount;
        var totalSize = targetManifest?.AllFiles.Sum(f => f.Size) ?? history.TotalSize;

        var taskId = Guid.NewGuid().ToString();
        var progress = new RestoreProgressDto
        {
            TaskId = taskId,
            OwnerId = ownerId,
            Status = RestoreStatus.Running,
            TotalFiles = totalFiles,
            TotalSize = totalSize
        };

        _restoreProgress[taskId] = progress;

        await LogSafeAsync(_executionLogService.AddInfoAsync(
            taskId, "restore", $"开始恢复到 {targetPath}，共 {chain.Count} 个版本", cancellationToken));

        var cts = new CancellationTokenSource();
        _runningTasks[taskId] = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await ExecuteRestoreChainAsync(chain, targetPath, request, plan?.EncryptionPassword, taskId, cts.Token);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "恢复执行失败: {TaskId}", taskId);
                await LogSafeAsync(_executionLogService.AddErrorAsync(taskId, "restore", $"恢复失败：{ex.Message}", ex.ToString()));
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

    /// <summary>
    /// 链式恢复：按版本顺序依次解压（链内后者覆盖前者，保证时间点一致），
    /// 每层增量解压后应用其删除列表；目标目录中已存在且非本次链内产出的文件
    /// 在 OverwriteExisting=false 时保留
    /// </summary>
    private async Task ExecuteRestoreChainAsync(
        List<BackupHistory> chain,
        string targetPath,
        RestoreRequest request,
        string? password,
        string taskId,
        CancellationToken cancellationToken)
    {
        var selectedFiles = request.SelectedFiles?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var writtenByThisRestore = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var deletedPaths = new List<string>();
        var processedFiles = 0;
        long processedSize = 0;
        var parent = Path.GetDirectoryName(Path.GetFullPath(targetPath)) ?? Path.GetTempPath();
        var stagingPath = Path.Combine(parent, $".nexus-restore-{taskId}");
        var rollbackPath = Path.Combine(parent, $".nexus-rollback-{taskId}");
        Directory.CreateDirectory(stagingPath);
        try
        {

        void ReportProgress(string currentFile)
        {
            if (!_restoreProgress.TryGetValue(taskId, out var progress)) return;

            _restoreProgress[taskId] = progress with
            {
                ProcessedFiles = processedFiles,
                ProcessedSize = processedSize,
                Progress = progress.TotalFiles > 0 ? (double)processedFiles / progress.TotalFiles * 100 : 0,
                CurrentFile = currentFile
            };
        }

        foreach (var link in chain)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var extracted = await BackupArchive.ExtractArchiveAsync(
                link.BackupPath,
                stagingPath,
                password,
                shouldExtract: relativePath =>
                {
                    if (selectedFiles != null && !selectedFiles.Contains(relativePath)) return false;

                    // 链内已产出的文件允许被后续增量覆盖；目标目录预存文件尊重 OverwriteExisting
                    if (!writtenByThisRestore.Contains(relativePath)
                        && !request.OverwriteExisting
                        && File.Exists(Path.Combine(targetPath, relativePath)))
                    {
                        return false;
                    }

                    return true;
                },
                onFileExtracted: file =>
                {
                    writtenByThisRestore.Add(file.Path);
                    processedFiles++;
                    processedSize += file.Size;
                    ReportProgress(file.Path);
                },
                cancellationToken);

            // 应用该层的删除列表（选择性恢复时不做删除，避免误删用户未选中的文件）
            if (selectedFiles == null)
            {
                var manifest = await BackupArchive.ReadManifestAsync(link.BackupPath, password, cancellationToken);
                if (manifest is { DeletedPaths.Count: > 0 })
                {
                    foreach (var deleted in manifest.DeletedPaths)
                    {
                        var deletedPath = Path.GetFullPath(Path.Combine(stagingPath, deleted));

                        // 删除列表来自归档清单：必须做根包含校验，
                        // 否则被篡改的归档可用 ..\ 删掉恢复目标之外的文件（Zip Slip 的删除变体）。
                        if (!PathHelper.IsWithinRoot(deletedPath, stagingPath))
                        {
                            _logger.LogWarning("跳过越界删除路径: {Path}", deletedPath);
                            continue;
                        }

                        if (File.Exists(deletedPath))
                        {
                            File.Delete(deletedPath);
                        }
                        deletedPaths.Add(deleted);
                    }
                }
            }

            _logger.LogInformation("恢复链一层完成: {HistoryId}, 解出 {Count} 个文件", link.Id, extracted);
        }

        await PublishStagedRestoreAsync(stagingPath, targetPath, rollbackPath, request.OverwriteExisting, deletedPaths, cancellationToken);
        }
        finally
        {
            if (Directory.Exists(stagingPath)) Directory.Delete(stagingPath, true);
            if (Directory.Exists(rollbackPath)) Directory.Delete(rollbackPath, true);
        }

        if (_restoreProgress.TryGetValue(taskId, out var finalProgress))
        {
            _restoreProgress[taskId] = finalProgress with { Status = RestoreStatus.Completed, Progress = 100 };
        }

        _logger.LogInformation("恢复完成: {TaskId}, 文件数: {FileCount}", taskId, processedFiles);

        await LogSafeAsync(_executionLogService.AddInfoAsync(
            taskId, "restore", $"恢复完成，共写入 {processedFiles} 个文件", cancellationToken));
    }

    private async Task PublishStagedRestoreAsync(
        string stagingPath,
        string targetPath,
        string rollbackPath,
        bool overwriteExisting,
        IReadOnlyCollection<string> deletedPaths,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(targetPath);
        var created = new List<string>();
        var backedUp = new List<(string Target, string Backup)>();

        async Task BackupAsync(string target)
        {
            if (!File.Exists(target)) return;
            var relative = Path.GetRelativePath(targetPath, target);
            var backup = Path.Combine(rollbackPath, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
            await Task.Run(() => File.Copy(target, backup, overwrite: true), cancellationToken);
            backedUp.Add((target, backup));
        }

        var finalRelativePaths = Directory.EnumerateFiles(stagingPath, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(stagingPath, path).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var staged in Directory.EnumerateFiles(stagingPath, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(stagingPath, staged);
                var destination = Path.Combine(targetPath, relative);
                if (!overwriteExisting && File.Exists(destination))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var existed = File.Exists(destination);
                await BackupAsync(destination);
                File.Move(staged, destination, overwrite: true);
                if (!existed) created.Add(destination);
            }

            foreach (var deleted in deletedPaths)
            {
                // 后续版本重新创建的文件仍存在于 staging，不能被较早版本的删除列表再次删掉。
                if (finalRelativePaths.Contains(deleted.Replace('\\', '/')))
                {
                    continue;
                }
                var target = Path.GetFullPath(Path.Combine(targetPath, deleted));
                if (!PathHelper.IsWithinRoot(target, targetPath) || !File.Exists(target)) continue;
                await BackupAsync(target);
                File.Delete(target);
            }
        }
        catch
        {
            foreach (var createdFile in created)
            {
                try { if (File.Exists(createdFile)) File.Delete(createdFile); } catch { }
            }
            foreach (var (target, backup) in backedUp)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(backup, target, overwrite: true);
                }
                catch (Exception restoreError)
                {
                    _logger.LogError(restoreError, "恢复回滚失败，保留回滚副本: {Backup}", backup);
                }
            }
            throw;
        }
    }

    /// <summary>
    /// 旧版目录格式恢复（迁移前数据兼容）
    /// </summary>
    private async Task ExecuteRestoreFromDirectoryAsync(
        string backupPath,
        string targetPath,
        RestoreRequest request,
        string taskId,
        CancellationToken cancellationToken)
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
            File.Copy(file, destPath, true);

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

        await LogSafeAsync(_executionLogService.AddInfoAsync(
            taskId, "restore", $"恢复完成，共写入 {processedFiles} 个文件", cancellationToken));

        await Task.CompletedTask;
    }

    public Task<RestoreProgressDto?> GetRestoreProgressAsync(string taskId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        _restoreProgress.TryGetValue(taskId, out var progress);
        if (progress != null && ownerId != null && !string.Equals(progress.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return Task.FromResult<RestoreProgressDto?>(null);
        }
        return Task.FromResult(progress);
    }

    public Task CancelRestoreAsync(string taskId, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        if (ownerId != null)
        {
            _restoreProgress.TryGetValue(taskId, out var progress);
            if (progress == null || !string.Equals(progress.OwnerId, ownerId, StringComparison.Ordinal))
            {
                return Task.CompletedTask;
            }
        }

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
        var completed = (await _repository.GetHistoryByPlanAsync(plan.Id, cancellationToken))
            .Where(h => h.Status == BackupStatuses.Completed)
            .OrderByDescending(h => h.VersionNumber)
            .ToList();
        var latestFullIndex = completed.FindIndex(h => h.Type == BackupTypes.Full);

        // MaxVersions 是软上限：最新完整备份及其后的全部增量构成最小可恢复链，
        // 不能为了满足版本数把基线删掉，否则保留的增量全部失效。
        var oldHistories = completed
            .Skip(Math.Max(0, plan.MaxVersions))
            .Where(h => completed.IndexOf(h) > latestFullIndex)
            .ToList();

        foreach (var history in oldHistories)
        {
            if (File.Exists(history.BackupPath))
            {
                try
                {
                    File.Delete(history.BackupPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "删除旧备份归档失败: {Path}", history.BackupPath);
                }
            }
            else if (Directory.Exists(history.BackupPath))
            {
                try
                {
                    Directory.Delete(history.BackupPath, true);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "删除旧版备份目录失败: {Path}", history.BackupPath);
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
            CreatedAt = plan.CreatedAt,
            CompressionEnabled = plan.CompressionEnabled,
            HasEncryptionPassword = !string.IsNullOrEmpty(plan.EncryptionPassword)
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
