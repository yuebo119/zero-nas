// Nexus.API/Endpoints/DockerEndpoints.cs
// Docker 管理 API 端点

using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Shared.Constants;

namespace Nexus.API.Endpoints;

/// <summary>
/// Docker 管理 API 端点
/// </summary>
public static class DockerEndpoints
{
    public static void MapDockerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/docker")
            .WithTags("Docker 容器")
            .WithDescription("Docker 容器和镜像的管理、监控和操作")
            .RequireAuthorization("AdminOnly");

        // 检查 Docker 是否可用
        group.MapGet("/status", GetDockerStatus)
            .WithName("GetDockerStatus")
            .WithSummary("检查 Docker 服务状态")
            .WithDescription("检查 Docker 守护进程是否可用并返回连接状态")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(5)));

        // 获取 Docker 统计概览
        group.MapGet("/stats", GetDockerStats)
            .WithName("GetDockerStats")
            .WithSummary("获取 Docker 统计概览")
            .WithDescription("获取容器、镜像、网络、卷的数量统计和资源使用概览")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(10)));

        // 容器管理
        group.MapGet("/containers", GetContainers)
            .WithName("GetContainers")
            .WithSummary("获取容器列表")
            .WithDescription("获取所有 Docker 容器的列表，包括运行和停止状态");

        group.MapGet("/containers/{id}", GetContainer)
            .WithName("GetContainer")
            .WithSummary("获取容器详情")
            .WithDescription("获取指定容器的基本信息和运行状态");

        group.MapGet("/containers/{id}/detail", GetContainerDetail)
            .WithName("GetContainerDetail")
            .WithSummary("获取容器完整详情")
            .WithDescription("获取容器的完整配置信息，包括网络、挂载、环境变量等");

        group.MapGet("/containers/{id}/stats", GetContainerStats)
            .WithName("GetContainerStats")
            .WithSummary("获取容器资源使用情况")
            .WithDescription("获取容器的 CPU、内存、网络 IO 等实时资源统计");

        group.MapGet("/containers/{id}/logs", GetContainerLogs)
            .WithName("GetContainerLogs")
            .WithSummary("获取容器日志")
            .WithDescription("获取容器的标准输出和错误日志，支持行数限制");

        group.MapPost("/containers", CreateContainer)
            .WithName("CreateContainer")
            .WithSummary("创建容器")
            .WithDescription("根据配置创建新的 Docker 容器");

        group.MapPost("/containers/{id}/start", StartContainer)
            .WithName("StartContainer")
            .WithSummary("启动容器")
            .WithDescription("启动指定的已停止容器");

        group.MapPost("/containers/{id}/stop", StopContainer)
            .WithName("StopContainer")
            .WithSummary("停止容器")
            .WithDescription("优雅停止指定的运行中容器");

        group.MapPost("/containers/{id}/restart", RestartContainer)
            .WithName("RestartContainer")
            .WithSummary("重启容器")
            .WithDescription("重新启动指定的容器");

        group.MapDelete("/containers/{id}", RemoveContainer)
            .WithName("RemoveContainer")
            .WithSummary("删除容器")
            .WithDescription("删除指定的容器，必须先停止容器");

        // 镜像管理
        group.MapGet("/images", GetImages)
            .WithName("GetImages")
            .WithSummary("获取镜像列表")
            .WithDescription("获取本地所有 Docker 镜像的列表");

        group.MapPost("/images/pull", PullImage)
            .WithName("PullImage")
            .WithSummary("拉取镜像")
            .WithDescription("从 Docker Hub 或私有仓库拉取指定镜像");

        group.MapDelete("/images/{id}", RemoveImage)
            .WithName("RemoveImage")
            .WithSummary("删除镜像")
            .WithDescription("删除指定的本地镜像");

        group.MapPost("/images/prune", PruneImages)
            .WithName("PruneImages")
            .WithSummary("清理未使用的镜像")
            .WithDescription("清理所有未被容器引用的悬空镜像，释放磁盘空间");

        group.MapGet("/images/search", SearchImages)
            .WithName("SearchImages")
            .WithSummary("搜索 Docker Hub 镜像")
            .WithDescription("在 Docker Hub 上搜索可用的镜像");

        // 网络管理
        group.MapGet("/networks", GetNetworks)
            .WithName("GetNetworks")
            .WithSummary("获取网络列表")
            .WithDescription("获取所有 Docker 网络的列表");

        group.MapGet("/networks/{id}", GetNetworkDetail)
            .WithName("GetNetworkDetail")
            .WithSummary("获取网络详情")
            .WithDescription("获取指定 Docker 网络的详细配置和关联容器");

        group.MapPost("/networks", CreateNetwork)
            .WithName("CreateNetwork")
            .WithSummary("创建网络")
            .WithDescription("创建新的 Docker 网络");

        group.MapDelete("/networks/{id}", RemoveNetwork)
            .WithName("RemoveNetwork")
            .WithSummary("删除网络")
            .WithDescription("删除指定的 Docker 网络");

        // 卷管理
        group.MapGet("/volumes", GetVolumes)
            .WithName("GetVolumes")
            .WithSummary("获取卷列表")
            .WithDescription("获取所有 Docker 卷的列表");

        group.MapGet("/volumes/{name}", GetVolumeDetail)
            .WithName("GetVolumeDetail")
            .WithSummary("获取卷详情")
            .WithDescription("获取指定 Docker 卷的详细信息");

        group.MapPost("/volumes", CreateVolume)
            .WithName("CreateVolume")
            .WithSummary("创建卷")
            .WithDescription("创建新的 Docker 卷");

        group.MapDelete("/volumes/{name}", RemoveVolume)
            .WithName("RemoveVolume")
            .WithSummary("删除卷")
            .WithDescription("删除指定的 Docker 卷");

        // 批量操作
        group.MapPost("/containers/batch", BatchContainerOperation)
            .WithName("BatchContainerOperation")
            .WithSummary("批量操作容器")
            .WithDescription("对多个容器执行批量操作（启动/停止/重启/删除）");

        // Docker 服务管理
        group.MapGet("/service/info", GetDockerServiceInfo)
            .WithName("GetDockerServiceInfo")
            .WithSummary("获取 Docker 服务详细信息")
            .WithDescription("获取 Docker 守护进程的版本、平台、运行时探测与安装进度等详细信息");

        group.MapPost("/service/start", StartDockerService)
            .WithName("StartDockerService")
            .WithSummary("启动 Docker 服务")
            .WithDescription("尝试启动 Docker 守护进程服务（兼容 Windows/Linux/macOS）");

        // 容器运行时探测与安装（跨平台检测 Docker / WSL+wslc）
        group.MapGet("/runtime", GetContainerRuntimeInfo)
            .WithName("GetContainerRuntimeInfo")
            .WithSummary("探测容器运行时")
            .WithDescription("按操作系统探测本机 Docker 与 WSL/wslc 容器支持状态，并返回权威来源安装选项");

        group.MapGet("/runtime/install/progress", GetRuntimeInstallProgress)
            .WithName("GetRuntimeInstallProgress")
            .WithSummary("获取容器运行时安装进度")
            .WithDescription("读取当前/最近一次 Docker 或 WSL/wslc 安装的下载、安装、校验进度");

        group.MapPost("/runtime/install", StartRuntimeInstall)
            .WithName("StartRuntimeInstall")
            .WithSummary("下载安装容器运行时（管理员）")
            .WithDescription("从权威来源下载并安装 Docker Desktop / Docker Engine，或在 Windows 更新 WSL 以启用 wslc");

        group.MapPost("/runtime/install/cancel", CancelRuntimeInstall)
            .WithName("CancelRuntimeInstall")
            .WithSummary("取消容器运行时安装（管理员）");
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

    private static async Task<IResult> GetDockerServiceInfo(
        IContainerRuntimeService runtimeService,
        CancellationToken ct)
    {
        var runtime = await runtimeService.GetRuntimeInfoAsync(ct);
        var available = runtime.DockerManagerAvailable;

        return Results.Ok(ApiResponse<object>.Ok(new
        {
            available,
            platform = runtime.Platform,
            version = runtime.Docker.Version,
            status = available ? "running" : "stopped",
            runtime,
            installProgress = runtimeService.GetInstallProgress()
        }));
    }

    private static async Task<IResult> GetContainerRuntimeInfo(
        IContainerRuntimeService runtimeService,
        CancellationToken ct)
    {
        var runtime = await runtimeService.GetRuntimeInfoAsync(ct);
        return Results.Ok(ApiResponse<ContainerRuntimeInfoDto>.Ok(runtime));
    }

    private static IResult GetRuntimeInstallProgress(IContainerRuntimeService runtimeService)
    {
        return Results.Ok(ApiResponse<RuntimeInstallProgressDto>.Ok(runtimeService.GetInstallProgress()));
    }

    private static async Task<IResult> StartRuntimeInstall(
        [FromBody] StartRuntimeInstallRequest? request,
        IContainerRuntimeService runtimeService,
        CancellationToken ct)
    {
        try
        {
            var progress = await runtimeService.StartInstallAsync(request?.Runtime ?? string.Empty, ct);
            return Results.Ok(ApiResponse<RuntimeInstallProgressDto>.Ok(progress, "容器运行时安装已开始"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidArgument, ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidOperation, ex.Message));
        }
    }

    private static async Task<IResult> CancelRuntimeInstall(
        IContainerRuntimeService runtimeService,
        CancellationToken ct)
    {
        var progress = await runtimeService.CancelInstallAsync(ct);
        return Results.Ok(ApiResponse<RuntimeInstallProgressDto>.Ok(progress, "已请求取消容器运行时安装"));
    }

    private static async Task<IResult> StartDockerService(
        IDockerService dockerService,
        IContainerRuntimeService runtimeService,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("DockerService");

        try
        {
            System.Diagnostics.Process process;

            if (OperatingSystem.IsWindows())
            {
                // Windows: 尝试启动 Docker Desktop
                var dockerDesktopPath = FindDockerDesktopPath();
                if (dockerDesktopPath == null)
                {
                    var runtimeInfo = await runtimeService.GetRuntimeInfoAsync();
                    var hint = runtimeInfo.Wslc.Installed
                        ? $"未找到 Docker Desktop（当前检测到 wslc {runtimeInfo.Wslc.Version ?? "unknown"}，"
                          + "但 wslc 不提供 Docker Engine API）；请通过运行时安装功能从 Docker 官方源安装 Docker Desktop"
                        : "未找到 Docker Desktop，请通过运行时安装功能从 Docker 官方源安装 Docker Desktop";
                    return Results.Ok(ApiResponse<object>.Fail("NOT_FOUND", hint));
                }

                process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = dockerDesktopPath,
                        UseShellExecute = true,
                        CreateNoWindow = false,
                    }
                };
                process.Start();
                logger.LogInformation("已启动 Docker Desktop: {Path}", dockerDesktopPath);
            }
            else if (OperatingSystem.IsMacOS())
            {
                process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "open",
                        ArgumentList = { "-a", "Docker" },
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    }
                };
                process.Start();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0)
                {
                    return Results.Ok(ApiResponse<object>.Fail("START_FAILED",
                        "启动 Docker Desktop 失败，请手动从应用程序中启动 Docker"));
                }

                logger.LogInformation("已通过 open -a Docker 启动 Docker Desktop");
            }
            else
            {
                // Linux: 使用 systemctl 启动 docker 服务
                process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "systemctl",
                        ArgumentList = { "start", "docker" },
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    }
                };
                process.Start();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0)
                {
                    var stderr = await process.StandardError.ReadToEndAsync();
                    logger.LogWarning("systemctl start docker 失败: {Error}", stderr);
                    return Results.Ok(ApiResponse<object>.Fail("START_FAILED",
                        $"启动 Docker 服务失败: {stderr.Trim()}"));
                }

                logger.LogInformation("已通过 systemctl 启动 Docker 服务");
            }

            // 等待 Docker 就绪（最多 30 秒）：使用 DockerService 探测，不依赖外部 docker CLI
            for (var i = 0; i < 15; i++)
            {
                await Task.Delay(2000);
                try
                {
                    dockerService.InvalidateAvailabilityCache();
                    if (await dockerService.IsDockerAvailableAsync())
                    {
                        return Results.Ok(ApiResponse<object>.Ok(new { started = true }, "Docker 服务已启动"));
                    }
                }
                catch
                {
                    // 继续等待
                }
            }

            // Docker 仍在启动中，也清除缓存以便前端轮询时能尽快检测到
            dockerService.InvalidateAvailabilityCache();
            return Results.Ok(ApiResponse<object>.Ok(new { started = false },
                "Docker 服务启动中，请稍后刷新页面检查状态"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "启动 Docker 服务失败");
            return Results.Ok(ApiResponse<object>.Fail("START_FAILED",
                $"启动 Docker 服务失败: {ex.Message}"));
        }
    }

    /// <summary>
    /// 在 Windows 上查找 Docker Desktop 可执行文件路径
    /// </summary>
    private static string? FindDockerDesktopPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "Docker Desktop.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Docker", "Docker", "Docker Desktop.exe"),
            Path.Combine(localAppData, "Docker", "Docker Desktop.exe"),
            Path.Combine(localAppData, "Programs", "DockerDesktop", "Docker Desktop.exe"),
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}
