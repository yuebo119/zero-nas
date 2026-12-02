using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 目录快照服务（硬链接快照 + 保留期 + WORM 锁定）
///
/// 保护边界：硬链接与源文件共享 inode，源文件删除或改名覆盖不影响快照；
/// 原地改写（同 inode 写回）会同时改变快照，此类场景需要文件系统 CoW，见实体注释。
/// 跨卷或不支持硬链接的文件系统自动回退为整目录复制（StorageMode=Copy）。
/// </summary>
public class SnapshotService(
    ISnapshotRepository repository,
    ILogger<SnapshotService> logger,
    ISettingsService? settingsService = null) : ISnapshotService
{
    private readonly ISnapshotRepository _repository = repository;
    private readonly ILogger<SnapshotService> _logger = logger;
    private readonly ISettingsService? _settingsService = settingsService;

    /// <summary>单次快照的最大文件数（防止超大目录拖死请求线程）</summary>
    private const int MaxSnapshotFiles = 200_000;

    public async Task<SnapshotDto> CreateAsync(
        CreateSnapshotRequest request,
        string userId,
        bool isAdmin = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.SourcePath))
        {
            throw new ArgumentException("源目录不能为空");
        }

        var sourcePath = Path.GetFullPath(request.SourcePath);
        await EnsurePathAllowedAsync(sourcePath, userId, isAdmin, "源目录");
        if (!Directory.Exists(sourcePath))
        {
            throw new DirectoryNotFoundException($"源目录不存在: {sourcePath}");
        }

        var retentionDays = request.RetentionDays is > 0 and <= 3650
            ? request.RetentionDays
            : throw new ArgumentException("保留天数必须在 1 到 3650 之间");

        var snapshotId = Guid.NewGuid().ToString();
        var snapshotRoot = GetSnapshotsRoot();
        var snapshotPath = Path.Combine(snapshotRoot, snapshotId);

        var snapshot = new Snapshot
        {
            Id = snapshotId,
            Name = string.IsNullOrWhiteSpace(request.Name)
                ? $"快照 {DateTime.Now:yyyy-MM-dd HH:mm}"
                : request.Name,
            SourcePath = sourcePath,
            SnapshotPath = snapshotPath,
            RetentionDays = retentionDays,
            ExpiresAt = DateTime.UtcNow.AddDays(retentionDays),
            Status = SnapshotStatuses.Creating,
            CreatedBy = userId
        };

        if (request.LockDays is > 0)
        {
            snapshot.IsLocked = true;
            snapshot.LockedUntil = DateTime.UtcNow.AddDays(request.LockDays.Value);
        }

        snapshot = await _repository.CreateAsync(snapshot, ct);

        // 同步执行：硬链接创建是纯元数据操作，速度接近遍历目录
        try
        {
            var files = Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories).ToList();
            if (files.Count > MaxSnapshotFiles)
            {
                throw new InvalidOperationException(
                    $"源目录文件数 {files.Count} 超过单次快照上限 {MaxSnapshotFiles}");
            }

            Directory.CreateDirectory(snapshotPath);

            var storageMode = SnapshotStorageModes.HardLink;
            var totalSize = 0L;

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();

                var relativePath = Path.GetRelativePath(sourcePath, file);
                var destPath = Path.Combine(snapshotPath, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);

                try
                {
                    File.CreateHardLink(destPath, file);
                }
                catch (Exception ex) when (ex is IOException or NotSupportedException or PlatformNotSupportedException)
                {
                    // 跨卷/文件系统不支持硬链接：整文件复制回退（仅对剩余文件生效，已建的硬链接保留）
                    if (storageMode == SnapshotStorageModes.HardLink)
                    {
                        storageMode = SnapshotStorageModes.Copy;
                        _logger.LogWarning("硬链接不可用（{Reason}），快照 {Id} 回退为复制模式", ex.Message, snapshotId);
                    }
                    File.Copy(file, destPath);
                }

                totalSize += new FileInfo(file).Length;
            }

            snapshot.StorageMode = storageMode;
            snapshot.FileCount = files.Count;
            snapshot.TotalSize = totalSize;
            snapshot.Status = SnapshotStatuses.Completed;
            snapshot = await _repository.UpdateAsync(snapshot, ct);

            _logger.LogInformation(
                "快照创建完成: {Id}, 源={Source}, 文件数={FileCount}, 模式={Mode}",
                snapshotId, sourcePath, files.Count, storageMode);

            return ToDto(snapshot);
        }
        catch (Exception ex)
        {
            snapshot.Status = SnapshotStatuses.Failed;
            snapshot.ErrorMessage = ex.Message;
            await _repository.UpdateAsync(snapshot, ct);

            _logger.LogError(ex, "快照创建失败: {Id}", snapshotId);

            // 清理半成品快照目录
            try
            {
                if (Directory.Exists(snapshotPath)) Directory.Delete(snapshotPath, recursive: true);
            }
            catch (IOException cleanupEx)
            {
                _logger.LogWarning(cleanupEx, "清理失败快照目录失败: {Path}", snapshotPath);
            }

            throw;
        }
    }

    public async Task<PagedResult<SnapshotDto>> GetListAsync(
        int page, int pageSize, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        // 非管理员只看到自己创建的快照，避免源路径与文件清单泄露。
        var (items, total) = isAdmin
            ? await _repository.GetPagedAsync(page, pageSize, ct)
            : await _repository.GetPagedByCreatorAsync(page, pageSize, userId, ct);
        return new PagedResult<SnapshotDto>(
            items.Select(ToDto).ToList(),
            new PaginationDto(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    public async Task<SnapshotDto?> GetByIdAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        var snapshot = await _repository.GetByIdAsync(id, ct);
        if (snapshot == null || !CanAccess(snapshot, userId, isAdmin))
        {
            return null;
        }

        return ToDto(snapshot);
    }

    public async Task<List<SnapshotFileDto>> GetFilesAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        var snapshot = await GetOwnedSnapshotAsync(id, userId, isAdmin, ct);

        if (!Directory.Exists(snapshot.SnapshotPath))
        {
            throw new DirectoryNotFoundException($"快照目录不存在: {snapshot.SnapshotPath}");
        }

        return [.. Directory.EnumerateFiles(snapshot.SnapshotPath, "*", SearchOption.AllDirectories)
            .Select(f =>
            {
                var info = new FileInfo(f);
                return new SnapshotFileDto(
                    Path.GetRelativePath(snapshot.SnapshotPath, f),
                    info.Length,
                    info.LastWriteTimeUtc);
            })
            .OrderBy(f => f.Path, StringComparer.Ordinal)];
    }

    public async Task<SnapshotRestoreResultDto> RestoreAsync(
        string id,
        RestoreSnapshotRequest request,
        string userId,
        bool isAdmin = false,
        CancellationToken ct = default)
    {
        var snapshot = await GetOwnedSnapshotAsync(id, userId, isAdmin, ct);

        if (!Directory.Exists(snapshot.SnapshotPath))
        {
            throw new DirectoryNotFoundException($"快照目录不存在: {snapshot.SnapshotPath}");
        }

        var targetPath = string.IsNullOrWhiteSpace(request.TargetPath)
            ? snapshot.SourcePath
            : Path.GetFullPath(request.TargetPath);

        await EnsurePathAllowedAsync(targetPath, userId, isAdmin, "恢复目标");

        if (Path.GetFullPath(targetPath) == Path.GetFullPath(snapshot.SnapshotPath))
        {
            throw new InvalidOperationException("恢复目标不能是快照目录自身");
        }

        Directory.CreateDirectory(targetPath);

        var restoredFiles = 0;
        long restoredSize = 0;

        foreach (var file in Directory.EnumerateFiles(snapshot.SnapshotPath, "*", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();

            var relativePath = Path.GetRelativePath(snapshot.SnapshotPath, file);
            var destPath = Path.Combine(targetPath, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);

            // 先写同目录临时文件再原子替换：复制失败或取消时，原目标文件仍然保留。
            // 临时副本也避免硬链接快照与源文件同 inode 时的“复制到自身”问题。
            var tempPath = destPath + $".restore-{Guid.NewGuid():N}.tmp";
            try
            {
                File.Copy(file, tempPath);
                File.Move(tempPath, destPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }

            restoredFiles++;
            restoredSize += new FileInfo(file).Length;
        }

        _logger.LogInformation(
            "快照恢复完成: {Id} -> {Target}, 文件数={FileCount}", id, targetPath, restoredFiles);

        return new SnapshotRestoreResultDto(restoredFiles, restoredSize, targetPath);
    }

    public async Task<SnapshotDto> LockAsync(string id, int? lockDays, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        var snapshot = await GetOwnedSnapshotAsync(id, userId, isAdmin, ct);

        if (lockDays is <= 0)
        {
            throw new ArgumentException("锁定天数必须大于 0（永久锁定请传 null）");
        }

        snapshot.IsLocked = true;
        snapshot.LockedUntil = lockDays.HasValue ? DateTime.UtcNow.AddDays(lockDays.Value) : null;
        snapshot = await _repository.UpdateAsync(snapshot, ct);

        _logger.LogInformation("快照已 WORM 锁定: {Id}, 锁定至={LockedUntil}", id, snapshot.LockedUntil);
        return ToDto(snapshot);
    }

    public async Task<SnapshotDto> UnlockAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        var snapshot = await GetOwnedSnapshotAsync(id, userId, isAdmin, ct);

        snapshot.IsLocked = false;
        snapshot.LockedUntil = null;
        snapshot = await _repository.UpdateAsync(snapshot, ct);

        _logger.LogInformation("快照已解锁: {Id}", id);
        return ToDto(snapshot);
    }

    public async Task DeleteAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default)
    {
        var snapshot = await GetOwnedSnapshotAsync(id, userId, isAdmin, ct);

        EnsureDeletable(snapshot);

        try
        {
            if (Directory.Exists(snapshot.SnapshotPath))
            {
                Directory.Delete(snapshot.SnapshotPath, recursive: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "删除快照目录失败: {Path}", snapshot.SnapshotPath);
            throw new InvalidOperationException($"删除快照目录失败: {ex.Message}");
        }

        await _repository.DeleteAsync(id, ct);
        _logger.LogInformation("快照已删除: {Id}", id);
    }

    public async Task<int> CleanupExpiredAsync(CancellationToken ct = default)
    {
        var expired = await _repository.GetExpiredAsync(DateTime.UtcNow, ct);
        var deleted = 0;

        foreach (var snapshot in expired)
        {
            ct.ThrowIfCancellationRequested();

            // 锁定中的快照跳过（锁定期满后才允许清理）
            if (IsLockActive(snapshot))
            {
                continue;
            }

            try
            {
                if (Directory.Exists(snapshot.SnapshotPath))
                {
                    Directory.Delete(snapshot.SnapshotPath, recursive: true);
                }

                await _repository.DeleteAsync(snapshot.Id, ct);
                deleted++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "清理过期快照失败: {Id}", snapshot.Id);
            }
        }

        if (deleted > 0)
        {
            _logger.LogInformation("清理过期快照 {Count} 个", deleted);
        }

        return deleted;
    }

    /// <summary>
    /// 非管理员的路径必须位于其用户物理根内；管理员不受限。
    /// 快照会把整棵目录硬链接/复制进快照库，路径不受控等于任意目录读取与任意路径写入。
    /// </summary>
    private async Task EnsurePathAllowedAsync(string path, string userId, bool isAdmin, string label)
    {
        if (isAdmin) return;

        string? configuredRoot = null;
        if (_settingsService != null)
        {
            var config = await _settingsService.GetRootDirectoryAsync();
            configuredRoot = config.Path;
        }

        var userRoot = PathHelper.ResolveUserRoot(configuredRoot, userId);
        if (!PathHelper.IsWithinRoot(path, userRoot))
        {
            throw new UnauthorizedAccessException($"{label}超出用户存储范围");
        }
    }

    /// <summary>
    /// 快照归属校验：非管理员只能操作自己创建的快照。
    /// </summary>
    private static bool CanAccess(Snapshot snapshot, string userId, bool isAdmin) =>
        isAdmin || string.Equals(snapshot.CreatedBy, userId, StringComparison.Ordinal);

    /// <summary>
    /// 取快照并校验归属（不存在或无权访问统一抛 InvalidOperationException，
    /// 避免通过错误信息区分"不存在"与"他人的快照"）。
    /// </summary>
    private async Task<Snapshot> GetOwnedSnapshotAsync(string id, string userId, bool isAdmin, CancellationToken ct)
    {
        var snapshot = await _repository.GetByIdAsync(id, ct)
            ?? throw new InvalidOperationException($"快照不存在: {id}");

        if (!CanAccess(snapshot, userId, isAdmin))
        {
            throw new InvalidOperationException($"快照不存在: {id}");
        }

        return snapshot;
    }

    /// <summary>
    /// 锁定是否仍有效（永久锁定或锁定期未满）
    /// </summary>
    private static bool IsLockActive(Snapshot snapshot) =>
        snapshot.IsLocked && (snapshot.LockedUntil == null || snapshot.LockedUntil > DateTime.UtcNow);

    private static void EnsureDeletable(Snapshot snapshot)
    {
        if (IsLockActive(snapshot))
        {
            throw new InvalidOperationException(
                snapshot.LockedUntil == null
                    ? "快照已永久锁定，请先解锁再删除"
                    : $"快照锁定至 {snapshot.LockedUntil:yyyy-MM-dd HH:mm} UTC，锁定期满后才能删除");
        }
    }

    /// <summary>
    /// 快照存储根目录（与模型等同级数据目录）
    /// </summary>
    internal static string GetSnapshotsRoot() =>
        Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "snapshots");

    private static SnapshotDto ToDto(Snapshot snapshot) => new()
    {
        Id = snapshot.Id,
        Name = snapshot.Name,
        SourcePath = snapshot.SourcePath,
        SnapshotPath = snapshot.SnapshotPath,
        StorageMode = snapshot.StorageMode,
        FileCount = snapshot.FileCount,
        TotalSize = snapshot.TotalSize,
        RetentionDays = snapshot.RetentionDays,
        ExpiresAt = snapshot.ExpiresAt,
        IsLocked = snapshot.IsLocked,
        LockedUntil = snapshot.LockedUntil,
        Status = snapshot.Status,
        ErrorMessage = snapshot.ErrorMessage,
        CreatedAt = snapshot.CreatedAt
    };
}
