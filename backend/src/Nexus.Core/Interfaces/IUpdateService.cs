using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 升级检测与下载服务：
/// 从 GitHub Releases 获取发布版本并按 SemVer 与当前版本比对，
/// 提供后台/手动检查、升级包后台下载与校验进度，以及按部署环境生成的升级步骤与脚本。
/// </summary>
public interface IUpdateService
{
    /// <summary>读取当前缓存状态（不访问网络）</summary>
    Task<UpdateStatusDto> GetStatusAsync(CancellationToken ct = default);

    /// <summary>立即向 GitHub 检查最新发布版本（单飞；禁用时抛 InvalidOperationException）</summary>
    Task<UpdateStatusDto> CheckNowAsync(CancellationToken ct = default);

    /// <summary>后台下载当前最新版本的升级包（无可用更新时抛 InvalidOperationException）</summary>
    Task<UpdateDownloadProgressDto> StartDownloadAsync(CancellationToken ct = default);

    /// <summary>读取当前/最近一次升级包下载进度</summary>
    UpdateDownloadProgressDto GetDownloadProgress();

    /// <summary>取消进行中的升级包下载</summary>
    Task<UpdateDownloadProgressDto> CancelDownloadAsync(CancellationToken ct = default);

    /// <summary>生成当前部署环境与系统的升级脚本（无可用更新时抛 InvalidOperationException）</summary>
    Task<UpdateUpgradeScriptDto> GetUpgradeScriptAsync(CancellationToken ct = default);
}
