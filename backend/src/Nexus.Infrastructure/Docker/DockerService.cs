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
        try
        {
            await _client.System.PingAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Docker 服务不可用");
            return false;
        }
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
    public async Task<ContainerResourceUsageDto?> GetContainerStatsAsync(string containerId)
    {
        try
        {
            var stats = await GetContainerStatsOnceAsync(containerId);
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

    private async Task<ContainerStatsResponse?> GetContainerStatsOnceAsync(string containerId)
    {
        ContainerStatsResponse? result = null;
        
        await _client.Containers.GetContainerStatsAsync(
            containerId,
            new ContainerStatsParameters { Stream = false },
            new Progress<ContainerStatsResponse>(stats => result = stats),
            CancellationToken.None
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
