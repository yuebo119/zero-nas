using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 系统服务实现
/// 提供系统状态和统计信息
/// </summary>
public class SystemService(
    IFileRepository fileRepository,
    IUserRepository userRepository,
    ILogger<SystemService> logger,
    Func<Task<bool>>? checkDatabaseConnection = null,
    Func<bool>? checkAiServiceStatus = null) : ISystemService
{
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ILogger<SystemService> _logger = logger;
    private readonly Func<Task<bool>> _checkDatabaseConnection = checkDatabaseConnection ?? (() => Task.FromResult(true));
    private readonly Func<bool> _checkAiServiceStatus = checkAiServiceStatus ?? (() => false);
    
    // 系统版本（从程序集获取）
    private static readonly string SystemVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "1.0.0";
    
    // 资源告警阈值
    private const double CpuWarningThreshold = 80.0;
    private const double MemoryWarningThreshold = 85.0;
    private const double DiskWarningThreshold = 90.0;
    
    // 用于计算网络速度
    private static long _lastBytesSent;
    private static long _lastBytesReceived;
    private static DateTime _lastNetworkCheck = DateTime.MinValue;

    /// <summary>
    /// 获取系统状态
    /// </summary>
    public async Task<SystemStatusResponse> GetSystemStatusAsync()
    {
        _logger.LogDebug("获取系统状态");

        // 并行获取各项系统资源数据
        var cpuTask = GetCpuInfoAsync();
        var componentsTask = GetSystemComponentsAsync();
        
        var memory = GetMemoryInfo();
        var disk = GetPrimaryDiskInfo();
        var network = GetNetworkInfo();
        var uptime = GetUptime();
        var osInfo = GetOsInfo();

        var cpuInfo = await cpuTask;
        var components = await componentsTask;

        // 构建系统资源对象
        var resources = new SystemResources(
            cpuInfo,
            memory,
            disk,
            network
        );

        // 计算整体健康状态
        var status = DetermineOverallStatus(cpuInfo, memory, disk, components);

        return new SystemStatusResponse(
            SystemVersion,
            uptime,
            status,
            components,
            resources,
            osInfo
        );
    }

    /// <summary>
    /// 确定整体健康状态
    /// </summary>
    private string DetermineOverallStatus(CpuInfo cpu, MemoryInfo memory, DiskInfo disk, SystemComponents components)
    {
        // 如果任何组件断开连接，返回 error
        if (components.Database == "disconnected" || components.Storage == "unavailable")
        {
            return "error";
        }

        // 如果资源使用超过阈值，返回 warning
        if (cpu.UsagePercent >= CpuWarningThreshold ||
            memory.UsagePercent >= MemoryWarningThreshold ||
            disk.UsagePercent >= DiskWarningThreshold)
        {
            return "warning";
        }

        return "healthy";
    }

    /// <summary>
    /// 获取系统组件状态
    /// </summary>
    private async Task<SystemComponents> GetSystemComponentsAsync()
    {
        // 检查数据库连接状态
        var databaseStatus = await CheckDatabaseConnectionAsync();
        
        // 检查存储状态
        var storageStatus = CheckStorageAvailability();
        
        // 检查 AI 服务状态
        var aiServiceStatus = CheckAiServiceStatus();

        return new SystemComponents(databaseStatus, storageStatus, aiServiceStatus);
    }

    /// <summary>
    /// 检查数据库连接状态
    /// </summary>
    private async Task<string> CheckDatabaseConnectionAsync()
    {
        try
        {
            var canConnect = await _checkDatabaseConnection();
            return canConnect ? "connected" : "disconnected";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "数据库连接检查失败");
            return "disconnected";
        }
    }

    /// <summary>
    /// 检查存储可用性
    /// </summary>
    private string CheckStorageAvailability()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .ToList();

            return drives.Count > 0 ? "available" : "unavailable";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "存储状态检查失败");
            return "unavailable";
        }
    }

    /// <summary>
    /// 检查 AI 服务状态
    /// </summary>
    private string CheckAiServiceStatus()
    {
        try
        {
            return _checkAiServiceStatus() ? "running" : "stopped";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI 服务状态检查失败");
            return "stopped";
        }
    }

    /// <summary>
    /// 获取系统统计信息
    /// </summary>
    public async Task<SystemStatsResponse> GetSystemStatsAsync()
    {
        _logger.LogDebug("获取系统统计信息");

        var userStats = await GetUserStatsAsync();
        var fileStats = await GetFileStatsAsync();
        var storageStats = await GetStorageStatsAsync();
        var recentActivities = await GetRecentActivitiesAsync(10);

        return new SystemStatsResponse(
            userStats,
            fileStats,
            storageStats,
            recentActivities
        );
    }

    #region 系统状态获取

    /// <summary>
    /// 获取 CPU 信息
    /// </summary>
    private async Task<CpuInfo> GetCpuInfoAsync()
    {
        try
        {
            var usagePercent = await GetCpuUsageAsync();
            var coreCount = Environment.ProcessorCount;
            var model = GetCpuModel();

            return new CpuInfo(usagePercent, coreCount, model);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取 CPU 信息失败");
            return new CpuInfo(0, Environment.ProcessorCount, "Unknown");
        }
    }

    /// <summary>
    /// 获取 CPU 型号
    /// </summary>
    private string GetCpuModel()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Windows: 从环境变量获取
                return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unknown CPU";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                // Linux: 从 /proc/cpuinfo 读取
                var cpuInfoPath = "/proc/cpuinfo";
                if (File.Exists(cpuInfoPath))
                {
                    var lines = File.ReadAllLines(cpuInfoPath);
                    var modelLine = lines.FirstOrDefault(l => l.StartsWith("model name"));
                    if (modelLine != null)
                    {
                        var parts = modelLine.Split(':');
                        if (parts.Length > 1)
                        {
                            return parts[1].Trim();
                        }
                    }
                }
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                // macOS: 使用 sysctl
                return "Apple Silicon / Intel";
            }
            
            return $"{RuntimeInformation.ProcessArchitecture} CPU";
        }
        catch
        {
            return "Unknown CPU";
        }
    }

    /// <summary>
    /// 获取 CPU 使用率
    /// </summary>
    private async Task<double> GetCpuUsageAsync()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return await GetWindowsCpuUsageAsync();
            }
            else
            {
                return await GetLinuxCpuUsageAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取 CPU 使用率失败");
            return 0;
        }
    }

    private async Task<double> GetWindowsCpuUsageAsync()
    {
        var startTime = DateTime.UtcNow;
        var startCpuUsage = Process.GetCurrentProcess().TotalProcessorTime;
        
        await Task.Delay(100);
        
        var endTime = DateTime.UtcNow;
        var endCpuUsage = Process.GetCurrentProcess().TotalProcessorTime;
        
        var cpuUsedMs = (endCpuUsage - startCpuUsage).TotalMilliseconds;
        var totalMsPassed = (endTime - startTime).TotalMilliseconds;
        var cpuUsageTotal = cpuUsedMs / (Environment.ProcessorCount * totalMsPassed);
        
        return Math.Round(cpuUsageTotal * 100, 2);
    }

    private async Task<double> GetLinuxCpuUsageAsync()
    {
        // 简化实现，返回进程 CPU 使用率
        return await GetWindowsCpuUsageAsync();
    }

    /// <summary>
    /// 获取内存信息
    /// </summary>
    private MemoryInfo GetMemoryInfo()
    {
        try
        {
            var gcMemory = GC.GetGCMemoryInfo();
            var totalMemory = gcMemory.TotalAvailableMemoryBytes;
            var usedMemory = Process.GetCurrentProcess().WorkingSet64;
            var availableMemory = totalMemory - usedMemory;
            var usagePercent = totalMemory > 0 ? (double)usedMemory / totalMemory * 100 : 0;

            return new MemoryInfo(
                totalMemory,
                usedMemory,
                availableMemory,
                Math.Round(usagePercent, 2)
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取内存信息失败");
            return new MemoryInfo(0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 获取主磁盘信息（用于系统状态响应）
    /// </summary>
    private DiskInfo GetPrimaryDiskInfo()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .ToList();

            if (drives.Count == 0)
            {
                return new DiskInfo("N/A", 0, 0, 0, 0, "Unknown");
            }

            // 使用第一个固定磁盘作为主存储
            var mainDrive = drives[0];
            var usedSpace = mainDrive.TotalSize - mainDrive.AvailableFreeSpace;
            var usagePercent = mainDrive.TotalSize > 0
                ? Math.Round((double)usedSpace / mainDrive.TotalSize * 100, 2)
                : 0;

            return new DiskInfo(
                mainDrive.Name,
                mainDrive.TotalSize,
                usedSpace,
                mainDrive.AvailableFreeSpace,
                usagePercent,
                mainDrive.DriveFormat
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取主磁盘信息失败");
            return new DiskInfo("N/A", 0, 0, 0, 0, "Unknown");
        }
    }

    /// <summary>
    /// 获取所有磁盘信息
    /// </summary>
    private DiskInfo[] GetAllDiskInfo()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .Select(d => new DiskInfo(
                    d.Name,
                    d.TotalSize,
                    d.TotalSize - d.AvailableFreeSpace,
                    d.AvailableFreeSpace,
                    d.TotalSize > 0 
                        ? Math.Round((double)(d.TotalSize - d.AvailableFreeSpace) / d.TotalSize * 100, 2) 
                        : 0,
                    d.DriveFormat
                ))
                .ToArray();

            return drives;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取磁盘信息失败");
            return [];
        }
    }

    /// <summary>
    /// 获取网络信息
    /// </summary>
    private NetworkInfo GetNetworkInfo()
    {
        try
        {
            var interfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
                .ToList();

            long totalBytesSent = 0;
            long totalBytesReceived = 0;

            foreach (var ni in interfaces)
            {
                var stats = ni.GetIPv4Statistics();
                totalBytesSent += stats.BytesSent;
                totalBytesReceived += stats.BytesReceived;
            }

            // 计算速度
            var now = DateTime.UtcNow;
            var elapsed = (now - _lastNetworkCheck).TotalSeconds;
            
            long uploadSpeed = 0;
            long downloadSpeed = 0;

            if (elapsed > 0 && _lastNetworkCheck != DateTime.MinValue)
            {
                uploadSpeed = (long)((totalBytesSent - _lastBytesSent) / elapsed);
                downloadSpeed = (long)((totalBytesReceived - _lastBytesReceived) / elapsed);
            }

            _lastBytesSent = totalBytesSent;
            _lastBytesReceived = totalBytesReceived;
            _lastNetworkCheck = now;

            return new NetworkInfo(
                totalBytesSent,
                totalBytesReceived,
                Math.Max(0, uploadSpeed),
                Math.Max(0, downloadSpeed)
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取网络信息失败");
            return new NetworkInfo(0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 获取系统运行时间
    /// </summary>
    private long GetUptime()
    {
        try
        {
            return (long)TimeSpan.FromMilliseconds(Environment.TickCount64).TotalSeconds;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// 获取操作系统信息
    /// </summary>
    private string GetOsInfo()
    {
        return $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})";
    }

    #endregion

    #region 统计信息获取

    /// <summary>
    /// 获取用户统计
    /// </summary>
    private async Task<UserStats> GetUserStatsAsync()
    {
        try
        {
            var totalUsers = await _userRepository.CountAsync();
            var activeUsers = await _userRepository.CountActiveAsync(TimeSpan.FromHours(24));
            var adminUsers = await _userRepository.CountByRoleAsync("admin");

            return new UserStats(totalUsers, activeUsers, adminUsers);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取用户统计失败");
            return new UserStats(0, 0, 0);
        }
    }

    /// <summary>
    /// 获取文件统计
    /// </summary>
    private async Task<FileStats> GetFileStatsAsync()
    {
        try
        {
            var stats = await _fileRepository.GetFileStatsAsync();
            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取文件统计失败");
            return new FileStats(0, 0, 0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 获取存储统计
    /// </summary>
    private async Task<StorageStats> GetStorageStatsAsync()
    {
        try
        {
            // 获取主存储磁盘信息
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .ToList();

            if (drives.Count == 0)
            {
                return new StorageStats(0, 0, 0, 0);
            }

            // 使用第一个固定磁盘作为主存储
            var mainDrive = drives[0];
            var totalSpace = mainDrive.TotalSize;
            var availableSpace = mainDrive.AvailableFreeSpace;
            var usedSpace = totalSpace - availableSpace;
            var usagePercent = totalSpace > 0 
                ? Math.Round((double)usedSpace / totalSpace * 100, 2) 
                : 0;

            return new StorageStats(totalSpace, usedSpace, availableSpace, usagePercent);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取存储统计失败");
            return new StorageStats(0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 获取最近活动
    /// </summary>
    public async Task<RecentActivity[]> GetRecentActivitiesAsync(int limit = 10)
    {
        try
        {
            // 获取最近的文件操作
            var recentFiles = await _fileRepository.GetRecentFilesAsync(limit);

            // 一次批量取所有者用户名，避免逐个查询（也避免把「用户」硬编码进数据）
            var ownerIds = recentFiles
                .Select(f => f.OwnerId)
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct();
            var owners = await _userRepository.GetByIdsAsync(ownerIds);
            var ownerNames = owners.ToDictionary(u => u.Id, u => u.Username, StringComparer.Ordinal);

            return [.. recentFiles.Select(f => new RecentActivity(
                f.Id,
                f.IsDirectory ? "folder_created" : "file_uploaded",
                f.IsDirectory ? $"创建文件夹 {f.Name}" : $"上传文件 {f.Name}",
                ownerNames.GetValueOrDefault(f.OwnerId, ""),
                f.CreatedAt,
                f.Name
            ))];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取最近活动失败");
            return [];
        }
    }

    /// <summary>
    /// 获取存储分布信息
    /// </summary>
    public async Task<StorageDistributionResponse> GetStorageDistributionAsync()
    {
        _logger.LogDebug("获取存储分布信息");

        try
        {
            // 从文件仓库获取存储分布数据
            var distribution = await _fileRepository.GetStorageDistributionAsync();

            // 计算总大小
            var totalSize = distribution.Values.Sum();

            // 定义类型标签映射
            var labelMap = new Dictionary<string, string>
            {
                { "images", "图片" },
                { "videos", "视频" },
                { "documents", "文档" },
                { "others", "其他" }
            };

            // 构建分类列表
            var categories = distribution.Select(kvp => new StorageCategory(
                kvp.Key,
                labelMap.GetValueOrDefault(kvp.Key, kvp.Key),
                kvp.Value,
                totalSize > 0 ? Math.Round((double)kvp.Value / totalSize * 100, 2) : 0
            )).ToList();

            return new StorageDistributionResponse(categories);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取存储分布信息失败");
            
            // 返回空的分布数据
            return new StorageDistributionResponse(
            [
                new StorageCategory("images", "图片", 0, 0),
                new StorageCategory("videos", "视频", 0, 0),
                new StorageCategory("documents", "文档", 0, 0),
                new StorageCategory("others", "其他", 0, 0)
            ]);
        }
    }

    #endregion
}
