using System.Collections.Concurrent;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 文件同步服务
/// 负责将物理文件系统与数据库元数据进行同步
/// </summary>
public class FileSyncService(
    IAuthService authService,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<FileSyncService> logger) : IFileSyncService
{
    private readonly IAuthService _authService = authService;
    private readonly IServiceScopeFactory _serviceScopeFactory = serviceScopeFactory;
    private readonly ILogger<FileSyncService> _logger = logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider = new();

    // 同步任务状态存储（内存缓存，生产环境可使用 Redis）
    private static readonly ConcurrentDictionary<string, SyncTaskState> _syncTasks = new();

    /// <summary>
    /// 启动文件同步任务
    /// </summary>
    public async Task<SyncStartResponse> StartSyncAsync(SyncRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogInformation("启动文件同步: UserId={UserId}, DirectoryPath={DirectoryPath}, Recursive={Recursive}",
            currentUser.Id, request.DirectoryPath, request.Recursive);

        // 检查是否已有正在运行的同步任务
        var runningTask = _syncTasks.Values.FirstOrDefault(t => 
            t.UserId == currentUser.Id && t.Status == "running");
        if (runningTask != null)
        {
            throw new InvalidOperationException("已有同步任务正在进行中");
        }

        // 创建同步任务
        var taskId = Guid.NewGuid().ToString();
        var taskState = new SyncTaskState
        {
            TaskId = taskId,
            UserId = currentUser.Id,
            DirectoryPath = request.DirectoryPath,
            Recursive = request.Recursive,
            Status = "pending",
            TotalFiles = 0,
            ProcessedFiles = 0,
            AddedFiles = 0,
            RemovedFiles = 0,
            UpdatedFiles = 0,
            Errors = [],
            CreatedAt = DateTime.UtcNow
        };

        _syncTasks[taskId] = taskState;

        // 异步执行同步任务（使用新的作用域获取独立的 Repository 实例）
        _ = Task.Run(async () =>
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var fileRepository = scope.ServiceProvider.GetRequiredService<IFileRepository>();
            var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            await ExecuteSyncAsync(taskState, fileRepository, settingsService);
        });

        return new SyncStartResponse(taskId, "同步任务已启动");
    }

    /// <summary>
    /// 获取同步任务状态
    /// </summary>
    public async Task<SyncStatusResponse> GetSyncStatusAsync(string taskId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();

        if (!_syncTasks.TryGetValue(taskId, out var taskState))
        {
            throw new KeyNotFoundException("同步任务不存在");
        }

        // 验证任务所有权
        if (taskState.UserId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权访问此同步任务");
        }

        return new SyncStatusResponse(
            taskState.TaskId,
            taskState.Status,
            taskState.TotalFiles,
            taskState.ProcessedFiles,
            taskState.AddedFiles,
            taskState.RemovedFiles,
            taskState.UpdatedFiles,
            [.. taskState.Errors],
            taskState.StartedAt,
            taskState.CompletedAt
        );
    }

    /// <summary>
    /// 执行同步任务
    /// </summary>
    private async Task ExecuteSyncAsync(SyncTaskState taskState, IFileRepository fileRepository, ISettingsService settingsService)
    {
        try
        {
            taskState.Status = "running";
            taskState.StartedAt = DateTime.UtcNow;

            _logger.LogInformation("开始执行同步任务: TaskId={TaskId}", taskState.TaskId);

            // 获取用户配置的根目录，并落到该用户的物理子树。
            // 未配置时与 FileService 一致回退到默认 StorageRoot，
            // 否则会出现“上传能用、同步却要求先配置根目录”的矛盾。
            var rootDirConfig = await settingsService.GetRootDirectoryAsync();
            var configuredRoot = string.IsNullOrWhiteSpace(rootDirConfig.Path)
                ? PathHelper.StorageRoot
                : rootDirConfig.Path;

            var syncRootPath = PathHelper.ResolveUserRoot(configuredRoot, taskState.UserId);
            
            // 确定要同步的目录
            var syncPath = string.IsNullOrEmpty(taskState.DirectoryPath)
                ? syncRootPath
                : Path.Combine(syncRootPath, taskState.DirectoryPath);

            // 路径包含校验：任务把 DirectoryPath 原样存下（可能是绝对路径或含 ..），
            // 不校验即可让普通用户把 C:\Windows 之类的目录扫描进自己的文件列表，
            // 之后通过下载/删除/改名直接作用于真实系统文件。
            syncPath = Path.GetFullPath(syncPath);
            if (!PathHelper.IsWithinRoot(syncPath, syncRootPath))
            {
                throw new UnauthorizedAccessException("同步目录必须位于配置的根目录内");
            }

            if (!Directory.Exists(syncPath))
            {
                throw new DirectoryNotFoundException($"目录不存在: {syncPath}");
            }

            _logger.LogInformation("同步目录: {SyncPath}, 根目录: {RootPath}", syncPath, syncRootPath);

            // 1. 扫描物理文件
            var physicalFiles = await ScanPhysicalFilesAsync(syncPath, syncRootPath, taskState.Recursive, taskState);
            if (taskState.Errors.Count > 0)
            {
                throw new InvalidOperationException("物理扫描不完整，已取消本次同步以避免误删记录");
            }

            // 同步范围（相对用户根，统一正斜杠）：只对这段子树做增删改，
            // 避免"同步一个子目录却清空该用户其它目录记录"。
            var scanPrefix = PathHelper.GetRelativePathNormalized(syncRootPath, syncPath).Replace('\\', '/').Trim('/');
            if (scanPrefix == ".")
            {
                scanPrefix = string.Empty;
            }

            // 2. 以物理文件为准进行差量同步（保留未变化记录的 ID 与关联）
            await SyncWithPhysicalFilesAsync(physicalFiles, scanPrefix, taskState, fileRepository);

            taskState.Status = "completed";
            taskState.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "同步任务完成: TaskId={TaskId}, Added={Added}, Removed={Removed}, Updated={Updated}",
                taskState.TaskId, taskState.AddedFiles, taskState.RemovedFiles, taskState.UpdatedFiles);
        }
        catch (Exception ex)
        {
            taskState.Status = "failed";
            taskState.CompletedAt = DateTime.UtcNow;
            taskState.Errors.Add($"同步失败: {ex.Message}");

            _logger.LogError(ex, "同步任务失败: TaskId={TaskId}", taskState.TaskId);
        }
    }

    /// <summary>
    /// 扫描物理文件
    /// </summary>
    private async Task<Dictionary<string, PhysicalFileInfo>> ScanPhysicalFilesAsync(
        string scanPath, string rootPath, bool recursive, SyncTaskState taskState)
    {
        var files = new Dictionary<string, PhysicalFileInfo>(StringComparer.OrdinalIgnoreCase);

        await Task.Run(() =>
        {
            void Visit(FileSystemInfo entry)
            {
                try
                {
                    var relativePath = GetRelativePath(rootPath, entry.FullName);

                    // 隐藏项不登记，但必须记录被跳过的路径：删除判定要排除它们，
                    // 否则“扫描看不见”会被当成“物理缺失”，一次同步就删掉记录。
                    if ((entry.Attributes & FileAttributes.Hidden) != 0)
                    {
                        taskState.SkippedPaths.Add(relativePath);
                        return;
                    }

                    if (entry is DirectoryInfo dir)
                    {
                        files[relativePath] = new PhysicalFileInfo
                        {
                            FullPath = dir.FullName,
                            RelativePath = relativePath,
                            Name = dir.Name,
                            IsDirectory = true,
                            Size = 0,
                            LastModified = dir.LastWriteTimeUtc,
                            CreatedAt = dir.CreationTimeUtc
                        };

                        // 逐层递归而不是 EnumerateFiles(AllDirectories)：后者不会剪枝，
                        // 隐藏目录里的文件仍会被枚举出来，父目录记录却不在本次扫描里。
                        if (recursive)
                        {
                            foreach (var child in dir.EnumerateFileSystemInfos())
                            {
                                Visit(child);
                            }
                        }
                    }
                    else if (entry is FileInfo fileInfo)
                    {
                        files[relativePath] = new PhysicalFileInfo
                        {
                            FullPath = fileInfo.FullName,
                            RelativePath = relativePath,
                            Name = fileInfo.Name,
                            IsDirectory = false,
                            Size = fileInfo.Length,
                            LastModified = fileInfo.LastWriteTimeUtc,
                            CreatedAt = fileInfo.CreationTimeUtc
                        };
                    }
                }
                catch (Exception ex)
                {
                    taskState.Errors.Add($"扫描条目失败: {entry.FullName} - {ex.Message}");
                    _logger.LogWarning(ex, "扫描条目失败: {Path}", entry.FullName);
                }
            }

            try
            {
                var root = new DirectoryInfo(scanPath);
                foreach (var child in root.EnumerateFileSystemInfos())
                {
                    Visit(child);
                }
            }
            catch (Exception ex)
            {
                taskState.Errors.Add($"扫描目录失败: {scanPath} - {ex.Message}");
                _logger.LogError(ex, "扫描目录失败: {Path}", scanPath);
            }
        });

        taskState.TotalFiles = files.Count;
        return files;
    }

    /// <summary>
    /// 以物理文件为准做差量同步：
    /// 未变化记录保留原 ID（分享/相册/权限关联不断），新增补记录，物理缺失的删除记录。
    /// 只处理 scanPrefix 子树，子树之外的记录保持不动。
    /// </summary>
    private async Task SyncWithPhysicalFilesAsync(
        Dictionary<string, PhysicalFileInfo> physicalFiles,
        string scanPrefix,
        SyncTaskState taskState,
        IFileRepository fileRepository)
    {
        taskState.CurrentOperation = "比对现有记录";

        bool InScope(string path) =>
            string.IsNullOrEmpty(scanPrefix)
            || path.Equals(scanPrefix, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(scanPrefix + "/", StringComparison.OrdinalIgnoreCase);

        // 取全部记录做父路径映射（父目录可能在扫描子树之外）；删除只作用于子树内。
        var existingAll = (await fileRepository.GetAllByOwnerAsync(taskState.UserId, includeDeleted: true)).ToList();
        var scopedExisting = existingAll.Where(f => InScope(f.Path)).ToList();

        var existingByPath = new Dictionary<string, FileItem>(StringComparer.OrdinalIgnoreCase);
        var duplicateIds = new List<string>();
        foreach (var group in scopedExisting.GroupBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
        {
            var canonical = group.FirstOrDefault(f => !f.IsDeleted) ?? group.First();
            existingByPath[canonical.Path] = canonical;
            duplicateIds.AddRange(group.Where(f => !ReferenceEquals(f, canonical)).Select(f => f.Id));
        }

        // 共享根目录下可能存在其他用户的物理文件：同步只能登记自己的内容，
        // 抢注他人物理路径会让后续删除/改名作用到别人的文件上。
        var foreignPhysicalPaths = (await fileRepository.GetAllFilesForDuplicateCheckAsync(null))
            .Where(f => f.OwnerId != taskState.UserId)
            .Select(f => f.PhysicalPath)
            .Where(p => !string.IsNullOrEmpty(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        taskState.CurrentOperation = "比对文件";

        var newItems = new List<FileItem>();
        var updates = new List<FileItem>();
        var scannedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (relativePath, physicalFile) in physicalFiles)
        {
            taskState.ProcessedFiles++;

            if (foreignPhysicalPaths.Contains(physicalFile.FullPath))
            {
                taskState.Errors.Add($"跳过其他用户的文件: {physicalFile.FullPath}");
                continue;
            }

            if (!scannedPaths.Add(physicalFile.RelativePath))
            {
                _logger.LogWarning("跳过重复路径: {Path}", physicalFile.RelativePath);
                continue;
            }

            var (mimeType, extension) = ResolveMetadata(physicalFile);

            if (existingByPath.TryGetValue(physicalFile.RelativePath, out var item))
            {
                var changed = item.Name != physicalFile.Name
                    || item.Size != physicalFile.Size
                    || item.IsDirectory != physicalFile.IsDirectory
                    || !string.Equals(item.PhysicalPath, physicalFile.FullPath, StringComparison.OrdinalIgnoreCase)
                    || item.IsDeleted;

                if (changed)
                {
                    item.Name = physicalFile.Name;
                    item.Size = physicalFile.Size;
                    item.IsDirectory = physicalFile.IsDirectory;
                    item.MimeType = mimeType;
                    item.Extension = extension;
                    item.PhysicalPath = physicalFile.FullPath;
                    item.IsDeleted = false;
                    item.DeletedAt = null;
                    item.UpdatedAt = physicalFile.LastModified;
                    updates.Add(item);
                    taskState.UpdatedFiles++;
                }
            }
            else
            {
                var newFile = CreateFileItem(physicalFile, taskState.UserId);
                newItems.Add(newFile);
                taskState.AddedFiles++;
            }
        }

        // 物理不存在的记录（含重复路径的冗余行）→ 级联删除。
        // 非递归同步只处理扫描目录的直接子项，不能把更深的记录当"物理缺失"删掉。
        bool IsRemovalCandidate(FileItem item)
        {
            if (taskState.Recursive)
            {
                return true;
            }

            var parent = GetParentPath(item.Path);
            return string.Equals(parent, scanPrefix, StringComparison.OrdinalIgnoreCase);
        }

        // 扫描时被跳过的隐藏项（含其子树）不参与删除判定：
        // 它们不是"物理缺失"，只是本次没有登记。
        bool IsUnderSkippedPath(string path)
        {
            if (taskState.SkippedPaths.Count == 0)
            {
                return false;
            }

            var current = path;
            while (!string.IsNullOrEmpty(current))
            {
                if (taskState.SkippedPaths.Contains(current))
                {
                    return true;
                }

                var separatorIndex = current.LastIndexOf('/');
                current = separatorIndex > 0 ? current[..separatorIndex] : string.Empty;
            }

            return false;
        }

        var removalCandidates = scopedExisting
            .Where(IsRemovalCandidate)
            // 回收站记录的物理文件已被移走，属于预期状态；当成"物理缺失"会把
            // 回收站行连同分享/相册/AI 关联一起永久删除（不可恢复）。
            .Where(f => !f.IsDeleted)
            .Where(f => !IsUnderSkippedPath(f.Path))
            .ToList();
        var removedIds = removalCandidates
            .Where(f => !scannedPaths.Contains(f.Path))
            // 扫描结束后文件可能已由上传/外部写入补齐；删除前再次确认物理路径仍不存在。
            .Where(f => !File.Exists(f.PhysicalPath) && !Directory.Exists(f.PhysicalPath))
            .Select(f => f.Id)
            .Concat(duplicateIds.Where(id => removalCandidates.Any(f => f.Id == id)))
            .Distinct()
            .ToList();
        var removedIdSet = removedIds.ToHashSet(StringComparer.Ordinal);

        taskState.CurrentOperation = "写入数据库";

        if (removedIds.Count > 0)
        {
            foreach (var chunk in removedIds.Chunk(500))
            {
                var ids = chunk.ToArray();
                await fileRepository.DeleteCascadeByFileIdsAsync(ids);
                await fileRepository.DeleteManyAsync(ids);
            }
            taskState.RemovedFiles = removedIds.Count;
        }

        // 父路径映射：现有活跃记录 + 本次新增；新增覆盖同路径旧记录
        var pathToId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in existingAll.Where(f => !f.IsDeleted && !removedIdSet.Contains(f.Id)))
        {
            pathToId[item.Path] = item.Id;
        }
        foreach (var item in newItems)
        {
            pathToId[item.Path] = item.Id;
        }

        foreach (var item in newItems.Concat(updates))
        {
            var parentPath = GetParentPath(item.Path);
            item.ParentId = !string.IsNullOrEmpty(parentPath) && pathToId.TryGetValue(parentPath, out var parentId)
                ? parentId
                : null;
        }

        if (newItems.Count > 0)
        {
            await fileRepository.CreateManyAsync(newItems);
        }

        if (updates.Count > 0)
        {
            await fileRepository.UpdateManyAsync(updates);
        }

        _logger.LogInformation(
            "差量同步完成: 新增={Added}, 更新={Updated}, 删除={Removed}, 范围={Scope}",
            taskState.AddedFiles, taskState.UpdatedFiles, taskState.RemovedFiles,
            string.IsNullOrEmpty(scanPrefix) ? "<root>" : scanPrefix);
    }

    /// <summary>
    /// 解析 MIME 与扩展名
    /// </summary>
    private (string? MimeType, string? Extension) ResolveMetadata(PhysicalFileInfo physicalFile)
    {
        if (physicalFile.IsDirectory)
        {
            return (null, null);
        }

        var extension = Path.GetExtension(physicalFile.Name).ToLowerInvariant();
        _contentTypeProvider.TryGetContentType(physicalFile.Name, out var mimeType);
        return (mimeType ?? "application/octet-stream", extension);
    }
    

    /// <summary>
    /// 创建文件实体
    /// </summary>
    private FileItem CreateFileItem(PhysicalFileInfo physicalFile, string userId)
    {
        var extension = physicalFile.IsDirectory ? null : Path.GetExtension(physicalFile.Name).ToLowerInvariant();
        string? mimeType = null;
        
        if (!physicalFile.IsDirectory)
        {
            _contentTypeProvider.TryGetContentType(physicalFile.Name, out mimeType);
            mimeType ??= "application/octet-stream";
        }

        return new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = physicalFile.Name,
            Path = physicalFile.RelativePath,
            PhysicalPath = physicalFile.FullPath,
            Size = physicalFile.Size,
            MimeType = mimeType,
            Extension = extension,
            IsDirectory = physicalFile.IsDirectory,
            ParentId = null, // 稍后设置
            OwnerId = userId,
            CreatedAt = physicalFile.CreatedAt,
            UpdatedAt = physicalFile.LastModified
        };
    }

    /// <summary>
    /// 获取相对路径（使用 PathHelper 统一处理）
    /// </summary>
    private static string GetRelativePath(string rootPath, string fullPath)
    {
        return PathHelper.GetRelativePathNormalized(rootPath, fullPath);
    }

    /// <summary>
    /// 获取父路径（使用 PathHelper 统一处理）
    /// </summary>
    private static string GetParentPath(string path)
    {
        return PathHelper.GetParentPath(path);
    }

    /// <summary>
    /// 获取当前用户或抛出异常
    /// </summary>
    private async Task<User> GetCurrentUserOrThrowAsync()
    {
        var user = await _authService.GetCurrentUserAsync() ?? throw new UnauthorizedAccessException("用户未登录");
        return user;
    }
}

/// <summary>
/// 同步任务状态
/// </summary>
internal class SyncTaskState
{
    public string TaskId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string? DirectoryPath { get; set; }
    public bool Recursive { get; set; }
    public string Status { get; set; } = "pending";
    public string? CurrentOperation { get; set; }
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public int AddedFiles { get; set; }
    public int RemovedFiles { get; set; }
    public int UpdatedFiles { get; set; }
    public List<string> Errors { get; set; } = [];
    /// <summary>扫描时因隐藏属性被跳过的相对路径（删除判定必须排除其子树）</summary>
    public HashSet<string> SkippedPaths { get; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>
/// 物理文件信息
/// </summary>
internal class PhysicalFileInfo
{
    public string FullPath { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long Size { get; set; }
    public DateTime LastModified { get; set; }
    public DateTime CreatedAt { get; set; }
}
