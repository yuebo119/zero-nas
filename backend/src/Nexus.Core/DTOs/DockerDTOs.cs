// Nexus.Core/DTOs/DockerDTOs.cs
// Docker 管理相关数据传输对象

namespace Nexus.Core.DTOs;

/// <summary>
/// Docker 统计概览
/// </summary>
public record DockerStatsDto(
    int RunningContainers,
    int PausedContainers,
    int StoppedContainers,
    int TotalContainers,
    int TotalImages,
    long TotalImageSize
);

/// <summary>
/// 容器信息
/// </summary>
public record ContainerDto(
    string Id,
    string Name,
    string Image,
    string ImageId,
    string Status,
    string State,
    DateTime Created,
    IReadOnlyList<PortMappingDto> Ports,
    ContainerResourceUsageDto? ResourceUsage
);

/// <summary>
/// 端口映射
/// </summary>
public record PortMappingDto(
    int PrivatePort,
    int? PublicPort,
    string Type
);

/// <summary>
/// 容器资源使用情况
/// </summary>
public record ContainerResourceUsageDto(
    double CpuPercent,
    long MemoryUsage,
    long MemoryLimit,
    double MemoryPercent,
    long NetworkRx,
    long NetworkTx
);

/// <summary>
/// 镜像信息
/// </summary>
public record ImageDto(
    string Id,
    IReadOnlyList<string> RepoTags,
    long Size,
    DateTime Created,
    int Containers
);

/// <summary>
/// 拉取镜像请求
/// </summary>
public record PullImageRequest(
    string ImageName,
    string? Tag = "latest"
);

/// <summary>
/// 创建容器请求
/// </summary>
public record CreateContainerRequest(
    string Name,
    string Image,
    IReadOnlyList<PortMappingRequest>? Ports = null,
    IReadOnlyDictionary<string, string>? Environment = null,
    IReadOnlyList<VolumeMountRequest>? Volumes = null,
    bool AutoStart = true
);

/// <summary>
/// 端口映射请求
/// </summary>
public record PortMappingRequest(
    int ContainerPort,
    int HostPort,
    string Protocol = "tcp"
);

/// <summary>
/// 卷挂载请求
/// </summary>
public record VolumeMountRequest(
    string HostPath,
    string ContainerPath,
    bool ReadOnly = false
);

/// <summary>
/// 容器日志响应
/// </summary>
public record ContainerLogsDto(
    string ContainerId,
    string Logs,
    DateTime Timestamp
);

/// <summary>
/// Docker 操作结果
/// </summary>
public record DockerOperationResult(
    bool Success,
    string? Message = null,
    string? ContainerId = null
);

// ============================================
// 容器详情相关 DTO
// ============================================

/// <summary>
/// 容器详情 DTO - 包含完整的容器配置信息
/// </summary>
public record ContainerDetailDto(
    string Id,
    string Name,
    string Image,
    string ImageId,
    string State,
    string Status,
    DateTime Created,
    ContainerConfigDto Config,
    NetworkSettingsDto NetworkSettings,
    IReadOnlyList<MountDto> Mounts,
    HostConfigDto HostConfig
);

/// <summary>
/// 容器配置 DTO
/// </summary>
public record ContainerConfigDto(
    string Hostname,
    string User,
    string WorkingDir,
    IReadOnlyList<string> Entrypoint,
    IReadOnlyList<string> Cmd,
    IReadOnlyList<string> Env
);

/// <summary>
/// 网络设置 DTO
/// </summary>
public record NetworkSettingsDto(
    IReadOnlyDictionary<string, NetworkInfoDto> Networks,
    IReadOnlyDictionary<string, IReadOnlyList<PortBindingDto>> Ports
);

/// <summary>
/// 网络信息 DTO
/// </summary>
public record NetworkInfoDto(
    string NetworkId,
    string EndpointId,
    string Gateway,
    string IpAddress,
    long IpPrefixLen,
    string MacAddress
);

