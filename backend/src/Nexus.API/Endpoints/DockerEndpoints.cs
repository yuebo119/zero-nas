// Nexus.API/Endpoints/DockerEndpoints.cs
// Docker 管理 API 端点

using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// Docker 管理 API 端点
/// </summary>
public static class DockerEndpoints
{
    public static void MapDockerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/docker")
            .WithTags("Docker")
            .RequireAuthorization("AdminOnly");

        // 检查 Docker 是否可用
        group.MapGet("/status", GetDockerStatus)
            .WithName("GetDockerStatus")
            .WithSummary("检查 Docker 服务状态");

        // 获取 Docker 统计概览
        group.MapGet("/stats", GetDockerStats)
            .WithName("GetDockerStats")
            .WithSummary("获取 Docker 统计概览");

        // 容器管理
        group.MapGet("/containers", GetContainers)
            .WithName("GetContainers")
            .WithSummary("获取容器列表");

        group.MapGet("/containers/{id}", GetContainer)
            .WithName("GetContainer")
            .WithSummary("获取容器详情");

        group.MapGet("/containers/{id}/detail", GetContainerDetail)
            .WithName("GetContainerDetail")
            .WithSummary("获取容器完整详情（包含配置、网络、挂载等信息）");

        group.MapGet("/containers/{id}/stats", GetContainerStats)
            .WithName("GetContainerStats")
            .WithSummary("获取容器资源使用情况");

        group.MapGet("/containers/{id}/logs", GetContainerLogs)
            .WithName("GetContainerLogs")
            .WithSummary("获取容器日志");

        group.MapPost("/containers", CreateContainer)
            .WithName("CreateContainer")
            .WithSummary("创建容器");

        group.MapPost("/containers/{id}/start", StartContainer)
            .WithName("StartContainer")
            .WithSummary("启动容器");

        group.MapPost("/containers/{id}/stop", StopContainer)
            .WithName("StopContainer")
            .WithSummary("停止容器");

        group.MapPost("/containers/{id}/restart", RestartContainer)
            .WithName("RestartContainer")
            .WithSummary("重启容器");

        group.MapDelete("/containers/{id}", RemoveContainer)
            .WithName("RemoveContainer")
            .WithSummary("删除容器");

        // 镜像管理
        group.MapGet("/images", GetImages)
            .WithName("GetImages")
            .WithSummary("获取镜像列表");

        group.MapPost("/images/pull", PullImage)
            .WithName("PullImage")
            .WithSummary("拉取镜像");

        group.MapDelete("/images/{id}", RemoveImage)
            .WithName("RemoveImage")
            .WithSummary("删除镜像");

        group.MapPost("/images/prune", PruneImages)
            .WithName("PruneImages")
            .WithSummary("清理未使用的镜像");

        group.MapGet("/images/search", SearchImages)
            .WithName("SearchImages")
            .WithSummary("搜索 Docker Hub 镜像");

        // 网络管理
        group.MapGet("/networks", GetNetworks)
            .WithName("GetNetworks")
            .WithSummary("获取网络列表");

        group.MapGet("/networks/{id}", GetNetworkDetail)
            .WithName("GetNetworkDetail")
            .WithSummary("获取网络详情");

        group.MapPost("/networks", CreateNetwork)
            .WithName("CreateNetwork")
            .WithSummary("创建网络");

        group.MapDelete("/networks/{id}", RemoveNetwork)
            .WithName("RemoveNetwork")
            .WithSummary("删除网络");

        // 卷管理
        group.MapGet("/volumes", GetVolumes)
            .WithName("GetVolumes")
            .WithSummary("获取卷列表");

        group.MapGet("/volumes/{name}", GetVolumeDetail)
            .WithName("GetVolumeDetail")
            .WithSummary("获取卷详情");

        group.MapPost("/volumes", CreateVolume)
            .WithName("CreateVolume")
            .WithSummary("创建卷");

        group.MapDelete("/volumes/{name}", RemoveVolume)
            .WithName("RemoveVolume")
            .WithSummary("删除卷");

