using System.Security.Claims;
using Microsoft.AspNetCore.OutputCaching;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 存储分析 API 端点
/// 提供磁盘状态、大文件扫描、重复文件检测、清理功能
/// </summary>
public static class StorageEndpoints
{
    /// <summary>
    /// 注册存储分析相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapStorageEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/storage")
            .WithTags("存储分析")
            .WithDescription("存储分析和清理相关接口")
            .RequireAuthorization();

        // GET /api/v1/storage/status - 获取存储状态（缓存 10 秒）
        group.MapGet("/status", GetStorageStatusAsync)
            .WithName("GetStorageStatus")
            .WithSummary("获取存储状态")
            .WithDescription("获取磁盘健康状态、容量、温度、读写速度等信息")
            .Produces<ApiResponse<StorageStatusResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(10)));

        // GET /api/v1/storage/large-files - 获取大文件列表（缓存 60 秒）
        group.MapGet("/large-files", GetLargeFilesAsync)
            .WithName("GetLargeFiles")
            .WithSummary("获取大文件列表")
            .WithDescription("扫描并列出大文件，按大小排序")
            .Produces<ApiResponse<LargeFilesResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery("minSize", "limit"));

        // GET /api/v1/storage/duplicates - 获取重复文件（缓存 120 秒，计算密集型）
        group.MapGet("/duplicates", GetDuplicateFilesAsync)
            .WithName("GetDuplicateFiles")
            .WithSummary("获取重复文件")
            .WithDescription("检测重复文件并计算可节省空间")
            .Produces<ApiResponse<DuplicatesResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(120)));

        // GET /api/v1/storage/temp-files - 获取临时文件（缓存 60 秒）
        group.MapGet("/temp-files", GetTempFilesAsync)
            .WithName("GetTempFiles")
            .WithSummary("获取临时文件")
            .WithDescription("识别临时文件和缓存文件")
            .Produces<ApiResponse<TempFilesResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(60)));

        group.MapGet("/temperature", GetTemperatureAsync)
            .WithName("GetStorageTemperature")
            .WithSummary("存储冷热分布")
            .WithDescription("按最后访问时间（未访问按创建时间）分 Hot(30天内)/Warm(30-90天)/Cold(90天以上) 三桶")
            .Produces<ApiResponse<StorageTemperatureResponse>>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(300)));

        // POST /api/v1/storage/cleanup - 执行清理（不缓存）
        group.MapPost("/cleanup", CleanupAsync)
            .WithName("CleanupStorage")
            .WithSummary("执行清理")
            .WithDescription("清理重复文件和临时文件")
            .Produces<ApiResponse<CleanupResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        return app;
    }

    /// <summary>
    /// 获取存储状态
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 22.1: 显示磁盘总容量、已用空间、可用空间、健康状态
    /// - 22.2: 显示磁盘温度和运行时间
    /// - 22.3: 显示实时读写速度
    /// </remarks>
    private static async Task<IResult> GetStorageStatusAsync(
        IStorageAnalyzerService storageAnalyzerService,
        CancellationToken ct)
    {
        var status = await storageAnalyzerService.GetStorageStatusAsync();
        return Results.Ok(ApiResponse<StorageStatusResponse>.Ok(status, "获取存储状态成功"));
    }

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 22.4: 扫描并列出大文件，按大小排序
    /// </remarks>
    private static async Task<IResult> GetLargeFilesAsync(
        IStorageAnalyzerService storageAnalyzerService,
        ClaimsPrincipal user,
        CancellationToken ct,
        long minSize = 100 * 1024 * 1024, // 默认 100MB
        int limit = 50)
    {
        // 获取当前用户 ID
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = user.IsInRole("Admin");

        // 管理员可以查看所有用户的文件，普通用户只能查看自己的
        var targetUserId = isAdmin ? null : userId;

        var result = await storageAnalyzerService.GetLargeFilesAsync(minSize, limit, targetUserId, ct);
        return Results.Ok(ApiResponse<LargeFilesResponse>.Ok(result, "获取大文件列表成功"));
    }

    /// <summary>
    /// 获取重复文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 22.5: 检测重复文件并计算可节省空间
    /// </remarks>
    private static async Task<IResult> GetDuplicateFilesAsync(
        IStorageAnalyzerService storageAnalyzerService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 获取当前用户 ID
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = user.IsInRole("Admin");

        // 管理员可以查看所有用户的文件，普通用户只能查看自己的
        var targetUserId = isAdmin ? null : userId;

        var result = await storageAnalyzerService.GetDuplicateFilesAsync(targetUserId, ct);
        return Results.Ok(ApiResponse<DuplicatesResponse>.Ok(result, "获取重复文件成功"));
    }

    /// <summary>
    /// 获取临时文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 22.6: 识别临时文件和缓存文件
    /// </remarks>
    private static async Task<IResult> GetTemperatureAsync(
        HttpContext context,
        IStorageAnalyzerService storageAnalyzerService,
        CancellationToken ct)
    {
        // 管理员可看全局，普通用户看自己的
        var userId = context.User.IsInRole("Admin")
            ? context.Request.Query["userId"].FirstOrDefault()
            : context.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);

        var result = await storageAnalyzerService.GetTemperatureReportAsync(userId, ct);
        return Results.Ok(ApiResponse<StorageTemperatureResponse>.Ok(result));
    }

    private static async Task<IResult> GetTempFilesAsync(
        HttpContext context,
        IStorageAnalyzerService storageAnalyzerService,
        CancellationToken ct)
    {
        // 管理员看全局（含系统临时目录），普通用户只看自己的存储根。
        var userId = context.User.IsInRole("Admin")
            ? null
            : context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await storageAnalyzerService.GetTempFilesAsync(userId, ct);
        return Results.Ok(ApiResponse<TempFilesResponse>.Ok(result, "获取临时文件成功"));
    }

    /// <summary>
    /// 执行清理
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 22.7: 提供一键清理功能，清理重复文件和临时文件
    /// </remarks>
    private static async Task<IResult> CleanupAsync(
        IStorageAnalyzerService storageAnalyzerService,
        ClaimsPrincipal user,
        CleanupRequest request,
        CancellationToken ct)
    {
        // 获取当前用户 ID
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        
        if (string.IsNullOrEmpty(userId))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("AUTH_UNAUTHORIZED", "未授权访问"));
        }

        var result = await storageAnalyzerService.CleanupAsync(request, userId, ct);
        
        var message = result.Success 
            ? $"清理完成，释放 {FormatBytes(result.FreedSpace)} 空间" 
            : "清理过程中出现错误";
            
        return Results.Ok(ApiResponse<CleanupResponse>.Ok(result, message));
    }

    /// <summary>
    /// 格式化字节数为可读字符串
    /// </summary>
    private static string FormatBytes(long bytes)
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
}
