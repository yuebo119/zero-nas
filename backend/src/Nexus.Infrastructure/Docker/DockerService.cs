// Nexus.Infrastructure/Docker/DockerService.cs
// Docker 管理服务实现

using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// Docker 管理服务实现
/// </summary>
public class DockerService : IDockerService, IDisposable
{
    private readonly DockerClient _client;
    private readonly ILogger<DockerService> _logger;
    private bool _disposed;

    // Docker 可用性缓存（避免 Docker 未运行时反复触发 named pipe 超时）
    private bool? _cachedAvailability;
    private DateTime _cacheExpiry = DateTime.MinValue;
    private static readonly TimeSpan UnavailableCacheDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AvailableCacheDuration = TimeSpan.FromSeconds(10);

    public DockerService(ILogger<DockerService> logger)
    {
        _logger = logger;
        
        // 根据操作系统选择 Docker 连接方式
        var dockerUri = OperatingSystem.IsWindows()
            ? new Uri("npipe://./pipe/docker_engine")
            : new Uri("unix:///var/run/docker.sock");
        
        _client = new DockerClientConfiguration(dockerUri).CreateClient();
    }

    /// <inheritdoc />
    public async Task<bool> IsDockerAvailableAsync()
    {
        // 使用缓存避免 Docker 未运行时反复触发 named pipe 超时
        if (_cachedAvailability.HasValue && DateTime.UtcNow < _cacheExpiry)
        {
            return _cachedAvailability.Value;
        }

        try
        {
            await _client.System.PingAsync();
            _cachedAvailability = true;
            _cacheExpiry = DateTime.UtcNow + AvailableCacheDuration;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Docker 服务不可用: {Message}", ex.GetType().Name);
            _cachedAvailability = false;
            _cacheExpiry = DateTime.UtcNow + UnavailableCacheDuration;
            return false;
        }
    }

    /// <inheritdoc />
    public void InvalidateAvailabilityCache()
    {
        _cachedAvailability = null;
        _cacheExpiry = DateTime.MinValue;
    }

