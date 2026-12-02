using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// Linux 系统回收站实现
/// 遵循 FreeDesktop.org Trash 规范
/// https://specifications.freedesktop.org/trash-spec/trashspec-latest.html
/// </summary>
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("osx")]
public class LinuxRecycleBin : IRecycleBin
{
    private readonly ILogger<LinuxRecycleBin> _logger;
    private readonly string _trashPath;
    private readonly string _trashFilesPath;
    private readonly string _trashInfoPath;

    public LinuxRecycleBin(ILogger<LinuxRecycleBin> logger)
    {
        _logger = logger;

        // 获取用户主目录
        var home = Environment.GetEnvironmentVariable("HOME")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _trashPath = Path.Combine(home, ".local/share/Trash");
        _trashFilesPath = Path.Combine(_trashPath, "files");
        _trashInfoPath = Path.Combine(_trashPath, "info");

        // 确保回收站目录存在
        EnsureTrashDirectoriesExist();
    }

    /// <summary>
    /// 将文件移动到 Linux 回收站
    /// </summary>
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        _logger.LogDebug("移动到 Linux 回收站: {Path}", physicalPath);

        if (!File.Exists(physicalPath) && !Directory.Exists(physicalPath))
        {
            throw new FileNotFoundException("文件或目录不存在", physicalPath);
        }

        var fileName = Path.GetFileName(physicalPath);
        var destPath = GetUniqueTrashPath(fileName);
        var infoFileName = Path.GetFileName(destPath) + ".trashinfo";

        // 移动文件到回收站
        if (File.Exists(physicalPath))
        {
            File.Move(physicalPath, destPath);
        }
        else
        {
            Directory.Move(physicalPath, destPath);
        }

        // 创建 .trashinfo 文件
        var infoContent = $"""
            [Trash Info]
            Path={Uri.EscapeDataString(physicalPath)}
            DeletionDate={DateTime.Now:yyyy-MM-ddTHH:mm:ss}
            """;

        await File.WriteAllTextAsync(
            Path.Combine(_trashInfoPath, infoFileName),
            infoContent);

