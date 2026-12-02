using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// 本地文件系统存储提供者
/// 使用操作系统原生 API 进行文件操作
/// </summary>
public class LocalStorageProvider(
    ILogger<LocalStorageProvider> logger,
    IRecycleBin recycleBin) : IStorageProvider
{
    private readonly ILogger<LocalStorageProvider> _logger = logger;
    private readonly IRecycleBin _recycleBin = recycleBin;

    // 大文件复制的缓冲区大小（4MB）
    private const int BufferSize = 4 * 1024 * 1024;

    /// <summary>
    /// 保存文件到物理路径
    /// </summary>
    public async Task SaveAsync(string physicalPath, Stream content)
    {
        _logger.LogDebug("保存文件到: {Path}", physicalPath);

        // 确保目录存在
        PathHelper.EnsureDirectoryExists(physicalPath);

        await using var fileStream = new FileStream(
            physicalPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        await content.CopyToAsync(fileStream);

        _logger.LogInformation("文件保存成功: {Path}", physicalPath);
    }

    /// <summary>
    /// 读取文件流
    /// </summary>
    public Task<Stream> ReadAsync(string physicalPath)
    {
        _logger.LogDebug("读取文件: {Path}", physicalPath);

        if (!File.Exists(physicalPath))
        {
            throw new FileNotFoundException("文件不存在", physicalPath);
        }

        Stream stream = new FileStream(
            physicalPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        return Task.FromResult(stream);
    }

    /// <summary>
    /// 复制文件（支持大文件流式复制和进度回调）
    /// </summary>
    public async Task CopyAsync(string source, string dest, IProgress<double>? progress = null)
    {
        _logger.LogDebug("复制文件: {Source} -> {Dest}", source, dest);

        if (!File.Exists(source))
        {
            throw new FileNotFoundException("源文件不存在", source);
        }

        // 确保目标目录存在
        PathHelper.EnsureDirectoryExists(dest);

        var sourceInfo = new FileInfo(source);
        var totalBytes = sourceInfo.Length;
        var copiedBytes = 0L;

        await using var sourceStream = new FileStream(
            source,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        await using var destStream = new FileStream(
            dest,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            int bytesRead;

            while ((bytesRead = await sourceStream.ReadAsync(buffer)) > 0)
            {
                await destStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                copiedBytes += bytesRead;

                // 报告进度
                if (progress != null && totalBytes > 0)
                {
                    var percentage = (double)copiedBytes / totalBytes * 100;
                    progress.Report(percentage);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        _logger.LogInformation("文件复制成功: {Source} -> {Dest}, 大小: {Size} bytes", source, dest, totalBytes);
    }

    /// <summary>
    /// 移动文件（使用操作系统原生 API）
    /// </summary>
    public Task MoveAsync(string source, string dest)
    {
        _logger.LogDebug("移动文件: {Source} -> {Dest}", source, dest);

        if (!File.Exists(source) && !Directory.Exists(source))
        {
            throw new FileNotFoundException("源文件或目录不存在", source);
        }

        // 确保目标目录存在
        PathHelper.EnsureDirectoryExists(dest);

        // 使用 File.Move 进行原子移动
        // 在同一文件系统上，这是一个原子操作
        if (File.Exists(source))
        {
            File.Move(source, dest, overwrite: true);
        }
        else if (Directory.Exists(source))
        {
            Directory.Move(source, dest);
        }

        _logger.LogInformation("文件移动成功: {Source} -> {Dest}", source, dest);
        return Task.CompletedTask;
    }

    /// <summary>
    /// 永久删除文件
    /// </summary>
    public Task DeleteAsync(string physicalPath)
    {
        _logger.LogDebug("永久删除: {Path}", physicalPath);

        if (File.Exists(physicalPath))
        {
            File.Delete(physicalPath);
            _logger.LogInformation("文件已永久删除: {Path}", physicalPath);
        }
        else if (Directory.Exists(physicalPath))
        {
            Directory.Delete(physicalPath, recursive: true);
            _logger.LogInformation("目录已永久删除: {Path}", physicalPath);
        }
        else
        {
            _logger.LogWarning("要删除的文件或目录不存在: {Path}", physicalPath);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 移动到回收站
    /// </summary>
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        _logger.LogDebug("移动到回收站: {Path}", physicalPath);
        await _recycleBin.MoveToRecycleBinAsync(physicalPath);
        _logger.LogInformation("已移动到回收站: {Path}", physicalPath);
    }

    /// <summary>
    /// 从回收站恢复
    /// </summary>
    public async Task RestoreFromRecycleBinAsync(string originalPath)
    {
        _logger.LogDebug("从回收站恢复: {Path}", originalPath);
        await _recycleBin.RestoreFromRecycleBinAsync(originalPath);
        _logger.LogInformation("已从回收站恢复: {Path}", originalPath);
    }

    public Task DeleteFromRecycleBinAsync(string originalPath)
    {
        _logger.LogDebug("从回收站永久删除: {Path}", originalPath);
        return _recycleBin.DeletePermanentlyByOriginalPathAsync(originalPath);
    }

    /// <summary>
    /// 创建符号链接或硬链接
    /// </summary>
    public Task CreateSymbolicLinkAsync(string source, string target, LinkType type)
    {
        _logger.LogDebug("创建链接: {Source} -> {Target}, 类型: {Type}", source, target, type);

        if (type == LinkType.SoftLink)
        {
            // 创建软链接
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Windows 上需要管理员权限或开发者模式
                File.CreateSymbolicLink(target, source);
            }
            else
            {
                // Linux/macOS
                File.CreateSymbolicLink(target, source);
            }
        }
        else
        {
            // 创建硬链接
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                CreateHardLinkWindows(target, source);
            }
            else
            {
                // Linux/macOS 使用 ln 命令
                CreateHardLinkUnix(target, source);
            }
        }

        _logger.LogInformation("链接创建成功: {Source} -> {Target}", source, target);
        return Task.CompletedTask;
    }

    /// <summary>
    /// 获取可用空间
    /// </summary>
    public long GetAvailableFreeSpace(string path)
    {
        var driveInfo = GetDriveInfo(path);
        return driveInfo?.AvailableFreeSpace ?? 0;
    }

    /// <summary>
    /// 获取总空间
    /// </summary>
    public long GetTotalSpace(string path)
    {
        var driveInfo = GetDriveInfo(path);
        return driveInfo?.TotalSize ?? 0;
    }

    #region 私有方法

    /// <summary>
    /// 获取驱动器信息
    /// </summary>
    private static DriveInfo? GetDriveInfo(string path)
    {
        var root = Path.GetPathRoot(path);
        if (string.IsNullOrEmpty(root))
        {
            return null;
        }

        return DriveInfo.GetDrives()
            .FirstOrDefault(d => d.Name.Equals(root, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Windows 创建硬链接
    /// </summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    private static void CreateHardLinkWindows(string newLink, string existingFile)
    {
        if (!CreateHardLink(newLink, existingFile, IntPtr.Zero))
        {
            var error = Marshal.GetLastWin32Error();
            throw new IOException($"创建硬链接失败，错误码: {error}");
        }
    }

    /// <summary>
    /// Unix 创建硬链接
    /// </summary>
    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int UnixLink(string oldpath, string newpath);

    private static void CreateHardLinkUnix(string newLink, string existingFile)
    {
        var result = UnixLink(existingFile, newLink);
        if (result != 0)
        {
            var error = Marshal.GetLastWin32Error();
            throw new IOException($"创建硬链接失败，错误码: {error}");
        }
    }

    #endregion
}