        // 批量操作
        group.MapPost("/containers/batch", BatchContainerOperation)
            .WithName("BatchContainerOperation")
            .WithSummary("批量操作容器（启动/停止/重启/删除）");
    }

    private static async Task<IResult> GetDockerStatus(IDockerService dockerService)
    {
        var available = await dockerService.IsDockerAvailableAsync();
        return Results.Ok(new { available, message = available ? "Docker 服务正常" : "Docker 服务不可用" });
    }

    private static async Task<IResult> GetDockerStats(IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var stats = await dockerService.GetStatsAsync();
        return Results.Ok(stats);
    }

    private static async Task<IResult> GetContainers(
        IDockerService dockerService,
        [FromQuery] bool all = true)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var containers = await dockerService.GetContainersAsync(all);
        return Results.Ok(containers);
    }

    private static async Task<IResult> GetContainer(
        string id,
        IDockerService dockerService)
    {
        var container = await dockerService.GetContainerAsync(id);
        return container != null 
            ? Results.Ok(container) 
            : Results.NotFound(new { error = "容器不存在" });
    }

    private static async Task<IResult> GetContainerDetail(
        string id,
        IDockerService dockerService)
    {
        var detail = await dockerService.GetContainerDetailAsync(id);
        return detail != null 
            ? Results.Ok(detail) 
            : Results.NotFound(new { error = "容器不存在" });
    }

    private static async Task<IResult> GetContainerStats(
        string id,
        IDockerService dockerService)
    {
        var stats = await dockerService.GetContainerStatsAsync(id);
        return stats != null 
            ? Results.Ok(stats) 
            : Results.NotFound(new { error = "容器不存在或未运行" });
    }

    private static async Task<IResult> GetContainerLogs(
        string id,
        IDockerService dockerService,
        [FromQuery] int tail = 100)
    {
        var logs = await dockerService.GetContainerLogsAsync(id, tail);
        return Results.Ok(logs);
    }

    private static async Task<IResult> CreateContainer(
        CreateContainerRequest request,
        IDockerService dockerService)
    {
        var result = await dockerService.CreateContainerAsync(request);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> StartContainer(
        string id,
        IDockerService dockerService)
    {
        var result = await dockerService.StartContainerAsync(id);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> StopContainer(
        string id,
        IDockerService dockerService)
    {
        var result = await dockerService.StopContainerAsync(id);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RestartContainer(
        string id,
        IDockerService dockerService)
    {
        var result = await dockerService.RestartContainerAsync(id);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RemoveContainer(
        string id,
        IDockerService dockerService,
        [FromQuery] bool force = false)
    {
        var result = await dockerService.RemoveContainerAsync(id, force);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> GetImages(IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var images = await dockerService.GetImagesAsync();
        return Results.Ok(images);
    }

    private static async Task<IResult> PullImage(
        PullImageRequest request,
        IDockerService dockerService)
    {
        var result = await dockerService.PullImageAsync(request);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RemoveImage(
        string id,
        IDockerService dockerService,
        [FromQuery] bool force = false)
    {
        var result = await dockerService.RemoveImageAsync(id, force);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> PruneImages(IDockerService dockerService)
    {
        var result = await dockerService.PruneImagesAsync();
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> SearchImages(
        IDockerService dockerService,
        [FromQuery] string term,
        [FromQuery] int limit = 25)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        if (string.IsNullOrWhiteSpace(term))
        {
            return Results.BadRequest(new { error = "搜索关键词不能为空" });
        }
        
        var results = await dockerService.SearchImagesAsync(term, limit);
        return Results.Ok(results);
    }

    // ============================================
    // 网络管理端点
    // ============================================

    private static async Task<IResult> GetNetworks(IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var networks = await dockerService.GetNetworksAsync();
        return Results.Ok(networks);
    }

    private static async Task<IResult> GetNetworkDetail(
        string id,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var network = await dockerService.GetNetworkDetailAsync(id);
        return network != null 
            ? Results.Ok(network) 
            : Results.NotFound(new { error = "网络不存在" });
    }

    private static async Task<IResult> CreateNetwork(
        CreateNetworkRequest request,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var result = await dockerService.CreateNetworkAsync(request);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RemoveNetwork(
        string id,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var result = await dockerService.RemoveNetworkAsync(id);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    // ============================================
    // 卷管理端点
    // ============================================

    private static async Task<IResult> GetVolumes(IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var volumes = await dockerService.GetVolumesAsync();
        return Results.Ok(volumes);
    }

    private static async Task<IResult> GetVolumeDetail(
        string name,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var volume = await dockerService.GetVolumeDetailAsync(name);
        return volume != null 
            ? Results.Ok(volume) 
            : Results.NotFound(new { error = "卷不存在" });
    }

    private static async Task<IResult> CreateVolume(
        CreateVolumeRequest request,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var result = await dockerService.CreateVolumeAsync(request);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    private static async Task<IResult> RemoveVolume(
        string name,
        IDockerService dockerService,
        [FromQuery] bool force = false)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        var result = await dockerService.RemoveVolumeAsync(name, force);
        return result.Success 
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }

    // ============================================
    // 批量操作端点
    // ============================================

    private static async Task<IResult> BatchContainerOperation(
        BatchContainerOperationRequest request,
        IDockerService dockerService)
    {
        if (!await dockerService.IsDockerAvailableAsync())
        {
            return Results.BadRequest(new { error = "Docker 服务不可用" });
        }
        
        // 验证请求参数
        if (request.ContainerIds == null || request.ContainerIds.Count == 0)
        {
            return Results.BadRequest(new { error = "容器 ID 列表不能为空" });
        }
        
        // 验证操作类型
        var validOperations = new[] { "start", "stop", "restart", "remove" };
        if (string.IsNullOrWhiteSpace(request.Operation) || 
            !validOperations.Contains(request.Operation.ToLowerInvariant()))
        {
            return Results.BadRequest(new { error = $"无效的操作类型，支持的操作: {string.Join(", ", validOperations)}" });
        }
        
        var result = await dockerService.BatchOperationAsync(request);
        
        // 如果全部失败，返回 BadRequest；否则返回 Ok（即使部分失败）
        return result.SuccessCount > 0 || result.TotalCount == 0
            ? Results.Ok(result) 
            : Results.BadRequest(result);
    }
}