        _logger.LogInformation("已移动到 Linux 回收站: {Path}", physicalPath);
    }

    /// <summary>
    /// 从 Linux 回收站恢复文件
    /// </summary>
    public async Task RestoreFromRecycleBinAsync(string originalPath)
    {
        _logger.LogDebug("从 Linux 回收站恢复: {Path}", originalPath);

        // 查找对应的 .trashinfo 文件
        var infoFiles = Directory.GetFiles(_trashInfoPath, "*.trashinfo");

        foreach (var infoFile in infoFiles)
        {
            var content = await File.ReadAllTextAsync(infoFile);
            var storedPath = ExtractPathFromTrashInfo(content);

            if (Uri.UnescapeDataString(storedPath) == originalPath)
            {
                var trashFileName = Path.GetFileNameWithoutExtension(infoFile);
                var trashFilePath = Path.Combine(_trashFilesPath, trashFileName);

                if (File.Exists(trashFilePath))
                {
                    // 确保目标目录存在
                    var targetDir = Path.GetDirectoryName(originalPath);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    File.Move(trashFilePath, originalPath);
                }
                else if (Directory.Exists(trashFilePath))
                {
                    Directory.Move(trashFilePath, originalPath);
                }

                // 删除 .trashinfo 文件
                File.Delete(infoFile);

                _logger.LogInformation("已从 Linux 回收站恢复: {Path}", originalPath);
                return;
            }
        }

        throw new FileNotFoundException("在回收站中未找到该文件", originalPath);
    }

    /// <summary>
    /// 获取回收站中的文件列表
    /// </summary>
    public async Task<IEnumerable<RecycleBinItem>> GetRecycleBinItemsAsync()
    {
        _logger.LogDebug("获取 Linux 回收站列表");

        var items = new List<RecycleBinItem>();
        var infoFiles = Directory.GetFiles(_trashInfoPath, "*.trashinfo");

        foreach (var infoFile in infoFiles)
        {
            try
            {
                var content = await File.ReadAllTextAsync(infoFile);
                var originalPath = Uri.UnescapeDataString(ExtractPathFromTrashInfo(content));
                var deletionDate = ExtractDeletionDateFromTrashInfo(content);

                var trashFileName = Path.GetFileNameWithoutExtension(infoFile);
                var trashFilePath = Path.Combine(_trashFilesPath, trashFileName);

                long size = 0;
                var isDirectory = false;

                if (File.Exists(trashFilePath))
                {
                    size = new FileInfo(trashFilePath).Length;
                }
                else if (Directory.Exists(trashFilePath))
                {
                    isDirectory = true;
                    size = GetDirectorySize(trashFilePath);
                }

                items.Add(new RecycleBinItem(
                    Id: trashFileName,
                    OriginalPath: originalPath,
                    Name: Path.GetFileName(originalPath),
                    Size: size,
                    DeletedAt: deletionDate,
                    IsDirectory: isDirectory
                ));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "解析回收站项目失败: {InfoFile}", infoFile);
            }
        }

        return items;
    }

    /// <summary>
    /// 清空 Linux 回收站
    /// </summary>
    public Task EmptyRecycleBinAsync()
    {
        _logger.LogDebug("清空 Linux 回收站");

        // 删除 files 目录中的所有内容
        if (Directory.Exists(_trashFilesPath))
        {
            foreach (var file in Directory.GetFiles(_trashFilesPath))
            {
                File.Delete(file);
            }
            foreach (var dir in Directory.GetDirectories(_trashFilesPath))
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        // 删除 info 目录中的所有 .trashinfo 文件
        if (Directory.Exists(_trashInfoPath))
        {
            foreach (var file in Directory.GetFiles(_trashInfoPath, "*.trashinfo"))
            {
                File.Delete(file);
            }
        }

        _logger.LogInformation("Linux 回收站已清空");
        return Task.CompletedTask;
    }

    /// <summary>
    /// 永久删除回收站中的指定文件
    /// </summary>
    public Task DeletePermanentlyAsync(string itemId)
    {
        _logger.LogDebug("永久删除回收站项目: {ItemId}", itemId);

        var trashFilePath = Path.Combine(_trashFilesPath, itemId);
        var infoFilePath = Path.Combine(_trashInfoPath, itemId + ".trashinfo");

        if (File.Exists(trashFilePath))
        {
            File.Delete(trashFilePath);
        }
        else if (Directory.Exists(trashFilePath))
        {
            Directory.Delete(trashFilePath, recursive: true);
        }

        if (File.Exists(infoFilePath))
        {
            File.Delete(infoFilePath);
        }

        _logger.LogInformation("已永久删除回收站项目: {ItemId}", itemId);
        return Task.CompletedTask;
    }

    public Task DeletePermanentlyByOriginalPathAsync(string originalPath)
    {
        foreach (var infoFile in Directory.GetFiles(_trashInfoPath, "*.trashinfo"))
        {
            var content = File.ReadAllText(infoFile);
            if (!string.Equals(Uri.UnescapeDataString(ExtractPathFromTrashInfo(content)), originalPath, StringComparison.Ordinal))
            {
                continue;
            }

            var itemId = Path.GetFileNameWithoutExtension(infoFile);
            DeletePermanentlyAsync(itemId);
            return Task.CompletedTask;
        }

        throw new FileNotFoundException("回收站中未找到原始路径对应的项目", originalPath);
    }

    #region 私有方法

    /// <summary>
    /// 确保回收站目录存在
    /// </summary>
    private void EnsureTrashDirectoriesExist()
    {
        if (!Directory.Exists(_trashFilesPath))
        {
            Directory.CreateDirectory(_trashFilesPath);
        }
        if (!Directory.Exists(_trashInfoPath))
        {
            Directory.CreateDirectory(_trashInfoPath);
        }
    }

    /// <summary>
    /// 获取唯一的回收站文件路径
    /// </summary>
    private string GetUniqueTrashPath(string fileName)
    {
        var destPath = Path.Combine(_trashFilesPath, fileName);
        var counter = 1;
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);

        while (File.Exists(destPath) || Directory.Exists(destPath))
        {
            destPath = Path.Combine(_trashFilesPath, $"{nameWithoutExt}.{counter++}{ext}");
        }

        return destPath;
    }

    /// <summary>
    /// 从 .trashinfo 文件中提取原始路径
    /// </summary>
    private static string ExtractPathFromTrashInfo(string content)
    {
        var lines = content.Split('\n');
        foreach (var line in lines)
        {
            if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
            {
                return line[5..].Trim();
            }
        }
        return string.Empty;
    }

    /// <summary>
    /// 从 .trashinfo 文件中提取删除日期
    /// </summary>
    private static DateTime ExtractDeletionDateFromTrashInfo(string content)
    {
        var lines = content.Split('\n');
        foreach (var line in lines)
        {
            if (line.StartsWith("DeletionDate=", StringComparison.OrdinalIgnoreCase))
            {
                var dateStr = line[13..].Trim();
                if (DateTime.TryParse(dateStr, out var date))
                {
                    return date;
                }
            }
        }
        return DateTime.MinValue;
    }

    /// <summary>
    /// 获取目录大小
    /// </summary>
    private static long GetDirectorySize(string path)
    {
        var dirInfo = new DirectoryInfo(path);
        return dirInfo.EnumerateFiles("*", SearchOption.AllDirectories)
            .Sum(file => file.Length);
    }

    #endregion
}
