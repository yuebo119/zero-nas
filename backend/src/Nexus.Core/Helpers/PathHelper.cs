using System.Runtime.InteropServices;
using System.Security;

namespace Nexus.Core.Helpers;

/// <summary>
/// 路径工具类
/// 负责虚拟路径与物理路径的转换，以及路径安全检查
/// </summary>
public static class PathHelper
{
    /// <summary>
    /// 存储根目录（可通过环境变量配置）
    /// </summary>
    public static readonly string StorageRoot =
        Environment.GetEnvironmentVariable("NEXUS_STORAGE_PATH")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusStorage");

    /// <summary>
    /// 当前操作系统是否为 Windows
    /// </summary>
    public static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>
    /// 当前系统的路径分隔符
    /// </summary>
    public static readonly char SystemSeparator = Path.DirectorySeparatorChar;

    /// <summary>
    /// 数据库存储使用的标准路径分隔符（统一使用正斜杠）
    /// </summary>
    public static readonly char DatabaseSeparator = '/';

    /// <summary>
    /// 将路径规范化为数据库存储格式（统一使用正斜杠）
    /// 用于存储到数据库和路径比较
    /// </summary>
    /// <param name="path">原始路径</param>
    /// <returns>规范化后的路径</returns>
    public static string NormalizeForDatabase(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        return path.Replace('\\', DatabaseSeparator);
    }

    /// <summary>
    /// 将路径规范化为当前操作系统格式
    /// 用于文件系统操作
    /// </summary>
    /// <param name="path">原始路径</param>
    /// <returns>规范化后的路径</returns>
    public static string NormalizeForFileSystem(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        if (IsWindows)
        {
            return path.Replace('/', '\\');
        }
        else
        {
            return path.Replace('\\', '/');
        }
    }

    /// <summary>
    /// 获取相对路径并规范化为数据库格式
    /// </summary>
    /// <param name="rootPath">根路径</param>
    /// <param name="fullPath">完整路径</param>
    /// <returns>规范化的相对路径</returns>
    public static string GetRelativePathNormalized(string rootPath, string fullPath)
    {
        var relativePath = Path.GetRelativePath(rootPath, fullPath);
        return NormalizeForDatabase(relativePath);
    }

    /// <summary>
    /// 组合路径并规范化为当前操作系统格式
    /// </summary>
    /// <param name="paths">路径片段</param>
    /// <returns>组合后的路径</returns>
    public static string CombineForFileSystem(params string[] paths)
    {
        var combined = Path.Combine(paths);
        return NormalizeForFileSystem(combined);
    }

    /// <summary>
    /// 组合路径并规范化为数据库格式
    /// </summary>
    /// <param name="paths">路径片段</param>
    /// <returns>组合后的路径</returns>
    public static string CombineForDatabase(params string[] paths)
    {
        var combined = Path.Combine(paths);
        return NormalizeForDatabase(combined);
    }

