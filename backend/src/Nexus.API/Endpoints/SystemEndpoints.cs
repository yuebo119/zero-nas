using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Serilog;

namespace Nexus.API.Endpoints;

/// <summary>
/// 系统状态 API 端点
/// 提供系统状态和统计信息
/// </summary>
public static class SystemEndpoints
{
    /// <summary>
    /// 注册系统状态相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/system")
            .WithTags("系统状态")
            .WithDescription("系统状态和统计信息相关接口")
            .RequireAuthorization();

        // GET /api/v1/system/status - 获取系统状态（缓存 5 秒）
        group.MapGet("/status", GetSystemStatusAsync)
            .WithName("GetSystemStatus")
            .WithSummary("获取系统状态")
            .WithDescription("获取系统版本、运行时间、健康状态、组件状态（数据库、存储、AI服务）以及资源使用情况（CPU、内存、磁盘、网络）")
            .Produces<ApiResponse<SystemStatusResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(5)));

        // GET /api/v1/system/stats - 获取系统统计（缓存 30 秒）
        group.MapGet("/stats", GetSystemStatsAsync)
            .WithName("GetSystemStats")
            .WithSummary("获取系统统计")
            .WithDescription("获取用户数、文件数、存储统计等信息")
            .Produces<ApiResponse<SystemStatsResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(30)));

        // GET /api/v1/system/storage-distribution - 获取存储分布（缓存 60 秒）
        group.MapGet("/storage-distribution", GetStorageDistributionAsync)
            .WithName("GetStorageDistribution")
            .WithSummary("获取存储分布")
            .WithDescription("获取各类型文件（图片、视频、文档、其他）的存储占用和百分比")
            .Produces<ApiResponse<StorageDistributionResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(60)));

        // GET /api/v1/system/activities - 获取最近活动（缓存 10 秒）
        group.MapGet("/activities", GetRecentActivitiesAsync)
            .WithName("GetRecentActivities")
            .WithSummary("获取最近活动")
            .WithDescription("获取最近的系统活动列表，包括文件上传、文件夹创建等操作")
            .Produces<ApiResponse<RecentActivity[]>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(10)));

        // POST /api/v1/system/client-errors - 接收前端错误上报
        group.MapPost("/client-errors", ReceiveClientErrorAsync)
            .WithName("ReceiveClientError")
            .WithSummary("接收前端错误上报")
            .WithDescription("前端通过 sendBeacon/fetch 上报运行时错误，记录到服务端日志")
            .AllowAnonymous()
            .RequireRateLimiting("anonymous")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }

    /// <summary>
    /// 获取系统状态
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 1.1: 返回完整的系统资源数据（CPU、内存、磁盘、网络使用率）
    /// - 1.2: 返回系统组件状态（数据库、存储、AI服务）
    /// - 1.3: 返回系统版本和运行时间
    /// - 1.4: 返回整体健康状态（healthy/warning/error）
    /// </remarks>
    private static async Task<IResult> GetSystemStatusAsync(ISystemService systemService)
    {
        var status = await systemService.GetSystemStatusAsync();
        return Results.Ok(ApiResponse<SystemStatusResponse>.Ok(status, "获取系统状态成功"));
    }

    /// <summary>
    /// 获取系统统计
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 6.2: 返回用户数、文件数、存储统计
    /// </remarks>
    private static async Task<IResult> GetSystemStatsAsync(ISystemService systemService)
    {
        var stats = await systemService.GetSystemStatsAsync();
        return Results.Ok(ApiResponse<SystemStatsResponse>.Ok(stats, "获取系统统计成功"));
    }

    /// <summary>
    /// 获取存储分布
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 1.5: 返回真实的文件类型分布数据
    /// - 返回图片、视频、文档、其他类型的存储占用和百分比
    /// </remarks>
    private static async Task<IResult> GetStorageDistributionAsync(ISystemService systemService)
    {
        var distribution = await systemService.GetStorageDistributionAsync();
        return Results.Ok(ApiResponse<StorageDistributionResponse>.Ok(distribution, "获取存储分布成功"));
    }

    /// <summary>
    /// 获取最近活动
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 返回最近的系统活动列表
    /// </remarks>
    private static async Task<IResult> GetRecentActivitiesAsync(
        [FromQuery] int? limit,
        ISystemService systemService)
    {
        var activities = await systemService.GetRecentActivitiesAsync(limit ?? 10);
        return Results.Ok(ApiResponse<RecentActivity[]>.Ok(activities, "获取最近活动成功"));
    }

    /// <summary>
    /// 接收前端错误上报
    /// </summary>
    private static async Task<IResult> ReceiveClientErrorAsync(HttpRequest request)
    {
        try
        {
            // 异步读取并限制 8KB：原实现用 ReadToEndAsync().GetAwaiter().GetResult()
            // 在请求线程上同步阻塞，且没有长度上限（只有读完之后才比较）。
            using var reader = new StreamReader(request.Body);
            var buffer = new char[8192];
            var read = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                return Results.NoContent();
            }

            var body = new string(buffer, 0, read);
            if (string.IsNullOrWhiteSpace(body))
            {
                return Results.NoContent();
            }

            Log.Warning("前端错误上报: {ClientError}", body);
        }
        catch
        {
            // 错误上报端点静默失败
        }

        return Results.NoContent();
    }
}
