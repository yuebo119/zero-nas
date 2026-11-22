using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 配额管理 API 端点
/// 提供存储配额的查询、检查和管理功能
/// </summary>
public static class QuotaEndpoints
{
    /// <summary>
    /// 注册配额管理相关的 API 端点
    /// </summary>
    public static void MapQuotaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/quota")
            .WithTags("配额管理")
            .RequireAuthorization();

        // GET /api/v1/quota/me - 获取当前用户配额
        group.MapGet("/me", GetCurrentUserQuota)
            .WithName("GetCurrentUserQuota")
            .WithSummary("获取当前用户配额")
            .WithDescription("获取当前登录用户的存储配额信息")
            .Produces<ApiResponse<UserQuotaDto>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/quota/check - 预检查上传配额
        group.MapGet("/check", PreCheckUpload)
            .WithName("PreCheckUpload")
            .WithSummary("预检查上传配额")
            .WithDescription("在上传文件前检查存储配额和单文件大小限制")
            .Produces<ApiResponse<QuotaCheckResult>>(200)
            .Produces<ApiResponse<object>>(401);

        // POST /api/v1/quota/check/batch - 批量预检查上传配额
        group.MapPost("/check/batch", BatchPreCheckUpload)
            .WithName("BatchPreCheckUpload")
            .WithSummary("批量预检查上传配额")
            .WithDescription("批量检查多个文件的上传配额")
            .Produces<ApiResponse<BatchPreCheckUploadResult>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/quota/trend - 获取存储使用趋势
        group.MapGet("/trend", GetStorageUsageTrend)
            .WithName("GetStorageUsageTrend")
            .WithSummary("获取存储使用趋势")
            .WithDescription("获取当前用户最近 30 天的存储使用趋势数据")
            .Produces<ApiResponse<IEnumerable<StorageUsageTrendDto>>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/quota/stats - 获取系统配额统计（管理员）
        group.MapGet("/stats", GetSystemQuotaStats)
            .WithName("GetSystemQuotaStats")
            .WithSummary("获取系统配额统计")
            .WithDescription("获取系统所有用户的配额使用汇总（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<SystemQuotaStatsDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403);

        // PUT /api/v1/quota/users/{userId} - 更新用户配额（管理员）
        group.MapPut("/users/{userId}", UpdateUserQuota)
            .WithName("UpdateUserQuotaByAdmin")
            .WithSummary("更新用户配额")
            .WithDescription("更新指定用户的存储配额设置（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<UserQuotaDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // GET /api/v1/quota/users/{userId} - 获取指定用户配额（管理员）
        group.MapGet("/users/{userId}", GetUserQuota)
            .WithName("GetUserQuotaByAdmin")
            .WithSummary("获取用户配额")
            .WithDescription("获取指定用户的存储配额信息（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<UserQuotaDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // GET /api/v1/quota/users/{userId}/trend - 获取指定用户存储趋势（管理员）
        group.MapGet("/users/{userId}/trend", GetUserStorageUsageTrend)
            .WithName("GetUserStorageUsageTrend")
            .WithSummary("获取用户存储趋势")
            .WithDescription("获取指定用户的存储使用趋势数据（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<IEnumerable<StorageUsageTrendDto>>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/quota/users/{userId}/recalculate - 重新计算用户存储（管理员）
        group.MapPost("/users/{userId}/recalculate", RecalculateUserStorage)
            .WithName("RecalculateUserStorage")
            .WithSummary("重新计算用户存储")
            .WithDescription("重新计算指定用户的实际存储使用量（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<UserQuotaDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // GET /api/v1/quota/warnings - 获取配额警告列表（管理员）
        group.MapGet("/warnings", GetQuotaWarnings)
            .WithName("GetQuotaWarnings")
            .WithSummary("获取配额警告列表")
            .WithDescription("获取接近或达到配额限制的用户列表（需要管理员权限）")
            .RequireAuthorization("AdminOnly")
            .Produces<ApiResponse<QuotaWarningsResponse>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403);
    }

    #region 端点处理方法

    /// <summary>
    /// 获取当前用户配额
    /// </summary>
    private static async Task<IResult> GetCurrentUserQuota(
        HttpContext httpContext,
        IQuotaService quotaService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var quota = await quotaService.GetUserQuotaAsync(userId);
        return Results.Ok(ApiResponse<UserQuotaDto>.Ok(quota));
    }

    /// <summary>
    /// 预检查上传配额
    /// </summary>
    private static async Task<IResult> PreCheckUpload(
        [FromQuery] long fileSize,
        [FromQuery] string? fileName,
        HttpContext httpContext,
        IQuotaService quotaService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (fileSize <= 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_FILE_SIZE", "文件大小必须大于 0"));
        }

        var result = await quotaService.PreCheckUploadAsync(userId, fileSize);
        
        // 如果不允许上传，返回 413 状态码
        if (!result.IsAllowed)
        {
            return Results.Json(
                ApiResponse<QuotaCheckResult>.Fail(result.ErrorCode!, result.ErrorMessage!, result),
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        return Results.Ok(ApiResponse<QuotaCheckResult>.Ok(result));
    }

    /// <summary>
    /// 批量预检查上传配额
    /// </summary>
    private static async Task<IResult> BatchPreCheckUpload(
        [FromBody] BatchPreCheckUploadRequest request,
        HttpContext httpContext,
        IQuotaService quotaService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (request.Files == null || request.Files.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", "文件列表不能为空"));
        }

        // 获取用户配额
        var quota = await quotaService.GetUserQuotaAsync(userId);
        
        var results = new List<FilePreCheckResult>();
        long totalSize = 0;

        foreach (var file in request.Files)
        {
            totalSize += file.FileSize;

            // 检查单文件限制
            var singleFileCheck = await quotaService.CheckSingleFileLimitAsync(userId, file.FileSize);
            if (!singleFileCheck.IsAllowed)
            {
                results.Add(new FilePreCheckResult(
                    FileName: file.FileName,
                    FileSize: file.FileSize,
                    IsAllowed: false,
                    ErrorCode: singleFileCheck.ErrorCode,
                    ErrorMessage: singleFileCheck.ErrorMessage
                ));
                continue;
            }

            results.Add(new FilePreCheckResult(
                FileName: file.FileName,
                FileSize: file.FileSize,
                IsAllowed: true,
                ErrorCode: null,
                ErrorMessage: null
            ));
        }

        // 检查总存储配额
        var storageCheck = await quotaService.CheckStorageQuotaAsync(userId, totalSize);
        var isAllowed = storageCheck.IsAllowed && results.All(r => r.IsAllowed);

        var response = new BatchPreCheckUploadResult(
            IsAllowed: isAllowed,
            TotalSize: totalSize,
            AvailableSpace: quota.StorageAvailable,
            Results: results
        );

        if (!isAllowed)
        {
            return Results.Json(
                ApiResponse<BatchPreCheckUploadResult>.Fail(
                    storageCheck.ErrorCode ?? "QUOTA_CHECK_FAILED",
                    storageCheck.ErrorMessage ?? "配额检查失败",
                    response),
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        return Results.Ok(ApiResponse<BatchPreCheckUploadResult>.Ok(response));
    }

    /// <summary>
    /// 获取存储使用趋势
    /// </summary>
    private static async Task<IResult> GetStorageUsageTrend(
        HttpContext httpContext,
        IQuotaService quotaService,
        [FromQuery] int days = 30)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 限制天数范围
        days = Math.Clamp(days == 0 ? 30 : days, 1, 365);

        var trend = await quotaService.GetStorageUsageTrendAsync(userId, days);
        return Results.Ok(ApiResponse<IEnumerable<StorageUsageTrendDto>>.Ok(trend));
    }

    /// <summary>
    /// 获取系统配额统计
    /// </summary>
    private static async Task<IResult> GetSystemQuotaStats(IQuotaService quotaService)
    {
        var stats = await quotaService.GetSystemQuotaStatsAsync();
        return Results.Ok(ApiResponse<SystemQuotaStatsDto>.Ok(stats));
    }

    /// <summary>
    /// 更新用户配额
    /// </summary>
    private static async Task<IResult> UpdateUserQuota(
        string userId,
        [FromBody] UpdateUserQuotaRequest request,
        HttpContext httpContext,
        IQuotaService quotaService)
    {
        var adminId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId))
        {
            return Results.Unauthorized();
        }

        await quotaService.UpdateUserQuotaAsync(adminId, userId, request);
        
        var updatedQuota = await quotaService.GetUserQuotaAsync(userId);
        return Results.Ok(ApiResponse<UserQuotaDto>.Ok(updatedQuota, "用户配额更新成功"));
    }

    /// <summary>
    /// 获取指定用户配额
    /// </summary>
    private static async Task<IResult> GetUserQuota(
        string userId,
        IQuotaService quotaService)
    {
        var quota = await quotaService.GetUserQuotaAsync(userId);
        return Results.Ok(ApiResponse<UserQuotaDto>.Ok(quota));
    }

    /// <summary>
    /// 获取指定用户存储趋势
    /// </summary>
    private static async Task<IResult> GetUserStorageUsageTrend(
        string userId,
        [FromQuery] int days,
        IQuotaService quotaService)
    {
        // 限制天数范围
        days = Math.Clamp(days == 0 ? 30 : days, 1, 365);

        var trend = await quotaService.GetStorageUsageTrendAsync(userId, days);
        return Results.Ok(ApiResponse<IEnumerable<StorageUsageTrendDto>>.Ok(trend));
    }

    /// <summary>
    /// 重新计算用户存储
    /// </summary>
    private static async Task<IResult> RecalculateUserStorage(
        string userId,
        IQuotaService quotaService)
    {
        await quotaService.RecalculateStorageUsedAsync(userId);
        
        var updatedQuota = await quotaService.GetUserQuotaAsync(userId);
        return Results.Ok(ApiResponse<UserQuotaDto>.Ok(updatedQuota, "存储使用量重新计算完成"));
    }

    /// <summary>
    /// 获取配额警告列表
    /// </summary>
    private static async Task<IResult> GetQuotaWarnings(
        [FromQuery] double? threshold,
        IQuotaService quotaService,
        IQuotaRepository quotaRepository)
    {
        var warningThreshold = threshold ?? 80.0;
        var criticalThreshold = 95.0;

        // 获取接近限制的用户
        var nearLimitQuotas = await quotaRepository.GetNearLimitQuotasAsync(warningThreshold);
        var atLimitQuotas = await quotaRepository.GetAtLimitQuotasAsync(criticalThreshold);

        var response = new QuotaWarningsResponse(
            WarningThreshold: warningThreshold,
            CriticalThreshold: criticalThreshold,
            NearLimitUsers: [.. nearLimitQuotas.Select(q => new QuotaWarningUserDto(
                UserId: q.UserId,
                StorageLimit: q.StorageLimit,
                StorageUsed: q.StorageUsed,
                UsagePercent: q.UsagePercent,
                Level: "warning"
            ))],
            AtLimitUsers: [.. atLimitQuotas.Select(q => new QuotaWarningUserDto(
                UserId: q.UserId,
                StorageLimit: q.StorageLimit,
                StorageUsed: q.StorageUsed,
                UsagePercent: q.UsagePercent,
                Level: "critical"
            ))]
        );

        return Results.Ok(ApiResponse<QuotaWarningsResponse>.Ok(response));
    }

    #endregion
}

#region 响应 DTO

/// <summary>
/// 配额警告响应
/// </summary>
public record QuotaWarningsResponse(
    double WarningThreshold,
    double CriticalThreshold,
    List<QuotaWarningUserDto> NearLimitUsers,
    List<QuotaWarningUserDto> AtLimitUsers
);

/// <summary>
/// 配额警告用户信息
/// </summary>
public record QuotaWarningUserDto(
    string UserId,
    long StorageLimit,
    long StorageUsed,
    double UsagePercent,
    string Level
);

#endregion