    /// <summary>
    /// 比较两个路径是否相等（忽略分隔符差异和大小写）
    /// </summary>
    /// <param name="path1">路径1</param>
    /// <param name="path2">路径2</param>
    /// <returns>是否相等</returns>
    public static bool PathEquals(string path1, string path2)
    {
        if (string.IsNullOrEmpty(path1) && string.IsNullOrEmpty(path2))
            return true;
        if (string.IsNullOrEmpty(path1) || string.IsNullOrEmpty(path2))
            return false;

        var normalized1 = NormalizeForDatabase(path1);
        var normalized2 = NormalizeForDatabase(path2);

        return string.Equals(normalized1, normalized2, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 获取父路径（数据库格式）
    /// </summary>
    /// <param name="path">路径</param>
    /// <returns>父路径，如果是根路径则返回空字符串</returns>
    public static string GetParentPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        var normalized = NormalizeForDatabase(path);
        var lastSlash = normalized.LastIndexOf(DatabaseSeparator);
        return lastSlash > 0 ? normalized[..lastSlash] : string.Empty;
    }

    /// <summary>
    /// 解析用户物理根：配置根（或默认 StorageRoot）下的 users/{userId}。
    /// 所有用户文件都必须落在这棵子树内，从物理层面消除跨用户路径碰撞。
    /// </summary>
    public static string ResolveUserRoot(string? configuredRoot, string userId)
    {
        var root = string.IsNullOrWhiteSpace(configuredRoot) ? StorageRoot : configuredRoot;
        return Path.GetFullPath(Path.Combine(root, "users", userId));
    }

    /// <summary>
    /// 把虚拟路径安全地组合到用户根之下（拒绝遍历与越界）。
    /// </summary>
    public static string CombineUnderUserRoot(string userRoot, string virtualPath)
    {
        if (ContainsPathTraversal(virtualPath))
        {
            throw new SecurityException("检测到目录遍历攻击");
        }

        var normalized = virtualPath.TrimStart('/').TrimStart('\\');
        var fullPath = Path.GetFullPath(Path.Combine(userRoot, normalized));
        if (!IsWithinRoot(fullPath, userRoot))
        {
            throw new SecurityException("路径超出用户目录范围");
        }

        return fullPath;
    }

    /// <summary>
    /// 判断一个已归一化的完整路径是否位于指定根目录之内（含根目录本身）。
    ///
    /// 必须按「根 + 分隔符」比较前缀，不能只比根字符串：
    /// 根为 C:\data\Storage 时，C:\data\StorageEvil\x 也会 StartsWith 通过。
    /// 大小写规则随平台走：Windows 文件系统不区分大小写、Linux 区分，
    /// 统一用 OrdinalIgnoreCase 会在 Linux 上把 /data/STORAGE 误判为同一目录。
    /// </summary>
    public static bool IsWithinRoot(string fullPath, string root)
    {
        var normalizedFull = Path.GetFullPath(fullPath);
        var normalizedRoot = Path.GetFullPath(root)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var comparison = IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (string.Equals(normalizedFull, normalizedRoot, comparison))
        {
            return true;
        }

        return normalizedFull.StartsWith(
            normalizedRoot + Path.DirectorySeparatorChar, comparison);
    }

    /// <summary>
    /// 将用户虚拟路径转换为物理路径
    /// 格式: {StorageRoot}/users/{userId}/{virtualPath}
    /// </summary>
    /// <param name="virtualPath">虚拟路径</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>物理路径</returns>
    /// <exception cref="SecurityException">检测到目录遍历攻击时抛出</exception>
    public static string ToPhysicalPath(string virtualPath, string userId)
    {
        // 安全检查: 防止目录遍历攻击
        if (ContainsPathTraversal(virtualPath))
        {
            throw new SecurityException("检测到目录遍历攻击");
        }

        var normalized = virtualPath.TrimStart('/').TrimStart('\\');
        var fullPath = Path.GetFullPath(Path.Combine(StorageRoot, "users", userId, normalized));

        // 确保路径在用户目录内
        var userRoot = Path.GetFullPath(Path.Combine(StorageRoot, "users", userId));
        if (!IsWithinRoot(fullPath, userRoot))
        {
            throw new SecurityException("路径超出用户目录范围");
        }

        return fullPath;
    }

    /// <summary>
    /// 将物理路径转换为虚拟路径
    /// </summary>
    /// <param name="physicalPath">物理路径</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>虚拟路径</returns>
    public static string ToVirtualPath(string physicalPath, string userId)
    {
        var userRoot = Path.GetFullPath(Path.Combine(StorageRoot, "users", userId));
        var fullPhysicalPath = Path.GetFullPath(physicalPath);

        if (!IsWithinRoot(fullPhysicalPath, userRoot))
        {
            throw new SecurityException("路径超出用户目录范围");
        }

        var relativePath = fullPhysicalPath[userRoot.Length..];
        return NormalizeForDatabase(relativePath).TrimStart(DatabaseSeparator);
    }

    /// <summary>
    /// 检查路径是否包含目录遍历字符
    /// </summary>
    /// <param name="path">待检查的路径</param>
    /// <returns>是否包含目录遍历字符</returns>
    public static bool ContainsPathTraversal(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        // 检查各种目录遍历模式
        return path.Contains("..")
            || path.Contains("..\\")
            || path.Contains("../")
            || path.Contains("%2e%2e", StringComparison.OrdinalIgnoreCase)
            || path.Contains("%252e%252e", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 缩略图缓存目录（生成与清理必须用同一处，否则清理端扫错目录永远 0 命中）
    /// </summary>
    public static string ThumbnailCacheDirectory =>
        Path.Combine(Path.GetTempPath(), "nexus-thumbnails");

    /// <summary>
    /// Windows 保留设备名：作为文件名（含带扩展名形式）时会被解析为设备而不是普通文件
    /// </summary>
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <summary>
    /// 清理文件名中的非法字符，并按目标平台语义归一化。
    ///
    /// Windows 的关键差异（不做归一会让两条 DB 记录指向同一物理文件，
    /// 后上传静默覆盖前者；删除任一记录会连带删掉另一条的物理文件）：
    /// - 文件名大小写不敏感
    /// - 尾随点与尾随空格被忽略（"a.txt." 与 "a.txt" 是同一个文件）
    /// - CON/NUL/COM1 等设备名不能作为普通文件名
    /// </summary>
    /// <param name="fileName">原始文件名</param>
    /// <returns>清理后的文件名</returns>
    public static string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var name = string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));

        if (IsWindows)
        {
            // 先去掉尾随点/空格：Windows 文件系统会忽略它们，保留就会与不带尾随的
            // 同名文件发生静默碰撞。全为点/空格的名称（"."、".."）会变成空串。
            name = name.TrimEnd('.', ' ');

            if (name.Length > 0)
            {
                var stem = Path.GetFileNameWithoutExtension(name);
                if (ReservedDeviceNames.Contains(stem))
                {
                    name = "_" + name;
                }
            }
        }

        return name;
    }

    /// <summary>
    /// 获取用户存储根目录
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户存储根目录路径</returns>
    public static string GetUserStorageRoot(string userId)
    {
        return Path.Combine(StorageRoot, "users", userId);
    }

    /// <summary>
    /// 确保目录存在
    /// </summary>
    /// <param name="path">目录路径</param>
    public static void EnsureDirectoryExists(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
