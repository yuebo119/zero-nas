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
}