/// <summary>
/// 端口绑定 DTO
/// </summary>
public record PortBindingDto(
    string HostIp,
    string HostPort
);

/// <summary>
/// 挂载点 DTO
/// </summary>
public record MountDto(
    string Type,
    string Source,
    string Destination,
    string Mode,
    bool RW
);

/// <summary>
/// 主机配置 DTO
/// </summary>
public record HostConfigDto(
    long Memory,
    long MemorySwap,
    long CpuShares,
    long NanoCpus,
    RestartPolicyDto RestartPolicy,
    IReadOnlyList<string> Binds,
    string NetworkMode
);

/// <summary>
/// 重启策略 DTO
/// </summary>
public record RestartPolicyDto(
    string Name,
    int MaximumRetryCount
);

// ============================================
// 网络管理相关 DTO
// ============================================

/// <summary>
/// 网络列表项 DTO
/// </summary>
public record NetworkDto(
    string Id,
    string Name,
    string Driver,
    string Scope,
    int ContainerCount,
    DateTime Created
);

/// <summary>
/// 网络详情 DTO - 包含完整的网络配置信息
/// </summary>
public record NetworkDetailDto(
    string Id,
    string Name,
    string Driver,
    string Scope,
    IpamConfigDto Ipam,
    IReadOnlyDictionary<string, ContainerEndpointDto> Containers,
    DateTime Created,
    bool Internal,
    bool Attachable,
    bool Ingress,
    IReadOnlyDictionary<string, string> Labels
);

/// <summary>
/// IPAM 配置 DTO
/// </summary>
public record IpamConfigDto(
    string Driver,
    IReadOnlyList<IpamPoolConfigDto> Config
);

/// <summary>
/// IPAM 池配置 DTO
/// </summary>
public record IpamPoolConfigDto(
    string? Subnet,
    string? Gateway,
    string? IpRange
);

/// <summary>
/// 容器端点 DTO
/// </summary>
public record ContainerEndpointDto(
    string Name,
    string EndpointId,
    string MacAddress,
    string IPv4Address,
    string IPv6Address
);

/// <summary>
/// 创建网络请求
/// </summary>
public record CreateNetworkRequest(
    string Name,
    string Driver = "bridge",
    string? Subnet = null,
    string? Gateway = null,
    bool Internal = false,
    bool Attachable = false,
    IReadOnlyDictionary<string, string>? Labels = null
);

/// <summary>
/// 创建网络结果
/// </summary>
public record CreateNetworkResult(
    bool Success,
    string? NetworkId = null,
    string? Message = null
);

// ============================================
// 卷管理相关 DTO
// ============================================

/// <summary>
/// 卷列表项 DTO
/// </summary>
public record VolumeDto(
    string Name,
    string Driver,
    string Mountpoint,
    long Size,
    DateTime Created,
    bool InUse
);

/// <summary>
/// 卷详情 DTO - 包含完整的卷配置信息
/// </summary>
public record VolumeDetailDto(
    string Name,
    string Driver,
    string Mountpoint,
    IReadOnlyDictionary<string, string> Labels,
    string Scope,
    DateTime Created,
    IReadOnlyDictionary<string, string>? Options,
    IReadOnlyList<string> UsedByContainers
);

/// <summary>
/// 创建卷请求
/// </summary>
public record CreateVolumeRequest(
    string Name,
    string Driver = "local",
    IReadOnlyDictionary<string, string>? Labels = null,
    IReadOnlyDictionary<string, string>? DriverOpts = null
);

/// <summary>
/// 创建卷结果
/// </summary>
public record CreateVolumeResult(
    bool Success,
    string? VolumeName = null,
    string? Message = null
);

// ============================================
// 镜像搜索相关 DTO
// ============================================

