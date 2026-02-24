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
    /// 清除 Docker 可用性缓存，强制下次检查时重新探测
    /// </summary>
    void InvalidateAvailabilityCache();
    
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
    /// 获取容器完整详情（包含配置、网络、挂载等信息）
    /// </summary>
    Task<ContainerDetailDto?> GetContainerDetailAsync(string containerId);
    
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
    
    // ============================================
    // 网络管理
    // ============================================
    
    /// <summary>
    /// 获取所有网络列表
    /// </summary>
    Task<IReadOnlyList<NetworkDto>> GetNetworksAsync();
    
    /// <summary>
    /// 获取网络详情
    /// </summary>
    Task<NetworkDetailDto?> GetNetworkDetailAsync(string networkId);
    
    /// <summary>
    /// 创建网络
    /// </summary>
    Task<CreateNetworkResult> CreateNetworkAsync(CreateNetworkRequest request);
    
    /// <summary>
    /// 删除网络
    /// </summary>
    Task<DockerOperationResult> RemoveNetworkAsync(string networkId);
    
    // ============================================
    // 卷管理
    // ============================================
    
    /// <summary>
    /// 获取所有卷列表
    /// </summary>
    Task<IReadOnlyList<VolumeDto>> GetVolumesAsync();
    
    /// <summary>
    /// 获取卷详情
    /// </summary>
    Task<VolumeDetailDto?> GetVolumeDetailAsync(string volumeName);
    
    /// <summary>
    /// 创建卷
    /// </summary>
    Task<CreateVolumeResult> CreateVolumeAsync(CreateVolumeRequest request);
    
    /// <summary>
    /// 删除卷
    /// </summary>
    Task<DockerOperationResult> RemoveVolumeAsync(string volumeName, bool force = false);
    
    // ============================================
    // 镜像搜索
    // ============================================
    
    /// <summary>
    /// 搜索 Docker Hub 镜像
    /// </summary>
    /// <param name="term">搜索关键词</param>
    /// <param name="limit">返回结果数量限制，默认 25</param>
    Task<IReadOnlyList<ImageSearchResultDto>> SearchImagesAsync(string term, int limit = 25);
    
    // ============================================
    // 批量操作
    // ============================================
    
    /// <summary>
    /// 批量操作容器
    /// </summary>
    /// <param name="request">批量操作请求，包含容器 ID 列表和操作类型</param>
    /// <returns>批量操作结果，包含每个容器的操作结果</returns>
    Task<BatchContainerOperationResult> BatchOperationAsync(BatchContainerOperationRequest request);
}
