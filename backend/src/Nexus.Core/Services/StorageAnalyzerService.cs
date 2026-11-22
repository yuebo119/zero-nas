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
    ILogger<StorageAnalyzerService> logger,
    ISettingsService? settingsService = null) : IStorageAnalyzerService
{
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IStorageProvider _storageProvider = storageProvider;
    private readonly ILogger<StorageAnalyzerService> _logger = logger;
    private readonly ISettingsService? _settingsService = settingsService;

    /// <summary>配置的全局存储根（未配置时回退默认 StorageRoot）</summary>
    private async Task<string> GetConfiguredRootAsync()
    {
        if (_settingsService == null)
        {
            return PathHelper.StorageRoot;
        }

        var config = await _settingsService.GetRootDirectoryAsync();
        return string.IsNullOrWhiteSpace(config.Path) ? PathHelper.StorageRoot : config.Path;
    }

    /// <summary>用户物理根（配置根 / users / {userId}）</summary>
    private async Task<string> GetUserRootAsync(string userId) =>
        PathHelper.ResolveUserRoot(await GetConfiguredRootAsync(), userId);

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
        string? userId = null,
        CancellationToken ct = default)
    {
        _logger.LogDebug("扫描大文件，最小大小: {MinSize} bytes, 限制: {Limit}", minSize, limit);

        var files = await _fileRepository.GetLargeFilesAsync(minSize, limit, userId);
        ct.ThrowIfCancellationRequested();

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
    public async Task<DuplicatesResponse> GetDuplicateFilesAsync(string? userId = null, CancellationToken ct = default)
    {
        _logger.LogDebug("开始检测重复文件");

        ct.ThrowIfCancellationRequested();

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
                // 哈希计算是这一路径上最贵的操作（每个候选文件读全量内容），
                // 客户端断开后应立即停止，而不是把整批文件的哈希算完。
                ct.ThrowIfCancellationRequested();

                try
                {
                    var hash = await ComputeFileHashAsync(file.PhysicalPath, ct);
                    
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

    public async Task<TempFilesResponse> GetTempFilesAsync(string? userId = null, CancellationToken ct = default)
    {
        _logger.LogDebug("扫描临时文件: UserId={UserId}", userId);

        var tempFiles = new List<TempFileInfo>();
        var budget = new TempScanBudget();

        // 普通用户只扫描自己的存储根；管理员（userId == null）才看全局与系统临时目录。
        var storageRoot = string.IsNullOrEmpty(userId)
            ? await GetConfiguredRootAsync()
            : await GetUserRootAsync(userId);

        if (Directory.Exists(storageRoot))
        {
            await ScanTempFilesRecursiveAsync(storageRoot, tempFiles, budget: budget, ct: ct);
        }

        if (string.IsNullOrEmpty(userId))
        {
            // 扫描系统临时目录。
            // 实测（2026-10-21，本机 %TEMP%）：顶层 4.1 万文件 / 9.7 千目录，深度 2 全量扫
            // 需要 4.7 秒且返回 229 KB，是存储页首屏卡顿的唯一来源。
            // 只扫顶层并用预算封顶：系统临时目录里嵌套很深的文件对「清理」价值极低，
            // 但扫描与传输成本极高。预算耗尽时返回已扫描部分并标记 Truncated。
            var systemTempPath = Path.GetTempPath();
            if (Directory.Exists(systemTempPath))
            {
                try
                {
                    await ScanTempFilesRecursiveAsync(systemTempPath, tempFiles, maxDepth: 0, budget: budget, ct: ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "扫描系统临时目录失败");
                }
            }
        }

        // 按大小降序：清理场景下用户只关心「能腾出多少空间」，
        // 保留最大的若干项比保留扫描顺序更符合意图。
        // 同时限制返回条数，避免 200 KB 级别的响应拖慢首屏渲染。
        var ordered = tempFiles.OrderByDescending(f => f.Size).ToList();
        var returned = ordered.Count > TempScanBudget.MaxReturned
            ? ordered.Take(TempScanBudget.MaxReturned).ToList()
            : ordered;

        var truncated = budget.Exhausted || returned.Count < ordered.Count;
        var totalSize = ordered.Sum(f => f.Size);

        _logger.LogInformation(
            "临时文件扫描完成：命中 {Total} 项，返回 {Returned} 项，总大小 {TotalSize} bytes，截断 {Truncated}",
            ordered.Count, returned.Count, totalSize, truncated);

        return new TempFilesResponse([.. returned], returned.Count, totalSize, truncated);
    }

    /// <summary>
    /// 临时文件扫描预算：限制条目数与耗时，避免系统临时目录把接口拖到数秒。
    /// </summary>
    private sealed class TempScanBudget
    {
        /// <summary>扫描阶段最多收集的条目数（超过即停止扫描）。</summary>
        public const int MaxEntries = 1200;

        /// <summary>最终返回给前端的条目数上限（按大小降序取前 N）。</summary>
        public const int MaxReturned = 300;

        /// <summary>扫描总耗时上限。</summary>
        public static readonly TimeSpan MaxDuration = TimeSpan.FromMilliseconds(900);

        private readonly long _startTicks = Environment.TickCount64;

        /// <summary>预算是否已耗尽（触发截断）。</summary>
        public bool Exhausted { get; private set; }

        /// <summary>剩余预算是否还够继续扫描。</summary>
        public bool CanContinue(int currentCount)
        {
            if (Exhausted) return false;

            if (currentCount >= MaxEntries ||
                Environment.TickCount64 - _startTicks >= MaxDuration.TotalMilliseconds)
            {
                Exhausted = true;
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// 执行清理操作
    /// </summary>
    public async Task<CleanupResponse> CleanupAsync(CleanupRequest request, string userId, CancellationToken ct = default)
    {
        _logger.LogInformation("用户 {UserId} 开始执行清理操作", userId);

        var details = new List<CleanupDetail>();
        var errors = new List<string>();
        var totalCleanedFiles = 0;
        var totalFreedSpace = 0L;

        // 清理是破坏性操作：一旦客户端断开就停止，避免用户在页面上点了取消
        // 而服务端还在继续删文件。
        ct.ThrowIfCancellationRequested();

        // 清理重复文件
        if (request.CleanDuplicates && request.DuplicateFileIds?.Length > 0)
        {
            var (cleanedCount, freedSpace, cleanErrors) = await CleanupDuplicateFilesAsync(request.DuplicateFileIds, userId, ct);
            totalCleanedFiles += cleanedCount;
            totalFreedSpace += freedSpace;
            errors.AddRange(cleanErrors);
            details.Add(new CleanupDetail("duplicate", cleanedCount, freedSpace));
        }

        // 清理临时文件
        if (request.CleanTempFiles && request.TempFilePaths?.Length > 0)
        {
            var (cleanedCount, freedSpace, cleanErrors) = await CleanupTempFilesAsync(request.TempFilePaths, userId, ct);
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
    public async Task<string> ComputeFileHashAsync(string filePath, CancellationToken ct = default)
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

        var hashBytes = await SHA256.HashDataAsync(stream, ct);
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
    /// <param name="budget">扫描预算；为 null 时不限制（仅测试/内部调用）</param>
    private async Task ScanTempFilesRecursiveAsync(
        string directory,
        List<TempFileInfo> tempFiles,
        int currentDepth = 0,
        int maxDepth = 10,
        TempScanBudget? budget = null,
        CancellationToken ct = default)
    {
        // 目录枚举本身是同步阻塞 IO，递归扫描期间每层检查一次取消
        ct.ThrowIfCancellationRequested();

        if (currentDepth > maxDepth)
        {
            return;
        }

        if (budget is not null && !budget.CanContinue(tempFiles.Count))
        {
            return;
        }

        try
        {
            // 检查目录名是否是临时目录
            var dirName = Path.GetFileName(directory);
            var isInTempDir = TempDirectories.Contains(dirName);

            // 扫描文件：用 EnumerateFileSystemInfos 一次取回元数据，
            // 避免 new FileInfo(path) 对每个文件重复 stat。
            foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
            {
                if (budget is not null && !budget.CanContinue(tempFiles.Count))
                {
                    return;
                }

                ct.ThrowIfCancellationRequested();

                if (entry is DirectoryInfo)
                {
                    continue;
                }

                try
                {
                    var fileName = entry.Name;
                    var extension = entry.Extension;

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
                            entry.FullName,
                            entry is FileInfo fi ? fi.Length : 0,
                            fileType,
                            entry.LastWriteTimeUtc
                        ));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "无法访问文件: {Path}", entry.FullName);
                }
            }

            // 递归扫描子目录
            foreach (var subDir in new DirectoryInfo(directory).EnumerateDirectories())
            {
                if (budget is not null && !budget.CanContinue(tempFiles.Count))
                {
                    return;
                }

                await ScanTempFilesRecursiveAsync(subDir.FullName, tempFiles, currentDepth + 1, maxDepth, budget, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // 客户端断开导致的取消必须向上抛，不能被下面的兜底 catch 当成扫描错误吞掉
            throw;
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
    private async Task<(int CleanedCount, long FreedSpace, List<string> Errors)> CleanupDuplicateFilesAsync(
        string[] fileIds, string userId, CancellationToken ct = default)
    {
        var cleanedCount = 0;
        var freedSpace = 0L;
        var errors = new List<string>();
        var userRoot = await GetUserRootAsync(userId);

        // 一次批量取数（原逐個 GetByIdAsync 是 N+1）
        var files = await _fileRepository.GetByIdsAsync(fileIds);
        var fileMap = files.ToDictionary(f => f.Id, StringComparer.Ordinal);

        foreach (var fileId in fileIds)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                if (!fileMap.TryGetValue(fileId, out var file))
                {
                    errors.Add($"文件不存在: {fileId}");
                    continue;
                }

                // 归属校验：清理只能删自己的文件。ID 可来自分享信息等外部输入，
                // 仅按 ID 删除等于任意用户删除任意文件。
                if (!string.Equals(file.OwnerId, userId, StringComparison.Ordinal))
                {
                    errors.Add($"无权清理该文件: {fileId}");
                    continue;
                }

                // 路径复核：DB 中的 PhysicalPath 不可全信（同步/媒体等链路可写入任意路径）。
                if (!PathHelper.IsWithinRoot(file.PhysicalPath, userRoot))
                {
                    errors.Add($"文件路径超出用户存储根: {fileId}");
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
    private async Task<(int CleanedCount, long FreedSpace, List<string> Errors)> CleanupTempFilesAsync(
        string[] filePaths, string userId, CancellationToken ct = default)
    {
        var cleanedCount = 0;
        var freedSpace = 0L;
        var errors = new List<string>();
        var userRoot = await GetUserRootAsync(userId);

        foreach (var filePath in filePaths)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    continue;
                }

                // 客户端传入的是绝对路径：先规范化再做根包含校验，
                // 否则一个任意字符串就能删到数据库/配置目录。
                var fullPath = Path.GetFullPath(filePath);
                if (!PathHelper.IsWithinRoot(fullPath, userRoot))
                {
                    errors.Add($"路径超出用户存储根: {filePath}");
                    continue;
                }

                if (!File.Exists(fullPath))
                {
                    continue;
                }

                // 只删“没有活跃文件记录”的残留：客户端传的是绝对路径，此前不查记录，
                // 用户可以把它指向自己某个有记录的文件，换来绕过回收站的永久删除。
                if (await _fileRepository.ExistsByPhysicalPathAsync(fullPath, userId, ct))
                {
                    errors.Add($"该路径存在活跃文件记录，已跳过（请走文件删除流程）: {filePath}");
                    continue;
                }

                var fileInfo = new FileInfo(fullPath);
                var fileSize = fileInfo.Length;

                File.Delete(fullPath);

                cleanedCount++;
                freedSpace += fileSize;

                _logger.LogDebug("已删除临时文件: {Path}", fullPath);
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
        var thumbnailCachePath = Path.Combine(await GetConfiguredRootAsync(), ".thumbnails");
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
