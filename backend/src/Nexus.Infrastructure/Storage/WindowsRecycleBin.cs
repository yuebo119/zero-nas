using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// Windows 系统回收站实现
/// 使用 Shell32 API 和 COM 接口进行回收站操作
/// </summary>
[SupportedOSPlatform("windows")]
public class WindowsRecycleBin(ILogger<WindowsRecycleBin> logger) : IRecycleBin
{
    private readonly ILogger<WindowsRecycleBin> _logger = logger;

    // Shell32 常量
    private const int FO_DELETE = 0x0003;
    private const int FOF_ALLOWUNDO = 0x0040;
    private const int FOF_NOCONFIRMATION = 0x0010;
    private const int FOF_SILENT = 0x0004;
    private const int FOF_NOERRORUI = 0x0400;

    /// <summary>
    /// 将文件移动到 Windows 回收站
    /// </summary>
    public Task MoveToRecycleBinAsync(string physicalPath)
    {
        _logger.LogDebug("移动到 Windows 回收站: {Path}", physicalPath);

        if (!File.Exists(physicalPath) && !Directory.Exists(physicalPath))
        {
            throw new FileNotFoundException("文件或目录不存在", physicalPath);
        }

        var fileOp = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = physicalPath + "\0\0", // 双空字符结尾
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI
        };

        var result = SHFileOperation(ref fileOp);
        if (result != 0)
        {
            _logger.LogError("移动到回收站失败，错误码: {ErrorCode}", result);
            throw new IOException($"移动到回收站失败，错误码: {result}");
        }

