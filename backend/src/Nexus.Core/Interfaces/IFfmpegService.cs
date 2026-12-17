using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// ffmpeg 检测与一键下载安装服务：
/// 无 ffmpeg 时前端提示用户，管理员可选安装位置后启动后台下载，
/// 通过进度接口监控（下载/解压/校验/完成），安装完成后自动被视频缩略图使用。
/// </summary>
public interface IFfmpegService
{
    /// <summary>当前是否可用、版本、安装目录与最近一次安装进度</summary>
    Task<FfmpegStatusDto> GetStatusAsync(CancellationToken ct = default);

    /// <summary>启动后台下载安装（已有进行中的任务时直接返回当前进度）</summary>
    Task<FfmpegInstallProgressDto> StartDownloadAsync(string? target, CancellationToken ct = default);

    /// <summary>读取当前/最近一次安装进度</summary>
    FfmpegInstallProgressDto GetProgress();

    /// <summary>取消进行中的下载安装</summary>
    Task<FfmpegInstallProgressDto> CancelDownloadAsync(CancellationToken ct = default);
}
