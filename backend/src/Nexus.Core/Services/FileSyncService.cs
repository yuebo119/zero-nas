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
public class FileSyncService : IFileSyncService
{
    private readonly IFileRepository _fileRepository;
    private readonly IAuthService _authService;
    private readonly ISettingsService _settingsService;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<FileSyncService> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider;

    // 同步任务状态存储（内存缓存，生产环境可使用 Redis）
    private static readonly ConcurrentDictionary<string, SyncTaskState> _syncTasks = new();

    public FileSyncService(
        IFileRepository fileRepository,
        IAuthService authService,
        ISettingsService settingsService,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<FileSyncService> logger)
    {
        _fileRepository = fileRepository;
        _authService = authService;
        _settingsService = settingsService;
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
        _contentTypeProvider = new FileExtensionContentTypeProvider();
    }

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
            Errors = new List<string>(),
            CreatedAt = DateTime.UtcNow
        };

        _syncTasks[taskId] = taskState;

        // 异步执行同步任务（使用新的作用域避免 DbContext 生命周期问题）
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
            taskState.Errors.ToList(),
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

            // 获取用户配置的根目录
            var rootDirConfig = await settingsService.GetRootDirectoryAsync();
            if (!rootDirConfig.IsConfigured || string.IsNullOrEmpty(rootDirConfig.Path))
            {
                throw new InvalidOperationException("请先配置根目录");
            }

            var syncRootPath = rootDirConfig.Path;
            
            // 确定要同步的目录
            var syncPath = string.IsNullOrEmpty(taskState.DirectoryPath)
                ? syncRootPath
                : Path.Combine(syncRootPath, taskState.DirectoryPath);

            if (!Directory.Exists(syncPath))
            {
                throw new DirectoryNotFoundException($"目录不存在: {syncPath}");
            }

            _logger.LogInformation("同步目录: {SyncPath}, 根目录: {RootPath}", syncPath, syncRootPath);

            // 1. 扫描物理文件
            var physicalFiles = await ScanPhysicalFilesAsync(syncPath, syncRootPath, taskState.Recursive, taskState);

            // 2. 以物理文件为准进行同步（删除数据库中不存在的记录，添加新记录）
            await SyncWithPhysicalFilesAsync(physicalFiles, taskState, syncRootPath, fileRepository);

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
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        await Task.Run(() =>
        {
            try
            {
                // 扫描目录
                foreach (var dirPath in Directory.EnumerateDirectories(scanPath, "*", searchOption))
                {
                    try
                    {
                        var dirInfo = new DirectoryInfo(dirPath);
                        // 跳过隐藏目录
                        if ((dirInfo.Attributes & FileAttributes.Hidden) != 0)
                            continue;
                            
                        var relativePath = GetRelativePath(rootPath, dirPath);
                        
                        files[relativePath] = new PhysicalFileInfo
                        {
                            FullPath = dirPath,
                            RelativePath = relativePath,
                            Name = dirInfo.Name,
                            IsDirectory = true,
                            Size = 0,
                            LastModified = dirInfo.LastWriteTimeUtc,
                            CreatedAt = dirInfo.CreationTimeUtc
                        };
                    }
                    catch (Exception ex)
                    {
                        taskState.Errors.Add($"扫描目录失败: {dirPath} - {ex.Message}");
                        _logger.LogWarning(ex, "扫描目录失败: {Path}", dirPath);
                    }
                }

                // 扫描文件
                foreach (var filePath in Directory.EnumerateFiles(scanPath, "*", searchOption))
                {
                    try
                    {
                        var fileInfo = new FileInfo(filePath);
                        // 跳过隐藏文件
                        if ((fileInfo.Attributes & FileAttributes.Hidden) != 0)
                            continue;
                            
                        var relativePath = GetRelativePath(rootPath, filePath);
                        
                        files[relativePath] = new PhysicalFileInfo
                        {
                            FullPath = filePath,
                            RelativePath = relativePath,
                            Name = fileInfo.Name,
                            IsDirectory = false,
                            Size = fileInfo.Length,
                            LastModified = fileInfo.LastWriteTimeUtc,
                            CreatedAt = fileInfo.CreationTimeUtc
                        };
                    }
                    catch (Exception ex)
                    {
                        taskState.Errors.Add($"扫描文件失败: {filePath} - {ex.Message}");
                        _logger.LogWarning(ex, "扫描文件失败: {Path}", filePath);
                    }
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
    /// 以物理文件为准进行同步
    /// 策略：先删除数据库中所有记录，然后根据物理文件重新创建
    /// </summary>
    private async Task SyncWithPhysicalFilesAsync(
        Dictionary<string, PhysicalFileInfo> physicalFiles,
        SyncTaskState taskState,
        string rootPath,
        IFileRepository fileRepository)
    {
        taskState.CurrentOperation = "清理旧记录";
        
        // 1. 使用原生 SQL 删除该用户的所有文件记录（绕过 EF Core 跟踪器）
        _logger.LogInformation("开始删除用户 {UserId} 的所有文件记录", taskState.UserId);
        await fileRepository.DeleteAllByOwnerAsync(taskState.UserId);
        _logger.LogInformation("已删除用户 {UserId} 的所有文件记录", taskState.UserId);

        taskState.CurrentOperation = "创建新记录";

        // 2. 根据物理文件创建新记录
        var filesToAdd = new List<FileItem>();
        var addedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        foreach (var (relativePath, physicalFile) in physicalFiles)
        {
            taskState.ProcessedFiles++;
            var newFile = CreateFileItem(physicalFile, taskState.UserId, rootPath);
            
            // 确保路径唯一
            if (!addedPaths.Contains(newFile.Path))
            {
                filesToAdd.Add(newFile);
                addedPaths.Add(newFile.Path);
                taskState.AddedFiles++;
            }
            else
            {
                _logger.LogWarning("跳过重复路径: {Path}", newFile.Path);
            }
        }

        _logger.LogInformation("准备添加 {Count} 个新文件记录", filesToAdd.Count);

        // 3. 执行数据库操作
        taskState.CurrentOperation = "写入数据库";

        if (filesToAdd.Count > 0)
        {
            // 按路径深度排序，确保父目录先创建
            var sortedFiles = filesToAdd.OrderBy(f => f.Path.Count(c => c == '/')).ToList();
            
            // 为每个文件设置正确的 ParentId（在新创建的文件列表中查找）
            SetParentIdsForNewFiles(sortedFiles);
            
            // 批量创建
            await fileRepository.CreateManyAsync(sortedFiles);
            _logger.LogInformation("添加了 {Count} 个新文件记录", sortedFiles.Count);
        }
        
        taskState.RemovedFiles = filesToAdd.Count > 0 ? filesToAdd.Count : 0;
    }

    /// <summary>
    /// 为新创建的文件设置 ParentId（仅在新文件列表中查找）
    /// </summary>
    private void SetParentIdsForNewFiles(List<FileItem> files)
    {
        // 创建路径到文件的映射
        var pathToFile = files.ToDictionary(f => f.Path, f => f, StringComparer.OrdinalIgnoreCase);
        
        foreach (var file in files)
        {
            var parentPath = GetParentPath(file.Path);
            if (string.IsNullOrEmpty(parentPath))
            {
                file.ParentId = null; // 根目录
            }
            else if (pathToFile.TryGetValue(parentPath, out var parentFile))
            {
                file.ParentId = parentFile.Id;
            }
            else
            {
                file.ParentId = null; // 父目录不在列表中，设为根目录
            }
        }
    }
    

    /// <summary>
    /// 设置文件的 ParentId
    /// </summary>
    private async Task SetParentIdsAsync(List<FileItem> files, string userId, IFileRepository fileRepository)
    {
        // 创建路径到文件的映射
        var pathToFile = files.ToDictionary(f => f.Path, f => f, StringComparer.OrdinalIgnoreCase);
        
        foreach (var file in files)
        {
            var parentPath = GetParentPath(file.Path);
            if (string.IsNullOrEmpty(parentPath))
            {
                file.ParentId = null; // 根目录
            }
            else if (pathToFile.TryGetValue(parentPath, out var parentFile))
            {
                file.ParentId = parentFile.Id;
            }
            else
            {
                // 父目录可能已存在于数据库中
                var existingParent = await fileRepository.GetByPathAsync(parentPath, userId);
                file.ParentId = existingParent?.Id;
            }
        }
    }

    /// <summary>
    /// 检查文件是否需要更新
    /// </summary>
    private static bool NeedsUpdate(PhysicalFileInfo physicalFile, FileItem dbFile)
    {
        // 检查大小是否变化
        if (!physicalFile.IsDirectory && physicalFile.Size != dbFile.Size)
        {
            return true;
        }

        // 检查修改时间是否变化（允许 1 秒误差）
        var timeDiff = Math.Abs((physicalFile.LastModified - dbFile.UpdatedAt).TotalSeconds);
        if (timeDiff > 1)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// 创建文件实体
    /// </summary>
    private FileItem CreateFileItem(PhysicalFileInfo physicalFile, string userId, string userRootPath)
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
        var user = await _authService.GetCurrentUserAsync();
        if (user == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }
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
    public List<string> Errors { get; set; } = new();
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