    /// <inheritdoc />
    public async Task<DockerStatsDto> GetStatsAsync()
    {
        var containers = await _client.Containers.ListContainersAsync(
            new ContainersListParameters { All = true });
        
        var images = await _client.Images.ListImagesAsync(
            new ImagesListParameters { All = false });
        
        var running = containers.Count(c => c.State == "running");
        var paused = containers.Count(c => c.State == "paused");
        var stopped = containers.Count(c => c.State == "exited" || c.State == "created");
        var totalImageSize = images.Sum(i => i.Size);
        
        return new DockerStatsDto(
            RunningContainers: running,
            PausedContainers: paused,
            StoppedContainers: stopped,
            TotalContainers: containers.Count,
            TotalImages: images.Count,
            TotalImageSize: totalImageSize
        );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContainerDto>> GetContainersAsync(bool all = true)
    {
        var containers = await _client.Containers.ListContainersAsync(
            new ContainersListParameters { All = all });
        
        var result = new List<ContainerDto>();
        
        foreach (var container in containers)
        {
            var ports = container.Ports.Select(p => new PortMappingDto(
                PrivatePort: (int)p.PrivatePort,
                PublicPort: p.PublicPort > 0 ? (int?)p.PublicPort : null,
                Type: p.Type
            )).ToList();
            
            // 获取运行中容器的资源使用情况
            ContainerResourceUsageDto? resourceUsage = null;
            if (container.State == "running")
            {
                resourceUsage = await GetContainerStatsAsync(container.ID);
            }
            
            result.Add(new ContainerDto(
                Id: container.ID[..12], // 短 ID
                Name: container.Names.FirstOrDefault()?.TrimStart('/') ?? "unknown",
                Image: container.Image,
                ImageId: container.ImageID[..19], // sha256:xxxx
                Status: container.Status,
                State: container.State,
                Created: container.Created,
                Ports: ports,
                ResourceUsage: resourceUsage
            ));
        }
        
        return result;
    }


    /// <inheritdoc />
    public async Task<ContainerDto?> GetContainerAsync(string containerId)
    {
        try
        {
            var inspect = await _client.Containers.InspectContainerAsync(containerId);
            
            var ports = inspect.NetworkSettings.Ports
                .SelectMany(p => p.Value?.Select(b => new PortMappingDto(
                    PrivatePort: int.Parse(p.Key.Split('/')[0]),
                    PublicPort: int.TryParse(b.HostPort, out var hp) ? hp : null,
                    Type: p.Key.Split('/')[1]
                )) ?? [])
                .ToList();
            
            ContainerResourceUsageDto? resourceUsage = null;
            if (inspect.State.Running)
            {
                resourceUsage = await GetContainerStatsAsync(containerId);
            }
            
            return new ContainerDto(
                Id: inspect.ID[..12],
                Name: inspect.Name.TrimStart('/'),
                Image: inspect.Config.Image,
                ImageId: inspect.Image[..19],
                Status: inspect.State.Status,
                State: inspect.State.Running ? "running" : inspect.State.Status,
                Created: inspect.Created,
                Ports: ports,
                ResourceUsage: resourceUsage
            );
        }
        catch (DockerContainerNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ContainerDetailDto?> GetContainerDetailAsync(string containerId)
    {
        try
        {
            var inspect = await _client.Containers.InspectContainerAsync(containerId);
            
            // 构建容器配置 DTO
            var config = new ContainerConfigDto(
                Hostname: inspect.Config.Hostname ?? string.Empty,
                User: inspect.Config.User ?? string.Empty,
                WorkingDir: inspect.Config.WorkingDir ?? string.Empty,
                Entrypoint: (inspect.Config.Entrypoint ?? []).ToList().AsReadOnly(),
                Cmd: (inspect.Config.Cmd ?? []).ToList().AsReadOnly(),
                Env: (inspect.Config.Env ?? []).ToList().AsReadOnly()
            );
            
            // 构建网络设置 DTO
            var networks = new Dictionary<string, NetworkInfoDto>();
            if (inspect.NetworkSettings.Networks != null)
            {
                foreach (var (networkName, networkInfo) in inspect.NetworkSettings.Networks)
                {
                    networks[networkName] = new NetworkInfoDto(
                        NetworkId: networkInfo.NetworkID ?? string.Empty,
                        EndpointId: networkInfo.EndpointID ?? string.Empty,
                        Gateway: networkInfo.Gateway ?? string.Empty,
                        IpAddress: networkInfo.IPAddress ?? string.Empty,
                        IpPrefixLen: networkInfo.IPPrefixLen,
                        MacAddress: networkInfo.MacAddress ?? string.Empty
                    );
                }
            }
            
            // 构建端口绑定 DTO
            var ports = new Dictionary<string, IReadOnlyList<PortBindingDto>>();
            if (inspect.NetworkSettings.Ports != null)
            {
                foreach (var (portKey, bindings) in inspect.NetworkSettings.Ports)
                {
                    if (bindings != null && bindings.Count > 0)
                    {
                        ports[portKey] = bindings.Select(b => new PortBindingDto(
                            HostIp: b.HostIP ?? "0.0.0.0",
                            HostPort: b.HostPort ?? string.Empty
                        )).ToList().AsReadOnly();
                    }
                    else
                    {
                        ports[portKey] = Array.Empty<PortBindingDto>();
                    }
                }
            }
            
            var networkSettings = new NetworkSettingsDto(
                Networks: networks,
                Ports: ports
            );
            
            // 构建挂载点 DTO
            var mounts = (inspect.Mounts ?? []).Select(m => new MountDto(
                Type: m.Type ?? string.Empty,
                Source: m.Source ?? string.Empty,
                Destination: m.Destination ?? string.Empty,
                Mode: m.Mode ?? string.Empty,
                RW: m.RW
            )).ToList().AsReadOnly();
            
            // 构建主机配置 DTO
            var restartPolicy = new RestartPolicyDto(
                Name: inspect.HostConfig.RestartPolicy?.Name.ToString() ?? string.Empty,
                MaximumRetryCount: (int)(inspect.HostConfig.RestartPolicy?.MaximumRetryCount ?? 0)
            );
            
            var hostConfig = new HostConfigDto(
                Memory: inspect.HostConfig.Memory,
                MemorySwap: inspect.HostConfig.MemorySwap,
                CpuShares: inspect.HostConfig.CPUShares,
                NanoCpus: inspect.HostConfig.NanoCPUs,
                RestartPolicy: restartPolicy,
                Binds: (inspect.HostConfig.Binds ?? []).ToList().AsReadOnly(),
                NetworkMode: inspect.HostConfig.NetworkMode ?? string.Empty
            );
            
            return new ContainerDetailDto(
                Id: inspect.ID,
                Name: inspect.Name.TrimStart('/'),
                Image: inspect.Config.Image,
                ImageId: inspect.Image,
                State: inspect.State.Running ? "running" : inspect.State.Status,
                Status: inspect.State.Status,
                Created: inspect.Created,
                Config: config,
                NetworkSettings: networkSettings,
                Mounts: mounts,
                HostConfig: hostConfig
            );
        }
        catch (DockerContainerNotFoundException)
        {
            _logger.LogWarning("容器 {ContainerId} 不存在", containerId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取容器 {ContainerId} 详情失败", containerId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ContainerResourceUsageDto?> GetContainerStatsAsync(string containerId)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var stats = await GetContainerStatsOnceAsync(containerId, cts.Token);
            if (stats == null) return null;
            
            // 计算 CPU 使用率
            var cpuDelta = stats.CPUStats.CPUUsage.TotalUsage - stats.PreCPUStats.CPUUsage.TotalUsage;
            var systemDelta = stats.CPUStats.SystemUsage - stats.PreCPUStats.SystemUsage;
            var cpuPercent = systemDelta > 0 
                ? (double)cpuDelta / systemDelta * stats.CPUStats.OnlineCPUs * 100.0 
                : 0;
            
            // 计算内存使用率
            var memoryUsage = (long)stats.MemoryStats.Usage;
            var memoryLimit = (long)stats.MemoryStats.Limit;
            var memoryPercent = memoryLimit > 0 ? (double)memoryUsage / memoryLimit * 100.0 : 0;
            
            // 网络统计
            long networkRx = 0, networkTx = 0;
            if (stats.Networks != null)
            {
                foreach (var network in stats.Networks.Values)
                {
                    networkRx += (long)network.RxBytes;
                    networkTx += (long)network.TxBytes;
                }
            }
            
            return new ContainerResourceUsageDto(
                CpuPercent: Math.Round(cpuPercent, 2),
                MemoryUsage: memoryUsage,
                MemoryLimit: memoryLimit,
                MemoryPercent: Math.Round(memoryPercent, 2),
                NetworkRx: networkRx,
                NetworkTx: networkTx
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取容器 {ContainerId} 资源统计失败", containerId);
            return null;
        }
    }

    private async Task<ContainerStatsResponse?> GetContainerStatsOnceAsync(string containerId, CancellationToken ct = default)
    {
        ContainerStatsResponse? result = null;
        
        await _client.Containers.GetContainerStatsAsync(
            containerId,
            new ContainerStatsParameters { Stream = false },
            new Progress<ContainerStatsResponse>(stats => result = stats),
            ct
        );
        
        return result;
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> StartContainerAsync(string containerId)
    {
        try
        {
            var started = await _client.Containers.StartContainerAsync(
                containerId, new ContainerStartParameters());
            
            return new DockerOperationResult(
                Success: started,
                Message: started ? "容器已启动" : "容器启动失败",
                ContainerId: containerId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "启动容器 {ContainerId} 失败", containerId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> StopContainerAsync(string containerId)
    {
        try
        {
            var stopped = await _client.Containers.StopContainerAsync(
                containerId, new ContainerStopParameters { WaitBeforeKillSeconds = 10 });
            
            return new DockerOperationResult(
                Success: stopped,
                Message: stopped ? "容器已停止" : "容器停止失败",
                ContainerId: containerId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "停止容器 {ContainerId} 失败", containerId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RestartContainerAsync(string containerId)
    {
        try
        {
            await _client.Containers.RestartContainerAsync(
                containerId, new ContainerRestartParameters { WaitBeforeKillSeconds = 10 });
            
            return new DockerOperationResult(true, "容器已重启", containerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "重启容器 {ContainerId} 失败", containerId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RemoveContainerAsync(string containerId, bool force = false)
    {
        try
        {
            await _client.Containers.RemoveContainerAsync(
                containerId, new ContainerRemoveParameters { Force = force });
            
            return new DockerOperationResult(true, "容器已删除", containerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除容器 {ContainerId} 失败", containerId);
            return new DockerOperationResult(false, ex.Message);
        }
    }


    /// <inheritdoc />
    public async Task<DockerOperationResult> CreateContainerAsync(CreateContainerRequest request)
    {
        try
        {
            // 构建端口绑定
            var portBindings = new Dictionary<string, IList<PortBinding>>();
            var exposedPorts = new Dictionary<string, EmptyStruct>();
            
            if (request.Ports != null)
            {
                foreach (var port in request.Ports)
                {
                    var containerPort = $"{port.ContainerPort}/{port.Protocol}";
                    exposedPorts[containerPort] = default;
                    portBindings[containerPort] = new List<PortBinding>
                    {
                        new() { HostPort = port.HostPort.ToString() }
                    };
                }
            }
            
            // 构建卷挂载
            var binds = request.Volumes?.Select(v => 
                $"{v.HostPath}:{v.ContainerPath}{(v.ReadOnly ? ":ro" : "")}"
            ).ToList() ?? [];
            
            // 构建环境变量
            var env = request.Environment?.Select(kv => $"{kv.Key}={kv.Value}").ToList() ?? [];
            
            var createParams = new CreateContainerParameters
            {
                Name = request.Name,
                Image = request.Image,
                ExposedPorts = exposedPorts,
                Env = env,
                HostConfig = new HostConfig
                {
                    PortBindings = portBindings,
                    Binds = binds
                }
            };
            
            var response = await _client.Containers.CreateContainerAsync(createParams);
            
            // 自动启动
            if (request.AutoStart)
            {
                await _client.Containers.StartContainerAsync(
                    response.ID, new ContainerStartParameters());
            }
            
            return new DockerOperationResult(true, "容器已创建", response.ID[..12]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建容器失败: {Name}", request.Name);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<ContainerLogsDto> GetContainerLogsAsync(string containerId, int tail = 100)
    {
        try
        {
            var logs = await _client.Containers.GetContainerLogsAsync(
                containerId,
                false,
                new ContainerLogsParameters
                {
                    ShowStdout = true,
                    ShowStderr = true,
                    Tail = tail.ToString(),
                    Timestamps = true
                });
            
            // MultiplexedStream 需要特殊处理
            using var memoryStream = new MemoryStream();
            await logs.CopyOutputToAsync(null, memoryStream, memoryStream, default);
            memoryStream.Position = 0;
            using var reader = new StreamReader(memoryStream);
            var logContent = await reader.ReadToEndAsync();
            
            return new ContainerLogsDto(containerId, logContent, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取容器 {ContainerId} 日志失败", containerId);
            return new ContainerLogsDto(containerId, $"获取日志失败: {ex.Message}", DateTime.UtcNow);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageDto>> GetImagesAsync()
    {
        var images = await _client.Images.ListImagesAsync(
            new ImagesListParameters { All = false });
        
        return images.Select(i => new ImageDto(
            Id: i.ID[7..19], // 去掉 sha256: 前缀，取短 ID
            RepoTags: (i.RepoTags ?? ["<none>:<none>"]).ToList().AsReadOnly(),
            Size: i.Size,
            Created: i.Created,
            Containers: (int)i.Containers
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> PullImageAsync(PullImageRequest request)
    {
        try
        {
            var imageName = string.IsNullOrEmpty(request.Tag) || request.Tag == "latest"
                ? request.ImageName
                : $"{request.ImageName}:{request.Tag}";
            
            await _client.Images.CreateImageAsync(
                new ImagesCreateParameters
                {
                    FromImage = request.ImageName,
                    Tag = request.Tag ?? "latest"
                },
                null,
                new Progress<JSONMessage>(msg =>
                {
                    _logger.LogDebug("拉取镜像进度: {Status} {Progress}", msg.Status, msg.Progress);
                }));
            
            return new DockerOperationResult(true, $"镜像 {imageName} 拉取成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "拉取镜像 {ImageName} 失败", request.ImageName);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RemoveImageAsync(string imageId, bool force = false)
    {
        try
        {
            await _client.Images.DeleteImageAsync(
                imageId, new ImageDeleteParameters { Force = force });
            
            return new DockerOperationResult(true, "镜像已删除");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除镜像 {ImageId} 失败", imageId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> PruneImagesAsync()
    {
        try
        {
            var result = await _client.Images.PruneImagesAsync(
                new ImagesPruneParameters());
            
            var reclaimedSpace = result.SpaceReclaimed;
            var deletedCount = result.ImagesDeleted?.Count ?? 0;
            
            return new DockerOperationResult(
                true, 
                $"已清理 {deletedCount} 个未使用镜像，释放 {FormatBytes(reclaimedSpace)} 空间"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "清理未使用镜像失败");
            return new DockerOperationResult(false, ex.Message);
        }
    }

    private static string FormatBytes(ulong bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    // ============================================
    // 网络管理实现
    // ============================================

    /// <inheritdoc />
    public async Task<IReadOnlyList<NetworkDto>> GetNetworksAsync()
    {
        try
        {
            var networks = await _client.Networks.ListNetworksAsync();
            
            var result = new List<NetworkDto>();
            
            foreach (var network in networks)
            {
                // 计算连接到此网络的容器数量
                var containerCount = network.Containers?.Count ?? 0;
                
                result.Add(new NetworkDto(
                    Id: network.ID[..12], // 短 ID
                    Name: network.Name ?? string.Empty,
                    Driver: network.Driver ?? string.Empty,
                    Scope: network.Scope ?? string.Empty,
                    ContainerCount: containerCount,
                    Created: network.Created
                ));
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取网络列表失败");
            return Array.Empty<NetworkDto>();
        }
    }

    /// <inheritdoc />
    public async Task<NetworkDetailDto?> GetNetworkDetailAsync(string networkId)
    {
        try
        {
            var network = await _client.Networks.InspectNetworkAsync(networkId);
            
            // 构建 IPAM 配置
            var ipamConfigs = (network.IPAM?.Config ?? []).Select(c => new IpamPoolConfigDto(
                Subnet: c.Subnet,
                Gateway: c.Gateway,
                IpRange: c.IPRange
            )).ToList().AsReadOnly();
            
            var ipam = new IpamConfigDto(
                Driver: network.IPAM?.Driver ?? "default",
                Config: ipamConfigs
            );
            
            // 构建容器端点信息
            var containers = new Dictionary<string, ContainerEndpointDto>();
            if (network.Containers != null)
            {
                foreach (var (containerId, endpoint) in network.Containers)
                {
                    containers[containerId] = new ContainerEndpointDto(
                        Name: endpoint.Name ?? string.Empty,
                        EndpointId: endpoint.EndpointID ?? string.Empty,
                        MacAddress: endpoint.MacAddress ?? string.Empty,
                        IPv4Address: endpoint.IPv4Address ?? string.Empty,
                        IPv6Address: endpoint.IPv6Address ?? string.Empty
                    );
                }
            }
            
            return new NetworkDetailDto(
                Id: network.ID,
                Name: network.Name ?? string.Empty,
                Driver: network.Driver ?? string.Empty,
                Scope: network.Scope ?? string.Empty,
                Ipam: ipam,
                Containers: containers,
                Created: network.Created,
                Internal: network.Internal,
                Attachable: network.Attachable,
                Ingress: network.Ingress,
                Labels: (network.Labels ?? new Dictionary<string, string>()).AsReadOnly()
            );
        }
        catch (DockerNetworkNotFoundException)
        {
            _logger.LogWarning("网络 {NetworkId} 不存在", networkId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取网络 {NetworkId} 详情失败", networkId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<CreateNetworkResult> CreateNetworkAsync(CreateNetworkRequest request)
    {
        try
        {
            // 验证网络名称
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return new CreateNetworkResult(false, Message: "网络名称不能为空");
            }
            
            // 构建 IPAM 配置
            var ipamConfig = new List<IPAMConfig>();
            if (!string.IsNullOrEmpty(request.Subnet) || !string.IsNullOrEmpty(request.Gateway))
            {
                ipamConfig.Add(new IPAMConfig
                {
                    Subnet = request.Subnet,
                    Gateway = request.Gateway
                });
            }
            
            var createParams = new NetworksCreateParameters
            {
                Name = request.Name,
                Driver = request.Driver,
                Internal = request.Internal,
                Attachable = request.Attachable,
                Labels = request.Labels?.ToDictionary(kv => kv.Key, kv => kv.Value),
                IPAM = ipamConfig.Count > 0 ? new IPAM
                {
                    Driver = "default",
                    Config = ipamConfig
                } : null
            };
            
            var response = await _client.Networks.CreateNetworkAsync(createParams);
            
            _logger.LogInformation("网络 {NetworkName} 创建成功，ID: {NetworkId}", request.Name, response.ID);
            
            return new CreateNetworkResult(
                Success: true,
                NetworkId: response.ID[..12],
                Message: $"网络 {request.Name} 创建成功"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建网络 {NetworkName} 失败", request.Name);
            return new CreateNetworkResult(false, Message: ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RemoveNetworkAsync(string networkId)
    {
        try
        {
            // 先检查网络是否存在
            var network = await GetNetworkDetailAsync(networkId);
            if (network == null)
            {
                return new DockerOperationResult(false, "网络不存在");
            }
            
            // 检查是否有容器连接到此网络
            if (network.Containers.Count > 0)
            {
                return new DockerOperationResult(
                    false, 
                    $"无法删除网络：有 {network.Containers.Count} 个容器正在使用此网络"
                );
            }
            
            await _client.Networks.DeleteNetworkAsync(networkId);
            
            _logger.LogInformation("网络 {NetworkId} 删除成功", networkId);
            
            return new DockerOperationResult(true, "网络已删除");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除网络 {NetworkId} 失败", networkId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    // ============================================
    // 卷管理实现
    // ============================================

    /// <inheritdoc />
    public async Task<IReadOnlyList<VolumeDto>> GetVolumesAsync()
    {
        try
        {
            var volumesResponse = await _client.Volumes.ListAsync();
            var volumes = volumesResponse.Volumes ?? [];
            
            // 获取所有容器以检查卷使用情况
            var containers = await _client.Containers.ListContainersAsync(
                new ContainersListParameters { All = true });
            
            // 构建卷名到使用容器的映射
            var volumeUsage = new Dictionary<string, bool>();
            foreach (var container in containers)
            {
                if (container.Mounts != null)
                {
                    foreach (var mount in container.Mounts)
                    {
                        if (mount.Type == "volume" && !string.IsNullOrEmpty(mount.Name))
                        {
                            volumeUsage[mount.Name] = true;
                        }
                    }
                }
            }
            
            var result = new List<VolumeDto>();
            
            foreach (var volume in volumes)
            {
                // 尝试获取卷大小（某些驱动可能不支持）
                long size = 0;
                if (volume.Status != null && volume.Status.TryGetValue("Size", out var sizeObj))
                {
                    // Status 字典的值类型是 object，需要转换
                    if (sizeObj is string sizeStr)
                    {
                        long.TryParse(sizeStr, out size);
                    }
                    else if (sizeObj is long sizeValue)
                    {
                        size = sizeValue;
                    }
                    else if (sizeObj != null)
                    {
                        long.TryParse(sizeObj.ToString(), out size);
                    }
                }
                
                // 解析创建时间
                var created = DateTime.MinValue;
                if (!string.IsNullOrEmpty(volume.CreatedAt))
                {
                    DateTime.TryParse(volume.CreatedAt, out created);
                }
                
                var inUse = volumeUsage.ContainsKey(volume.Name ?? string.Empty);
                
                result.Add(new VolumeDto(
                    Name: volume.Name ?? string.Empty,
                    Driver: volume.Driver ?? "local",
                    Mountpoint: volume.Mountpoint ?? string.Empty,
                    Size: size,
                    Created: created,
                    InUse: inUse
                ));
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取卷列表失败");
            return Array.Empty<VolumeDto>();
        }
    }

    /// <inheritdoc />
    public async Task<VolumeDetailDto?> GetVolumeDetailAsync(string volumeName)
    {
        try
        {
            var volume = await _client.Volumes.InspectAsync(volumeName);
            
            // 获取所有容器以检查哪些容器使用了此卷
            var containers = await _client.Containers.ListContainersAsync(
                new ContainersListParameters { All = true });
            
            var usedByContainers = new List<string>();
            foreach (var container in containers)
            {
                if (container.Mounts != null)
                {
                    foreach (var mount in container.Mounts)
                    {
                        if (mount.Type == "volume" && mount.Name == volumeName)
                        {
                            var containerName = container.Names.FirstOrDefault()?.TrimStart('/') ?? container.ID[..12];
                            usedByContainers.Add(containerName);
                            break;
                        }
                    }
                }
            }
            
            // 解析创建时间
            var created = DateTime.MinValue;
            if (!string.IsNullOrEmpty(volume.CreatedAt))
            {
                DateTime.TryParse(volume.CreatedAt, out created);
            }
            
            return new VolumeDetailDto(
                Name: volume.Name ?? string.Empty,
                Driver: volume.Driver ?? "local",
                Mountpoint: volume.Mountpoint ?? string.Empty,
                Labels: (volume.Labels ?? new Dictionary<string, string>()).AsReadOnly(),
                Scope: volume.Scope ?? "local",
                Created: created,
                Options: volume.Options?.AsReadOnly(),
                UsedByContainers: usedByContainers.AsReadOnly()
            );
        }
        catch (DockerApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogWarning("卷 {VolumeName} 不存在", volumeName);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取卷 {VolumeName} 详情失败", volumeName);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<CreateVolumeResult> CreateVolumeAsync(CreateVolumeRequest request)
    {
        try
        {
            // 验证卷名称
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return new CreateVolumeResult(false, Message: "卷名称不能为空");
            }
            
            var createParams = new VolumesCreateParameters
            {
                Name = request.Name,
                Driver = request.Driver,
                Labels = request.Labels?.ToDictionary(kv => kv.Key, kv => kv.Value),
                DriverOpts = request.DriverOpts?.ToDictionary(kv => kv.Key, kv => kv.Value)
            };
            
            var response = await _client.Volumes.CreateAsync(createParams);
            
            _logger.LogInformation("卷 {VolumeName} 创建成功", request.Name);
            
            return new CreateVolumeResult(
                Success: true,
                VolumeName: response.Name,
                Message: $"卷 {request.Name} 创建成功"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建卷 {VolumeName} 失败", request.Name);
            return new CreateVolumeResult(false, Message: ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RemoveVolumeAsync(string volumeName, bool force = false)
    {
        try
        {
            // 先检查卷是否存在
            var volume = await GetVolumeDetailAsync(volumeName);
            if (volume == null)
            {
                return new DockerOperationResult(false, "卷不存在");
            }
            
            // 检查是否有容器正在使用此卷（除非强制删除）
            if (!force && volume.UsedByContainers.Count > 0)
            {
                return new DockerOperationResult(
                    false, 
                    $"无法删除卷：有 {volume.UsedByContainers.Count} 个容器正在使用此卷"
                );
            }
            
            await _client.Volumes.RemoveAsync(volumeName, force);
            
            _logger.LogInformation("卷 {VolumeName} 删除成功", volumeName);
            
            return new DockerOperationResult(true, "卷已删除");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除卷 {VolumeName} 失败", volumeName);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    // ============================================
    // 镜像搜索实现
    // ============================================

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageSearchResultDto>> SearchImagesAsync(string term, int limit = 25)
    {
        try
        {
            // 验证搜索关键词
            if (string.IsNullOrWhiteSpace(term))
            {
                _logger.LogWarning("镜像搜索关键词为空");
                return Array.Empty<ImageSearchResultDto>();
            }
            
            // 限制返回结果数量在合理范围内
            limit = Math.Clamp(limit, 1, 100);
            
            var searchParams = new ImagesSearchParameters
            {
                Term = term.Trim(),
                Limit = limit
            };
            
            var searchResults = await _client.Images.SearchImagesAsync(searchParams);
            
            var result = searchResults.Select(r => new ImageSearchResultDto(
                Name: r.Name ?? string.Empty,
                Description: r.Description ?? string.Empty,
                StarCount: (int)r.StarCount,
                IsOfficial: r.IsOfficial,
                IsAutomated: r.IsAutomated
            )).ToList();
            
            _logger.LogInformation("搜索镜像 '{Term}' 返回 {Count} 个结果", term, result.Count);
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "搜索镜像 '{Term}' 失败", term);
            return Array.Empty<ImageSearchResultDto>();
        }
    }

    // ============================================
    // 批量操作实现
    // ============================================

    /// <inheritdoc />
    public async Task<BatchContainerOperationResult> BatchOperationAsync(BatchContainerOperationRequest request)
    {
        // 验证请求参数
        if (request.ContainerIds == null || request.ContainerIds.Count == 0)
        {
            _logger.LogWarning("批量操作请求的容器 ID 列表为空");
            return new BatchContainerOperationResult(
                Success: false,
                TotalCount: 0,
                SuccessCount: 0,
                FailedCount: 0,
                Results: Array.Empty<ContainerOperationResultItem>()
            );
        }

        // 验证操作类型
        var validOperations = new[] { "start", "stop", "restart", "remove" };
        var operation = request.Operation?.ToLowerInvariant() ?? string.Empty;
        
        if (!validOperations.Contains(operation))
        {
            _logger.LogWarning("批量操作类型无效: {Operation}", request.Operation);
            return new BatchContainerOperationResult(
                Success: false,
                TotalCount: request.ContainerIds.Count,
                SuccessCount: 0,
                FailedCount: request.ContainerIds.Count,
                Results: request.ContainerIds.Select(id => new ContainerOperationResultItem(
                    ContainerId: id,
                    ContainerName: string.Empty,
                    Success: false,
                    Message: $"无效的操作类型: {request.Operation}，支持的操作: start, stop, restart, remove"
                )).ToList()
            );
        }

        _logger.LogInformation("开始批量 {Operation} 操作，共 {Count} 个容器", operation, request.ContainerIds.Count);

        var results = new List<ContainerOperationResultItem>();
        var successCount = 0;
        var failedCount = 0;

        // 并行执行操作以提高效率
        var tasks = request.ContainerIds.Select(async containerId =>
        {
            try
            {
                // 获取容器名称
                var containerName = await GetContainerNameAsync(containerId);
                
                // 执行对应操作
                DockerOperationResult operationResult = operation switch
                {
                    "start" => await StartContainerAsync(containerId),
                    "stop" => await StopContainerAsync(containerId),
                    "restart" => await RestartContainerAsync(containerId),
                    "remove" => await RemoveContainerAsync(containerId, force: false),
                    _ => new DockerOperationResult(false, $"未知操作: {operation}")
                };

                return new ContainerOperationResultItem(
                    ContainerId: containerId,
                    ContainerName: containerName,
                    Success: operationResult.Success,
                    Message: operationResult.Message
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "批量操作容器 {ContainerId} 失败", containerId);
                return new ContainerOperationResultItem(
                    ContainerId: containerId,
                    ContainerName: string.Empty,
                    Success: false,
                    Message: ex.Message
                );
            }
        });

        // 等待所有操作完成
        var operationResults = await Task.WhenAll(tasks);
        
        foreach (var result in operationResults)
        {
            results.Add(result);
            if (result.Success)
            {
                successCount++;
            }
            else
            {
                failedCount++;
            }
        }

        var overallSuccess = failedCount == 0;
        
        _logger.LogInformation(
            "批量 {Operation} 操作完成: 总计 {Total}，成功 {Success}，失败 {Failed}",
            operation, results.Count, successCount, failedCount
        );

        return new BatchContainerOperationResult(
            Success: overallSuccess,
            TotalCount: results.Count,
            SuccessCount: successCount,
            FailedCount: failedCount,
            Results: results
        );
    }

    /// <summary>
    /// 获取容器名称
    /// </summary>
    private async Task<string> GetContainerNameAsync(string containerId)
    {
        try
        {
            var inspect = await _client.Containers.InspectContainerAsync(containerId);
            return inspect.Name.TrimStart('/');
        }
        catch
        {
            return containerId;
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _client.Dispose();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