        _logger.LogInformation("已移动到 Windows 回收站: {Path}", physicalPath);
        return Task.CompletedTask;
    }


    /// <summary>
    /// 从 Windows 回收站恢复文件
    /// 注意：由于 Windows 回收站的限制，我们使用数据库记录的物理路径进行恢复
    /// 如果文件已被系统回收站删除，则无法恢复
    /// </summary>
    public Task RestoreFromRecycleBinAsync(string originalPath)
    {
        _logger.LogDebug("从 Windows 回收站恢复: {Path}", originalPath);

        try
        {
            // 规范化路径用于比较
            var normalizedPath = Path.GetFullPath(originalPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            
            // 首先尝试使用 Shell COM 接口恢复
            if (TryRestoreUsingShellCom(normalizedPath, originalPath))
            {
                return Task.CompletedTask;
            }

            // 不再把"目标已存在"当作恢复成功：那条捷径会把任意同名文件
            // （可能是新上传的文件）误认为已完成恢复，随后 DB 记录翻成活跃，
            // 形成两条记录指向同一物理文件。目标存在时由调用方的同名冲突预检负责拒绝。
            throw new FileNotFoundException($"无法从回收站恢复文件: {originalPath}。文件可能已被永久删除或回收站已清空。");
        }
        catch (Exception ex) when (ex is not FileNotFoundException)
        {
            _logger.LogError(ex, "从回收站恢复失败: {Path}", originalPath);
            throw new InvalidOperationException($"从回收站恢复失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 尝试使用 Shell COM 接口恢复文件
    /// </summary>
    private bool TryRestoreUsingShellCom(string normalizedPath, string originalPath)
    {
        try
        {
            // 使用 Shell 命名空间枚举回收站
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null)
            {
                _logger.LogWarning("无法创建 Shell.Application COM 对象");
                return false;
            }

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null)
            {
                _logger.LogWarning("无法实例化 Shell.Application");
                return false;
            }

            try
            {
                // 获取回收站文件夹 (0x0a = ssfBITBUCKET)
                dynamic recycleBin = shell.NameSpace(0x0a);
                if (recycleBin == null)
                {
                    _logger.LogWarning("无法访问回收站");
                    return false;
                }

                dynamic items = recycleBin.Items();

                foreach (dynamic item in items)
                {
                    try
                    {
                        // 获取原始路径（扩展属性）
                        string? itemOriginalLocation = recycleBin.GetDetailsOf(item, 1);
                        string? itemName = item.Name;
                        
                        if (string.IsNullOrEmpty(itemOriginalLocation) || string.IsNullOrEmpty(itemName))
                        {
                            continue;
                        }

                        // 构建完整原始路径
                        var itemFullPath = Path.Combine(itemOriginalLocation, itemName);
                        var normalizedItemPath = Path.GetFullPath(itemFullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                        _logger.LogDebug("回收站项目: {ItemPath}, 查找: {TargetPath}", normalizedItemPath, normalizedPath);

                        if (string.Equals(normalizedItemPath, normalizedPath, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("找到匹配项，正在恢复: {Path}", originalPath);
                            
                            // 获取回收站中的实际路径
                            string recycleBinItemPath = item.Path;
                            
                            // 确保目标目录存在
                            var targetDir = Path.GetDirectoryName(originalPath);
                            if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                            {
                                Directory.CreateDirectory(targetDir);
                            }

                            // 使用文件系统操作恢复（移动文件）
                            bool isFolder = item.IsFolder;
                            if (isFolder)
                            {
                                // 恢复文件夹
                                if (Directory.Exists(recycleBinItemPath))
                                {
                                    DirectoryCopy(recycleBinItemPath, originalPath, true);
                                    Directory.Delete(recycleBinItemPath, true);
                                }
                            }
                            else
                            {
                                // 恢复文件：不覆盖同名文件，存在即失败（调用方已做同名冲突预检）
                                if (File.Exists(recycleBinItemPath))
                                {
                                    File.Move(recycleBinItemPath, originalPath);
                                }
                            }

                            _logger.LogInformation("已从 Windows 回收站恢复: {Path}", originalPath);
                            return true;
                        }
                    }
                    catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
                    {
                        // 单条目的解析/枚举失败可以跳过继续找；写盘冲突必须上抛，
                        // 否则会被外层当成“回收站里没有这个文件”，掩盖真实原因。
                        _logger.LogWarning(ex, "处理回收站项目时出错");
                    }
                }

                _logger.LogWarning("在回收站中未找到文件: {Path}", originalPath);
                return false;
            }
            finally
            {
                if (shell != null)
                {
                    Marshal.ReleaseComObject(shell);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "使用 Shell COM 恢复失败: {Path}", originalPath);
            return false;
        }
    }

    /// <summary>
    /// 递归复制目录
    /// </summary>
    private static void DirectoryCopy(string sourceDirName, string destDirName, bool copySubDirs)
    {
        var dir = new DirectoryInfo(sourceDirName);
        if (!dir.Exists)
        {
            throw new DirectoryNotFoundException($"源目录不存在: {sourceDirName}");
        }

        var dirs = dir.GetDirectories();
        Directory.CreateDirectory(destDirName);

        var files = dir.GetFiles();
        foreach (var file in files)
        {
            var tempPath = Path.Combine(destDirName, file.Name);
            // 不覆盖目标目录中的同名文件：恢复不得破坏目录内已存在的内容，
            // 冲突时抛 IOException 由调用方处理（同名冲突预检已在服务层做）。
            file.CopyTo(tempPath, false);
        }

        if (copySubDirs)
        {
            foreach (var subdir in dirs)
            {
                var tempPath = Path.Combine(destDirName, subdir.Name);
                DirectoryCopy(subdir.FullName, tempPath, copySubDirs);
            }
        }
    }

    /// <summary>
    /// 获取目录大小
    /// </summary>
    private static long GetDirectorySize(string path)
    {
        long size = 0;
        var dir = new DirectoryInfo(path);
        
        foreach (var file in dir.GetFiles("*", SearchOption.AllDirectories))
        {
            size += file.Length;
        }
        
        return size;
    }

    /// <summary>
    /// 获取回收站中的文件列表
    /// </summary>
    public Task<IEnumerable<RecycleBinItem>> GetRecycleBinItemsAsync()
    {
        _logger.LogDebug("获取 Windows 回收站列表");

        var items = new List<RecycleBinItem>();

        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null)
            {
                return Task.FromResult<IEnumerable<RecycleBinItem>>(items);
            }

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null)
            {
                return Task.FromResult<IEnumerable<RecycleBinItem>>(items);
            }

            try
            {
                dynamic recycleBin = shell.NameSpace(0x0a);
                if (recycleBin == null)
                {
                    return Task.FromResult<IEnumerable<RecycleBinItem>>(items);
                }

                dynamic shellItems = recycleBin.Items();
                foreach (dynamic item in shellItems)
                {
                    try
                    {
                        string? name = item.Name;
                        string? originalLocation = recycleBin.GetDetailsOf(item, 1);
                        string? deleteDateStr = recycleBin.GetDetailsOf(item, 2);
                        string? path = item.Path;
                        bool isFolder = item.IsFolder;

                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(originalLocation))
                        {
                            var originalPath = Path.Combine(originalLocation, name);
                            DateTime.TryParse(deleteDateStr, out var deleteDate);

                            // 获取文件大小
                            long size = 0;
                            try
                            {
                                if (!string.IsNullOrEmpty(path))
                                {
                                    if (isFolder && Directory.Exists(path))
                                    {
                                        size = GetDirectorySize(path);
                                    }
                                    else if (File.Exists(path))
                                    {
                                        size = new FileInfo(path).Length;
                                    }
                                }
                            }
                            catch { /* 忽略大小获取错误 */ }

                            items.Add(new RecycleBinItem(
                                Id: path ?? Guid.NewGuid().ToString(),
                                OriginalPath: originalPath,
                                Name: name,
                                Size: size,
                                DeletedAt: deleteDate,
                                IsDirectory: isFolder
                            ));
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "读取回收站项目失败");
                    }
                }
            }
            finally
            {
                if (shell != null)
                {
                    Marshal.ReleaseComObject(shell);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取回收站列表失败");
        }

        return Task.FromResult<IEnumerable<RecycleBinItem>>(items);
    }

    /// <summary>
    /// 清空 Windows 回收站
    /// </summary>
    public Task EmptyRecycleBinAsync()
    {
        _logger.LogDebug("清空 Windows 回收站");

        var result = SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
        if (result != 0 && result != unchecked((int)0x8000FFFF)) // S_FALSE 表示回收站已空
        {
            _logger.LogError("清空回收站失败，错误码: {ErrorCode}", result);
            throw new IOException($"清空回收站失败，错误码: {result}");
        }

        _logger.LogInformation("Windows 回收站已清空");
        return Task.CompletedTask;
    }

    /// <summary>
    /// 永久删除回收站中的指定文件
    /// </summary>
    public Task DeletePermanentlyAsync(string itemId)
    {
        _logger.LogDebug("永久删除回收站项目: {ItemId}", itemId);
        
        // itemId 是回收站中的路径
        if (File.Exists(itemId))
        {
            File.Delete(itemId);
        }
        else if (Directory.Exists(itemId))
        {
            Directory.Delete(itemId, true);
        }
        else
        {
            throw new FileNotFoundException($"回收站项目不存在: {itemId}");
        }

        _logger.LogInformation("已永久删除回收站项目: {ItemId}", itemId);
        return Task.CompletedTask;
    }

    public Task DeletePermanentlyByOriginalPathAsync(string originalPath)
    {
        var normalized = Path.GetFullPath(originalPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var shellType = Type.GetTypeFromProgID("Shell.Application")
            ?? throw new InvalidOperationException("Shell.Application 不可用");
        dynamic? shell = Activator.CreateInstance(shellType);
        if (shell == null)
        {
            throw new InvalidOperationException("无法打开 Windows 回收站");
        }

        try
        {
            dynamic recycleBin = shell.NameSpace(0x0a);
            dynamic shellItems = recycleBin.Items();
            foreach (dynamic item in shellItems)
            {
                var originalLocation = recycleBin.GetDetailsOf(item, 1) as string;
                var name = item.Name as string;
                if (string.IsNullOrEmpty(originalLocation) || string.IsNullOrEmpty(name))
                {
                    continue;
                }

                var candidate = Path.GetFullPath(Path.Combine(originalLocation, name))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return DeletePermanentlyAsync((string)item.Path);
                }
            }

            throw new FileNotFoundException("回收站中未找到原始路径对应的项目", originalPath);
        }
        finally
        {
            if (shell != null)
            {
                Marshal.ReleaseComObject(shell);
            }
        }
    }

    #region P/Invoke 声明

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public int wFunc;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pTo;
        public short fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    private const int SHERB_NOCONFIRMATION = 0x00000001;
    private const int SHERB_NOPROGRESSUI = 0x00000002;
    private const int SHERB_NOSOUND = 0x00000004;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, int dwFlags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(
        ref Guid rfid,
        uint dwFlags,
        IntPtr hToken,
        out string pszPath);

    #endregion
}
