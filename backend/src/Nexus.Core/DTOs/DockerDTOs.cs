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
