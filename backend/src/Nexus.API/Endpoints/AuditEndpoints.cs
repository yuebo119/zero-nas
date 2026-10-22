using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 审计日志 API 端点
/// 提供审计日志的查询、导出和管理接口
/// </summary>
public static class AuditEndpoints
{
    /// <summary>
    /// 注册审计日志相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/audit")
            .WithTags("审计日志")
            .WithDescription("审计日志管理接口（管理员）")
            .RequireAuthorization();

        // GET /api/v1/audit/logs - 获取审计日志列表
        group.MapGet("/logs", GetAuditLogsAsync)
            .WithName("GetAuditLogs")
            .WithSummary("获取审计日志列表")
            .WithDescription("获取审计日志列表，支持按时间范围、用户、操作类型筛选")
            .Produces<ApiResponse<AuditLogListResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/logs/{id} - 获取单条审计日志
        group.MapGet("/logs/{id}", GetAuditLogByIdAsync)
            .WithName("GetAuditLogById")
            .WithSummary("获取审计日志详情")
            .WithDescription("根据 ID 获取单条审计日志的详细信息")
            .Produces<ApiResponse<AuditLogResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/logs/export - 导出审计日志
        group.MapGet("/logs/export", ExportAuditLogsAsync)
            .WithName("ExportAuditLogs")
            .WithSummary("导出审计日志")
            .WithDescription("导出审计日志为 CSV 格式，支持按时间范围、用户、操作类型筛选")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/stats - 获取审计日志统计
        group.MapGet("/stats", GetAuditStatsAsync)
            .WithName("GetAuditStats")
            .WithSummary("获取审计日志统计")
            .WithDescription("获取审计日志的统计信息，包括总数、今日数量、按类型统计等")
            .Produces<ApiResponse<AuditLogStats>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/action-types - 获取操作类型列表
        group.MapGet("/action-types", GetActionTypesAsync)
            .WithName("GetAuditActionTypes")
            .WithSummary("获取操作类型列表")
            .WithDescription("获取所有可用的审计日志操作类型")
            .Produces<ApiResponse<IEnumerable<ActionTypeInfo>>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/entity-types - 获取实体类型列表
        group.MapGet("/entity-types", GetEntityTypesAsync)
            .WithName("GetAuditEntityTypes")
            .WithSummary("获取实体类型列表")
            .WithDescription("获取所有可用的审计日志实体类型")
            .Produces<ApiResponse<IEnumerable<string>>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // GET /api/v1/audit/cleanup/settings - 获取清理设置
        group.MapGet("/cleanup/settings", GetCleanupSettingsAsync)
            .WithName("GetAuditCleanupSettings")
            .WithSummary("获取清理设置")
            .WithDescription("获取审计日志自动清理的配置")
            .Produces<ApiResponse<AuditLogCleanupSettings>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // PUT /api/v1/audit/cleanup/settings - 更新清理设置
        group.MapPut("/cleanup/settings", UpdateCleanupSettingsAsync)
            .WithName("UpdateAuditCleanupSettings")
            .WithSummary("更新清理设置")
            .WithDescription("更新审计日志自动清理的配置")
            .Produces<ApiResponse<AuditLogCleanupSettings>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/audit/cleanup - 执行清理
        group.MapPost("/cleanup", ExecuteCleanupAsync)
            .WithName("ExecuteAuditCleanup")
            .WithSummary("执行日志清理")
            .WithDescription("手动执行审计日志清理，删除超过保留期限的日志")
            .Produces<ApiResponse<CleanupResultResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        return app;
    }

    #region 端点实现

    /// <summary>
    /// 获取审计日志列表
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 15.1: 记录所有用户操作，包括登录、文件操作、设置变更
    /// - 15.2: 记录操作时间、操作用户、操作类型、操作对象、操作结果
    /// - 15.3: 能够按时间范围、用户、操作类型筛选日志
    /// </remarks>
    private static async Task<IResult> GetAuditLogsAsync(
        [AsParameters] GetAuditLogsQueryParams queryParams,
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var request = new GetAuditLogsRequest(
            UserId: queryParams.UserId,
            TargetUserId: queryParams.TargetUserId,
            Action: queryParams.Action,
            ActionCategory: queryParams.ActionCategory,
            EntityType: queryParams.EntityType,
            StartTime: queryParams.StartTime,
            EndTime: queryParams.EndTime,
            Search: queryParams.Search,
            Result: queryParams.Result,
            Page: queryParams.Page ?? 1,
            PageSize: queryParams.PageSize ?? 20
        );

        var result = await auditService.GetLogsAsync(request, ct);
        return Results.Ok(ApiResponse<AuditLogListResponse>.Ok(result, "获取审计日志成功"));
    }

    /// <summary>
    /// 获取单条审计日志
    /// </summary>
    private static async Task<IResult> GetAuditLogByIdAsync(
        string id,
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var log = await auditService.GetLogByIdAsync(id, ct);
        if (log == null)
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUDIT_LOG_NOT_FOUND", "审计日志不存在"),
                statusCode: StatusCodes.Status404NotFound);
        }

        return Results.Ok(ApiResponse<AuditLogResponse>.Ok(log, "获取审计日志成功"));
    }

    /// <summary>
    /// 导出审计日志
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 15.4: 能够导出日志为 CSV 格式
    /// </remarks>
    private static async Task<IResult> ExportAuditLogsAsync(
        [AsParameters] ExportAuditLogsQueryParams queryParams,
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var request = new ExportAuditLogsRequest(
            UserId: queryParams.UserId,
            Action: queryParams.Action,
            EntityType: queryParams.EntityType,
            StartTime: queryParams.StartTime,
            EndTime: queryParams.EndTime,
            Format: "csv"
        );

        var csvStream = await auditService.ExportToCsvAsync(request, ct);

        // 生成文件名
        var fileName = $"audit_logs_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";

        return Results.File(
            csvStream,
            contentType: "text/csv; charset=utf-8",
            fileDownloadName: fileName);
    }

    /// <summary>
    /// 获取审计日志统计
    /// </summary>
    private static async Task<IResult> GetAuditStatsAsync(
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var stats = await auditService.GetStatsAsync(ct);
        return Results.Ok(ApiResponse<AuditLogStats>.Ok(stats, "获取统计信息成功"));
    }

    /// <summary>
    /// 获取操作类型列表
    /// </summary>
    private static async Task<IResult> GetActionTypesAsync(
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var actionTypes = await auditService.GetActionTypesAsync(ct);
        return Results.Ok(ApiResponse<IEnumerable<ActionTypeInfo>>.Ok(actionTypes, "获取操作类型成功"));
    }

    /// <summary>
    /// 获取实体类型列表
    /// </summary>
    private static async Task<IResult> GetEntityTypesAsync(
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var entityTypes = await auditService.GetEntityTypesAsync(ct);
        return Results.Ok(ApiResponse<IEnumerable<string>>.Ok(entityTypes, "获取实体类型成功"));
    }

    /// <summary>
    /// 获取清理设置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 15.5: 自动清理超过保留期限的日志
    /// </remarks>
    private static async Task<IResult> GetCleanupSettingsAsync(
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        var settings = await auditService.GetCleanupSettingsAsync(ct);
        return Results.Ok(ApiResponse<AuditLogCleanupSettings>.Ok(settings, "获取清理设置成功"));
    }

    /// <summary>
    /// 更新清理设置
    /// </summary>
    private static async Task<IResult> UpdateCleanupSettingsAsync(
        UpdateAuditCleanupSettingsRequest request,
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        // 验证请求
        if (request.RetentionDays.HasValue && request.RetentionDays.Value < 1)
        {
            return Results.Json(
                ApiResponse<object>.Fail("VALIDATION_ERROR", "保留天数至少为 1 天"),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = await auditService.UpdateCleanupSettingsAsync(request, ct);
        return Results.Ok(ApiResponse<AuditLogCleanupSettings>.Ok(settings, "更新清理设置成功"));
    }

    /// <summary>
    /// 执行清理
    /// </summary>
    private static async Task<IResult> ExecuteCleanupAsync(
        [FromQuery] int? retentionDays,
        IAuditService auditService,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        // 检查管理员权限
        var permissionResult = CheckAdminPermission(user);
        if (permissionResult != null) return permissionResult;

        // 验证参数
        if (retentionDays.HasValue && retentionDays.Value < 1)
        {
            return Results.Json(
                ApiResponse<object>.Fail("VALIDATION_ERROR", "保留天数至少为 1 天"),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var deletedCount = await auditService.CleanupLogsAsync(retentionDays, ct);

        var response = new CleanupResultResponse(
            DeletedCount: deletedCount,
            CleanupTime: DateTime.UtcNow
        );

        return Results.Ok(ApiResponse<CleanupResultResponse>.Ok(response, $"清理完成，删除 {deletedCount} 条日志"));
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 检查管理员权限
    /// </summary>
    private static IResult? CheckAdminPermission(ClaimsPrincipal user)
    {
        var role = user.FindFirst(ClaimTypes.Role)?.Value;
        if (role?.ToLower() != "admin")
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);
        }
        return null;
    }

    #endregion
}

#region 查询参数类

/// <summary>
/// 获取审计日志查询参数
/// </summary>
public class GetAuditLogsQueryParams
{
    /// <summary>
    /// 操作者用户 ID 筛选
    /// </summary>
    [FromQuery(Name = "userId")]
    public string? UserId { get; set; }

    /// <summary>
    /// 目标用户 ID 筛选（被操作者）
    /// </summary>
    [FromQuery(Name = "targetUserId")]
    public string? TargetUserId { get; set; }

    /// <summary>
    /// 操作类型筛选
    /// </summary>
    [FromQuery(Name = "action")]
    public string? Action { get; set; }

    /// <summary>
    /// 操作类型分类筛选（如：权限管理、配额管理）
    /// </summary>
    [FromQuery(Name = "actionCategory")]
    public string? ActionCategory { get; set; }

    /// <summary>
    /// 实体类型筛选
    /// </summary>
    [FromQuery(Name = "entityType")]
    public string? EntityType { get; set; }

    /// <summary>
    /// 开始时间
    /// </summary>
    [FromQuery(Name = "startTime")]
    public DateTime? StartTime { get; set; }

    /// <summary>
    /// 结束时间
    /// </summary>
    [FromQuery(Name = "endTime")]
    public DateTime? EndTime { get; set; }

    /// <summary>
    /// 搜索关键词
    /// </summary>
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    /// <summary>
    /// 操作结果筛选（success, failure, partial）
    /// </summary>
    [FromQuery(Name = "result")]
    public string? Result { get; set; }

    /// <summary>
    /// 页码
    /// </summary>
    [FromQuery(Name = "page")]
    public int? Page { get; set; }

    /// <summary>
    /// 每页数量
    /// </summary>
    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; set; }
}

/// <summary>
/// 导出审计日志查询参数
/// </summary>
public class ExportAuditLogsQueryParams
{
    /// <summary>
    /// 用户 ID 筛选
    /// </summary>
    [FromQuery(Name = "userId")]
    public string? UserId { get; set; }

    /// <summary>
    /// 操作类型筛选
    /// </summary>
    [FromQuery(Name = "action")]
    public string? Action { get; set; }

    /// <summary>
    /// 实体类型筛选
    /// </summary>
    [FromQuery(Name = "entityType")]
    public string? EntityType { get; set; }

    /// <summary>
    /// 开始时间
    /// </summary>
    [FromQuery(Name = "startTime")]
    public DateTime? StartTime { get; set; }

    /// <summary>
    /// 结束时间
    /// </summary>
    [FromQuery(Name = "endTime")]
    public DateTime? EndTime { get; set; }
}

#endregion

#region 响应类

/// <summary>
/// 清理结果响应
/// </summary>
public record CleanupResultResponse(
    /// <summary>
    /// 删除的日志数量
    /// </summary>
    long DeletedCount,
    
    /// <summary>
    /// 清理时间
    /// </summary>
    DateTime CleanupTime
);

#endregion

