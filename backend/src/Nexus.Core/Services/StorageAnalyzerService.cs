using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 存储分析服务实现
/// 提供磁盘健康检测、大文件扫描、重复文件检测、临时文件识别和清理功能
/// </summary>
public class StorageAnalyzerService(
    IFileRepository fileRepository,
    IStorageProvider storageProvider,
    ILogger<StorageAnalyzerService> logger) : IStorageAnalyzerService
{
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IStorageProvider _storageProvider = storageProvider;
    private readonly ILogger<StorageAnalyzerService> _logger = logger;

    // 用于计算磁盘读写速度
    private static long _lastDiskReadBytes;
    private static long _lastDiskWriteBytes;
    private static DateTime _lastDiskCheck = DateTime.MinValue;

    // 临时文件扩展名
    private static readonly HashSet<string> TempExtensions =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".tmp", ".temp", ".bak", ".old", ".swp", ".swo",
        ".log", ".cache", ".thumbs", ".ds_store"
    ];

    // 临时文件目录名
    private static readonly HashSet<string> TempDirectories =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "temp", "tmp", "cache", ".cache", "thumbs", ".thumbs",
        "logs", ".logs", "__pycache__", "node_modules", ".git"
    ];

    // 缓冲区大小（用于哈希计算）
    private const int HashBufferSize = 1024 * 1024; // 1MB

    /// <summary>
    /// 获取存储状态
    /// </summary>
    public async Task<StorageStatusResponse> GetStorageStatusAsync()
    {
        _logger.LogDebug("获取存储状态");

        var disks = await GetDiskStatusInfoAsync();
        var (readSpeed, writeSpeed) = GetDiskIoSpeed();

        // 计算总体统计
        long totalCapacity = 0;
        long usedSpace = 0;
        long availableSpace = 0;
        var healthStatuses = new List<string>();

        foreach (var disk in disks)
        {
            totalCapacity += disk.TotalCapacity;
            usedSpace += disk.UsedSpace;
            availableSpace += disk.AvailableSpace;
            healthStatuses.Add(disk.HealthStatus);
        }

        var usagePercent = totalCapacity > 0
            ? Math.Round((double)usedSpace / totalCapacity * 100, 2)
            : 0;

        // 确定整体健康状态
        var overallHealth = DetermineOverallHealth(healthStatuses, usagePercent);

        return new StorageStatusResponse(
            disks,
            totalCapacity,
            usedSpace,
            availableSpace,
            usagePercent,
            overallHealth,
            readSpeed,
            writeSpeed
        );
    }

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    public async Task<LargeFilesResponse> GetLargeFilesAsync(
        long minSize = 100 * 1024 * 1024,
        int limit = 50,
        string? userId = null)
    {
        _logger.LogDebug("扫描大文件，最小大小: {MinSize} bytes, 限制: {Limit}", minSize, limit);

        var files = await _fileRepository.GetLargeFilesAsync(minSize, limit, userId);

        var largeFiles = files.Select(f => new LargeFileInfo(
            f.Id,
            f.Name,
            f.Path,
            f.Size,
            f.MimeType ?? "application/octet-stream",
            f.UpdatedAt,
            f.Owner?.Username ?? "未知"
        )).ToArray();

        var totalSize = largeFiles.Sum(f => f.Size);

        _logger.LogInformation("找到 {Count} 个大文件，总大小: {TotalSize} bytes", largeFiles.Length, totalSize);

        return new LargeFilesResponse(largeFiles, largeFiles.Length, totalSize);
    }

    /// <summary>
    /// 检测重复文件
    /// </summary>
    public async Task<DuplicatesResponse> GetDuplicateFilesAsync(string? userId = null)
    {
        _logger.LogDebug("开始检测重复文件");

        // 获取所有文件（按大小分组，只检查大小相同的文件）
        var files = await _fileRepository.GetAllFilesForDuplicateCheckAsync(userId);

        // 按大小分组
        var sizeGroups = files
            .Where(f => !f.IsDirectory && f.Size > 0)
            .GroupBy(f => f.Size)
            .Where(g => g.Count() > 1) // 只保留有多个文件的组
            .ToList();

        var duplicateGroups = new List<DuplicateFileGroup>();

        foreach (var sizeGroup in sizeGroups)
        {
            // 计算每个文件的哈希值
            var hashGroups = new Dictionary<string, List<(string Id, string Name, string Path, DateTime UpdatedAt, string OwnerName)>>();

            foreach (var file in sizeGroup)
            {
                try
                {
                    var hash = await ComputeFileHashAsync(file.PhysicalPath);
                    
                    if (!hashGroups.ContainsKey(hash))
                    {
                        hashGroups[hash] = [];
                    }
                    
                    hashGroups[hash].Add((
                        file.Id,
                        file.Name,
                        file.Path,
                        file.UpdatedAt,
                        file.Owner?.Username ?? "未知"
                    ));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "计算文件哈希失败: {Path}", file.PhysicalPath);
                }
            }

            // 找出真正的重复文件（哈希相同的文件）
            foreach (var (hash, fileList) in hashGroups)
            {
                if (fileList.Count > 1)
                {
                    var duplicateFiles = fileList.Select(f => new DuplicateFileInfo(
                        f.Id,
                        f.Name,
                        f.Path,
                        f.UpdatedAt,
                        f.OwnerName
                    )).ToArray();

                    var fileSize = sizeGroup.Key;
                    var savableSpace = fileSize * (fileList.Count - 1);

                    duplicateGroups.Add(new DuplicateFileGroup(
                        hash,
                        fileSize,
                        duplicateFiles,
                        savableSpace
                    ));
                }
            }
        }

        var totalDuplicates = duplicateGroups.Sum(g => g.Files.Length);
        var totalSavableSpace = duplicateGroups.Sum(g => g.SavableSpace);

        _logger.LogInformation(
            "检测到 {GroupCount} 组重复文件，共 {TotalDuplicates} 个文件，可节省 {SavableSpace} bytes",
            duplicateGroups.Count, totalDuplicates, totalSavableSpace);

        return new DuplicatesResponse(
            [.. duplicateGroups],
            duplicateGroups.Count,
            totalDuplicates,
            totalSavableSpace
        );
    }

    /// <summary>
    /// 获取临时文件列表
    /// </summary>
    /// <summary>
    /// 存储冷热分布报告（聚合下沉到仓储的 SQL，避免全量加载文件行）
    /// Hot: 30 天内访问；Warm: 30-90 天；Cold: 90 天以上。
    /// 访问时间取 COALESCE(LastAccessAt, CreatedAt)：从未访问的文件按创建时间归桶
    /// </summary>
    public async Task<StorageTemperatureResponse> GetTemperatureReportAsync(string? userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return await _fileRepository.GetTemperatureAggregatesAsync(
            now.AddDays(-30), now.AddDays(-90), userId, ct);
    }

    public async Task<TempFilesResponse> GetTempFilesAsync()
    {
        _logger.LogDebug("扫描临时文件");

        var tempFiles = new List<TempFileInfo>();

        // 扫描存储根目录下的临时文件
        var storageRoot = PathHelper.StorageRoot;
        
        if (Directory.Exists(storageRoot))
        {
            await ScanTempFilesRecursiveAsync(storageRoot, tempFiles);
        }

        // 扫描系统临时目录
        var systemTempPath = Path.GetTempPath();
        if (Directory.Exists(systemTempPath))
        {
            try
            {
                await ScanTempFilesRecursiveAsync(systemTempPath, tempFiles, maxDepth: 2);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "扫描系统临时目录失败");
            }
        }

        var totalSize = tempFiles.Sum(f => f.Size);

        _logger.LogInformation("找到 {Count} 个临时文件，总大小: {TotalSize} bytes", tempFiles.Count, totalSize);

        return new TempFilesResponse([.. tempFiles], tempFiles.Count, totalSize);
    }

    /// <summary>
    /// 执行清理操作
    /// </summary>
    public async Task<CleanupResponse> CleanupAsync(CleanupRequest request, string userId)
    {
        _logger.LogInformation("用户 {UserId} 开始执行清理操作", userId);

        var details = new List<CleanupDetail>();
        var errors = new List<string>();
        var totalCleanedFiles = 0;
        var totalFreedSpace = 0L;

        // 清理重复文件
        if (request.CleanDuplicates && request.DuplicateFileIds?.Length > 0)
        {
            var (cleanedCount, freedSpace, cleanErrors) = await CleanupDuplicateFilesAsync(request.DuplicateFileIds);
            totalCleanedFiles += cleanedCount;
            totalFreedSpace += freedSpace;
            errors.AddRange(cleanErrors);
            details.Add(new CleanupDetail("duplicate", cleanedCount, freedSpace));
        }

        // 清理临时文件
        if (request.CleanTempFiles && request.TempFilePaths?.Length > 0)
        {
            var (cleanedCount, freedSpace, cleanErrors) = await CleanupTempFilesAsync(request.TempFilePaths);
            totalCleanedFiles += cleanedCount;
            totalFreedSpace += freedSpace;
            errors.AddRange(cleanErrors);
            details.Add(new CleanupDetail("temp", cleanedCount, freedSpace));
        }

        // 清理缓存文件
        if (request.CleanCacheFiles)
        {
            var (cleanedCount, freedSpace, cleanErrors) = await CleanupCacheFilesAsync();
            totalCleanedFiles += cleanedCount;
            totalFreedSpace += freedSpace;
            errors.AddRange(cleanErrors);
            details.Add(new CleanupDetail("cache", cleanedCount, freedSpace));
        }

        _logger.LogInformation(
            "清理完成: 清理 {CleanedCount} 个文件，释放 {FreedSpace} bytes",
            totalCleanedFiles, totalFreedSpace);

        return new CleanupResponse(
            errors.Count == 0,
            totalCleanedFiles,
            totalFreedSpace,
            [.. details],
            errors.Count > 0 ? [.. errors] : null
        );
    }

    /// <summary>
    /// 计算文件哈希值
    /// </summary>
    public async Task<string> ComputeFileHashAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("文件不存在", filePath);
        }

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            HashBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var hashBytes = await SHA256.HashDataAsync(stream);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    #region 私有方法

    /// <summary>
    /// 获取磁盘状态信息
    /// </summary>
    private async Task<DiskStatusInfo[]> GetDiskStatusInfoAsync()
    {
        var diskInfos = new List<DiskStatusInfo>();

        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .ToList();

            foreach (var drive in drives)
            {
                var usedSpace = drive.TotalSize - drive.AvailableFreeSpace;
                var usagePercent = drive.TotalSize > 0
                    ? Math.Round((double)usedSpace / drive.TotalSize * 100, 2)
                    : 0;

                // 根据使用率确定健康状态
                var healthStatus = usagePercent switch
                {
                    >= 95 => "Critical",
                    >= 85 => "Warning",
                    _ => "Healthy"
                };

                // 尝试获取磁盘温度和运行时间（需要 S.M.A.R.T. 支持）
                var (temperature, powerOnHours) = await GetSmartInfoAsync(drive.Name);

                diskInfos.Add(new DiskStatusInfo(
                    drive.Name,
                    GetDiskModel(drive.Name),
                    drive.TotalSize,
                    usedSpace,
                    drive.AvailableFreeSpace,
                    usagePercent,
                    drive.DriveFormat,
                    healthStatus,
                    temperature,
                    powerOnHours
                ));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取磁盘状态信息失败");
        }

        return [.. diskInfos];
    }

    /// <summary>
    /// 获取磁盘型号
    /// </summary>
    private string GetDiskModel(string driveName)
    {
        // 已知缺口：WMI 查询未实现（当前返回简化值）。driveName 是既定输入，
        // 实现 WMI 查询时需要，暂显式弃元保留签名
        _ = driveName;
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Windows 上可以通过 WMI 获取，这里简化处理
                return "本地磁盘";
            }
            else
            {
                // Linux 上可以通过 /sys/block 获取
                return "本地磁盘";
            }
        }
        catch
        {
            return "未知";
        }
    }

    /// <summary>
    /// 获取 S.M.A.R.T. 信息（温度和运行时间）
    /// </summary>
    private async Task<(int Temperature, long PowerOnHours)> GetSmartInfoAsync(string driveName)
    {
        // 已知缺口：SMART 查询未实现（当前返回零值）。driveName 是既定输入，
        // 实现 SMART 查询时需要，暂显式弃元保留签名
        _ = driveName;
        // S.M.A.R.T. 信息获取需要特殊权限和工具
        // 这里返回模拟值，实际实现需要使用 smartctl 或 WMI
        await Task.CompletedTask;
        
        // 返回 -1 表示无法获取
        return (-1, -1);
    }

    /// <summary>
    /// 获取磁盘 I/O 速度
    /// </summary>
    private (long ReadSpeed, long WriteSpeed) GetDiskIoSpeed()
    {
        try
        {
            var now = DateTime.UtcNow;
            var elapsed = (now - _lastDiskCheck).TotalSeconds;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return GetWindowsDiskIoSpeed();
            }
            else
            {
                return GetLinuxDiskIoSpeed(elapsed);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取磁盘 I/O 速度失败");
            return (0, 0);
        }
    }

    /// <summary>
    /// Windows 获取磁盘 I/O 速度
    /// </summary>
    private (long ReadSpeed, long WriteSpeed) GetWindowsDiskIoSpeed()
    {
        // 使用性能计数器获取磁盘 I/O
        // 简化实现，返回进程级别的 I/O
        
        // 注意：这些值是累计值，需要计算差值
        // 实际实现应该使用 PerformanceCounter
        return (0, 0);
    }

    /// <summary>
    /// Linux 获取磁盘 I/O 速度
    /// </summary>
    private (long ReadSpeed, long WriteSpeed) GetLinuxDiskIoSpeed(double elapsed)
    {
        try
        {
            // 读取 /proc/diskstats
            var diskstatsPath = "/proc/diskstats";
            if (!File.Exists(diskstatsPath))
            {
                return (0, 0);
            }

            long totalReadBytes = 0;
            long totalWriteBytes = 0;

            var lines = File.ReadAllLines(diskstatsPath);
            foreach (var line in lines)
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 14)
                {
                    // 第 6 列是读取扇区数，第 10 列是写入扇区数
                    // 每个扇区 512 字节
                    if (long.TryParse(parts[5], out var readSectors))
                    {
                        totalReadBytes += readSectors * 512;
                    }
                    if (long.TryParse(parts[9], out var writeSectors))
                    {
                        totalWriteBytes += writeSectors * 512;
                    }
                }
            }

            long readSpeed = 0;
            long writeSpeed = 0;

            if (elapsed > 0 && _lastDiskCheck != DateTime.MinValue)
            {
                readSpeed = (long)((totalReadBytes - _lastDiskReadBytes) / elapsed);
                writeSpeed = (long)((totalWriteBytes - _lastDiskWriteBytes) / elapsed);
            }

            _lastDiskReadBytes = totalReadBytes;
            _lastDiskWriteBytes = totalWriteBytes;
            _lastDiskCheck = DateTime.UtcNow;

            return (Math.Max(0, readSpeed), Math.Max(0, writeSpeed));
        }
        catch
        {
            return (0, 0);
        }
    }

    /// <summary>
    /// 确定整体健康状态
    /// </summary>
    private string DetermineOverallHealth(List<string> healthStatuses, double usagePercent)
    {
        if (healthStatuses.Contains("Critical") || usagePercent >= 95)
        {
            return "Critical";
        }
        if (healthStatuses.Contains("Warning") || usagePercent >= 85)
        {
            return "Warning";
        }
        return "Healthy";
    }

    /// <summary>
    /// 递归扫描临时文件
    /// </summary>
    private async Task ScanTempFilesRecursiveAsync(
        string directory,
        List<TempFileInfo> tempFiles,
        int currentDepth = 0,
        int maxDepth = 10)
    {
        if (currentDepth > maxDepth)
        {
            return;
        }

        try
        {
            // 检查目录名是否是临时目录
            var dirName = Path.GetFileName(directory);
            var isInTempDir = TempDirectories.Contains(dirName);

            // 扫描文件
            foreach (var filePath in Directory.EnumerateFiles(directory))
            {
                try
                {
                    var fileName = Path.GetFileName(filePath);
                    var extension = Path.GetExtension(filePath);
                    var fileInfo = new FileInfo(filePath);

                    // 判断是否是临时文件
                    string? fileType = null;

                    if (TempExtensions.Contains(extension))
                    {
                        fileType = extension.TrimStart('.').ToLowerInvariant() switch
                        {
                            "tmp" or "temp" or "bak" or "old" or "swp" or "swo" => "temp",
                            "log" => "log",
                            "cache" => "cache",
                            "thumbs" or "ds_store" => "thumbnail",
                            _ => "temp"
                        };
                    }
                    else if (isInTempDir)
                    {
                        fileType = "cache";
                    }
                    else if (fileName.StartsWith("~") || fileName.StartsWith("."))
                    {
                        fileType = "temp";
                    }

                    if (fileType != null)
                    {
                        tempFiles.Add(new TempFileInfo(
                            null,
                            fileName,
                            filePath,
                            fileInfo.Length,
                            fileType,
                            fileInfo.LastWriteTimeUtc
                        ));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "无法访问文件: {Path}", filePath);
                }
            }

            // 递归扫描子目录
            foreach (var subDir in Directory.EnumerateDirectories(directory))
            {
                await ScanTempFilesRecursiveAsync(subDir, tempFiles, currentDepth + 1, maxDepth);
            }
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogDebug("无权访问目录: {Directory}", directory);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "扫描目录失败: {Directory}", directory);
        }
    }

    /// <summary>
    /// 清理重复文件
    /// </summary>
    private async Task<(int CleanedCount, long FreedSpace, List<string> Errors)> CleanupDuplicateFilesAsync(string[] fileIds)
    {
        var cleanedCount = 0;
        var freedSpace = 0L;
        var errors = new List<string>();

        // 一次批量取数（原逐個 GetByIdAsync 是 N+1）
        var files = await _fileRepository.GetByIdsAsync(fileIds);
        var fileMap = files.ToDictionary(f => f.Id, StringComparer.Ordinal);

        foreach (var fileId in fileIds)
        {
            try
            {
                if (!fileMap.TryGetValue(fileId, out var file))
                {
                    errors.Add($"文件不存在: {fileId}");
                    continue;
                }

                var fileSize = file.Size;

                // 删除物理文件
                await _storageProvider.DeleteAsync(file.PhysicalPath);

                // 从数据库中删除记录（含子表层级联，与回收站彻底删同一语义）
                await _fileRepository.DeleteCascadeByFileIdsAsync([fileId]);
                await _fileRepository.DeleteAsync(fileId);

                cleanedCount++;
                freedSpace += fileSize;

                _logger.LogDebug("已删除重复文件: {Path}", file.Path);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除重复文件失败: {FileId}", fileId);
                errors.Add($"删除文件失败: {fileId} - {ex.Message}");
            }
        }

        return (cleanedCount, freedSpace, errors);
    }

    /// <summary>
    /// 清理临时文件
    /// </summary>
    private async Task<(int CleanedCount, long FreedSpace, List<string> Errors)> CleanupTempFilesAsync(string[] filePaths)
    {
        var cleanedCount = 0;
        var freedSpace = 0L;
        var errors = new List<string>();

        foreach (var filePath in filePaths)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    continue;
                }

                var fileInfo = new FileInfo(filePath);
                var fileSize = fileInfo.Length;

                File.Delete(filePath);

                cleanedCount++;
                freedSpace += fileSize;

                _logger.LogDebug("已删除临时文件: {Path}", filePath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除临时文件失败: {Path}", filePath);
                errors.Add($"删除文件失败: {filePath} - {ex.Message}");
            }
        }

        await Task.CompletedTask;
        return (cleanedCount, freedSpace, errors);
    }

    /// <summary>
    /// 清理缓存文件
    /// </summary>
    private async Task<(int CleanedCount, long FreedSpace, List<string> Errors)> CleanupCacheFilesAsync()
    {
        var cleanedCount = 0;
        var freedSpace = 0L;
        var errors = new List<string>();

        // 清理缩略图缓存
        var thumbnailCachePath = Path.Combine(PathHelper.StorageRoot, ".thumbnails");
        if (Directory.Exists(thumbnailCachePath))
        {
            try
            {
                var dirInfo = new DirectoryInfo(thumbnailCachePath);
                foreach (var file in dirInfo.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    try
                    {
                        freedSpace += file.Length;
                        file.Delete();
                        cleanedCount++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"删除缓存文件失败: {file.FullName} - {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "清理缩略图缓存失败");
                errors.Add($"清理缩略图缓存失败: {ex.Message}");
            }
        }

        await Task.CompletedTask;
        return (cleanedCount, freedSpace, errors);
    }

    #endregion
}
