namespace Nexus.Core.Helpers;

/// <summary>
/// ffmpeg 可执行文件定位与安装目录约定。
/// 优先级：NEXUS_FFMPEG_PATH 显式指定 → 项目默认目录（数据目录 tools/ffmpeg）→
/// 系统用户目录 → PATH。项目默认目录与 models 同源（NEXUS_DATA_PATH，默认 ~/NexusData），
/// 位于持久化数据卷下，升级/重建容器不丢。
/// </summary>
public static class FfmpegLocator
{
    public static string DataRoot => Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData");

    /// <summary>项目默认安装目录（推荐）：{NEXUS_DATA_PATH}/tools/ffmpeg</summary>
    public static string ProjectFfmpegDirectory =>
        Path.GetFullPath(Path.Combine(DataRoot, "tools", "ffmpeg"));

    /// <summary>系统用户目录：Windows %LOCALAPPDATA%\NexusNAS\tools\ffmpeg；Unix ~/.local/share/nexus-nas/tools/ffmpeg</summary>
    public static string SystemFfmpegDirectory
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return Path.GetFullPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NexusNAS", "tools", "ffmpeg"));
            }

            var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            var baseDir = string.IsNullOrWhiteSpace(xdgDataHome)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
                : xdgDataHome;
            return Path.GetFullPath(Path.Combine(baseDir, "nexus-nas", "tools", "ffmpeg"));
        }
    }

    public static string ExecutableFileName => OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";

    public static string ProbeFileName => OperatingSystem.IsWindows() ? "ffprobe.exe" : "ffprobe";

    public static string ProjectFfmpegExecutable => Path.Combine(ProjectFfmpegDirectory, ExecutableFileName);

    public static string SystemFfmpegExecutable => Path.Combine(SystemFfmpegDirectory, ExecutableFileName);

    /// <summary>
    /// 解析当前可用 ffmpeg 及其来源（支持测试覆盖安装根目录）。
    /// </summary>
    public static (string Path, string Source)? ResolveExecutable(
        string? projectDirectory = null, string? systemDirectory = null)
    {
        var configured = Environment.GetEnvironmentVariable("NEXUS_FFMPEG_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return (configured, "env");
        }

        var projectExe = Path.Combine(projectDirectory ?? ProjectFfmpegDirectory, ExecutableFileName);
        if (File.Exists(projectExe))
        {
            return (projectExe, "project");
        }

        var systemExe = Path.Combine(systemDirectory ?? SystemFfmpegDirectory, ExecutableFileName);
        if (File.Exists(systemExe))
        {
            return (systemExe, "system");
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim().Trim('"'), ExecutableFileName);
                if (File.Exists(candidate))
                {
                    return (candidate, "path");
                }
            }
            catch
            {
                // PATH 中畸形项忽略
            }
        }

        return null;
    }

    public static string? ResolveExecutablePath(
        string? projectDirectory = null, string? systemDirectory = null) =>
        ResolveExecutable(projectDirectory, systemDirectory)?.Path;
}
