using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 容器运行时探测与一键安装服务。
///
/// 按操作系统探测本机 Docker（CLI/守护进程/Docker Desktop）与 WSL/wslc 支持情况，
/// 给出权威来源的安装选项；管理员可在前端提示页触发后台下载安装（Docker 或 WSL/wslc），
/// 通过进度接口监控下载/安装/校验进度。
/// </summary>
public interface IContainerRuntimeService
{
    /// <summary>探测当前操作系统的容器运行时状态与可用安装选项</summary>
    Task<ContainerRuntimeInfoDto> GetRuntimeInfoAsync(CancellationToken ct = default);

    /// <summary>启动后台下载安装（已有进行中的任务时直接返回当前进度）</summary>
    Task<RuntimeInstallProgressDto> StartInstallAsync(string runtime, CancellationToken ct = default);

    /// <summary>读取当前/最近一次安装进度</summary>
    RuntimeInstallProgressDto GetInstallProgress();

    /// <summary>取消进行中的下载安装</summary>
    Task<RuntimeInstallProgressDto> CancelInstallAsync(CancellationToken ct = default);
}
