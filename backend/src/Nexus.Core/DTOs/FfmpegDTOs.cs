namespace Nexus.Core.DTOs;

/// <summary>
/// ffmpeg 安装目标
/// </summary>
public static class FfmpegInstallTargets
{
    /// <summary>项目默认数据目录 tools/ffmpeg（推荐）</summary>
    public const string Project = "project";

    /// <summary>系统用户目录（Windows LocalAppData / Unix XDG data home）</summary>
    public const string System = "system";
}

/// <summary>
/// ffmpeg 安装进度快照
/// </summary>
public record FfmpegInstallProgressDto(
    /// <summary>idle/downloading/extracting/verifying/completed/failed/cancelled</summary>
    string State,
    string Target,
    long DownloadedBytes,
    long TotalBytes,
    double Percent,
    string Message,
    string? Error,
    string? InstalledPath,
    string? Version,
    DateTime? StartedAt,
    DateTime? CompletedAt);

/// <summary>
/// ffmpeg 运行状态（供视频封面提示面板与运维接口使用）
/// </summary>
public record FfmpegStatusDto(
    bool Available,
    string? ExecutablePath,
    string? Source,
    string? Version,
    string ProjectInstallDirectory,
    string SystemInstallDirectory,
    string RecommendedTarget,
    bool CanAutoInstall,
    string? PlatformNote,
    FfmpegInstallProgressDto Progress);

/// <summary>
/// 启动 ffmpeg 下载安装请求
/// </summary>
public record StartFfmpegDownloadRequest
{
    /// <summary>project（默认，推荐）或 system</summary>
    public string? Target { get; init; }
}
