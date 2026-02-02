// Nexus.Core/Interfaces/IDockerService.cs
// Docker 服务接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker 管理服务接口
/// </summary>
public interface IDockerService
{
    /// <summary>
    /// 检查 Docker 是否可用
    /// </summary>
    Task<bool> IsDockerAvailableAsync();
    
    /// <summary>
    /// 获取 Docker 统计概览
    /// </summary>
    Task<DockerStatsDto> GetStatsAsync();
    
    /// <summary>
    /// 获取所有容器列表
    /// </summary>
    /// <param name="all">是否包含已停止的容器</param>
    Task<IReadOnlyList<ContainerDto>> GetContainersAsync(bool all = true);
    
    /// <summary>
    /// 获取容器详情
    /// </summary>
    Task<ContainerDto?> GetContainerAsync(string containerId);
    
    /// <summary>
    /// 获取容器资源使用情况
    /// </summary>
    Task<ContainerResourceUsageDto?> GetContainerStatsAsync(string containerId);
    
    /// <summary>
    /// 启动容器
    /// </summary>
    Task<DockerOperationResult> StartContainerAsync(string containerId);
    
    /// <summary>
    /// 停止容器
    /// </summary>
    Task<DockerOperationResult> StopContainerAsync(string containerId);
    
    /// <summary>
    /// 重启容器
    /// </summary>
    Task<DockerOperationResult> RestartContainerAsync(string containerId);
    
    /// <summary>
    /// 删除容器
    /// </summary>
    /// <param name="force">是否强制删除运行中的容器</param>
    Task<DockerOperationResult> RemoveContainerAsync(string containerId, bool force = false);
    
    /// <summary>
    /// 创建容器
    /// </summary>
    Task<DockerOperationResult> CreateContainerAsync(CreateContainerRequest request);
    
    /// <summary>
    /// 获取容器日志
    /// </summary>
    /// <param name="tail">获取最后多少行日志</param>
    Task<ContainerLogsDto> GetContainerLogsAsync(string containerId, int tail = 100);
    
    /// <summary>
    /// 获取所有镜像列表
    /// </summary>
    Task<IReadOnlyList<ImageDto>> GetImagesAsync();
    
    /// <summary>
    /// 拉取镜像
    /// </summary>
    Task<DockerOperationResult> PullImageAsync(PullImageRequest request);
    
    /// <summary>
    /// 删除镜像
    /// </summary>
    /// <param name="force">是否强制删除</param>
    Task<DockerOperationResult> RemoveImageAsync(string imageId, bool force = false);
    
    /// <summary>
    /// 清理未使用的镜像
    /// </summary>
    Task<DockerOperationResult> PruneImagesAsync();
}