/// <summary>
/// 镜像搜索结果 DTO
/// </summary>
public record ImageSearchResultDto(
    string Name,
    string Description,
    int StarCount,
    bool IsOfficial,
    bool IsAutomated
);

// ============================================
// 批量操作相关 DTO
// ============================================

/// <summary>
/// 批量容器操作请求
/// </summary>
public record BatchContainerOperationRequest(
    IReadOnlyList<string> ContainerIds,
    string Operation // start, stop, restart, remove
);

/// <summary>
/// 批量容器操作结果
/// </summary>
public record BatchContainerOperationResult(
    bool Success,
    int TotalCount,
    int SuccessCount,
    int FailedCount,
    IReadOnlyList<ContainerOperationResultItem> Results
);

/// <summary>
/// 单个容器操作结果项
/// </summary>
public record ContainerOperationResultItem(
    string ContainerId,
    string ContainerName,
    bool Success,
    string? Message
);

// ============================================
// 容器运行时探测与安装相关 DTO
// ============================================

/// <summary>
/// 容器运行时类型常量
/// </summary>
public static class ContainerRuntimeKinds
{
    public const string Docker = "docker";
    public const string Wslc = "wslc";
}

/// <summary>
/// 容器运行时探测状态常量
/// </summary>
public static class ContainerRuntimeStates
{
    /// <summary>Docker 守护进程可用，容器管理功能就绪</summary>
    public const string Ready = "ready";

    /// <summary>已安装 Docker 但守护进程未运行</summary>
    public const string DockerStopped = "docker-stopped";

    /// <summary>仅检测到 wslc（可运行 Linux 容器，但不提供 Docker Engine API）</summary>
    public const string WslcOnly = "wslc-only";

    /// <summary>未检测到 Docker 或 wslc</summary>
    public const string NotInstalled = "not-installed";
}

/// <summary>
/// Docker 探测结果
/// </summary>
public record DockerRuntimeStatusDto(
    bool Installed,
    bool DaemonAvailable,
    bool DesktopInstalled,
    string? ExecutablePath,
    string? Version,
    string? Endpoint
);

/// <summary>
/// WSL / wslc 容器支持探测结果
/// </summary>
public record WslcRuntimeStatusDto(
    bool PlatformSupported,
    bool Installed,
    string? Version,
    string? ExecutablePath,
    bool WslInstalled,
    string? WslVersion,
    string? WslExecutablePath
);

/// <summary>
/// 容器运行时安装选项（权威来源与建议命令）
/// </summary>
public record ContainerRuntimeInstallOptionDto(
    string Runtime,
    string DisplayName,
    string SourceName,
    string SourceUrl,
    string Command,
    bool AutoInstallSupported,
    bool RequiresAdmin
);

/// <summary>
/// 容器运行时探测结果（按操作系统检测 Docker 与 wslc 支持）
/// </summary>
public record ContainerRuntimeInfoDto(
    string Platform,
    string Architecture,
    string State,
    string ActiveRuntime,
    bool DockerManagerAvailable,
    DockerRuntimeStatusDto Docker,
    WslcRuntimeStatusDto Wslc,
    IReadOnlyList<ContainerRuntimeInstallOptionDto> InstallOptions
);

/// <summary>
/// 容器运行时安装进度快照
/// </summary>
public record RuntimeInstallProgressDto(
    /// <summary>idle/downloading/installing/configuring/completed/failed/cancelled</summary>
    string State,
    string Runtime,
    long DownloadedBytes,
    long TotalBytes,
    double Percent,
    string Message,
    string? Error,
    string? SourceUrl,
    string? Version,
    DateTime? StartedAt,
    DateTime? CompletedAt);

/// <summary>
/// 启动容器运行时安装请求
/// </summary>
public record StartRuntimeInstallRequest
{
    /// <summary>docker 或 wslc（Windows 上安装/更新 WSL 以启用 wslc）</summary>
    public string? Runtime { get; init; }
}
