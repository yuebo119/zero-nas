namespace Nexus.Core.DTOs;

/// <summary>
/// 审计日志响应 DTO
/// </summary>
public record AuditLogResponse(
    /// <summary>
    /// 日志 ID
    /// </summary>
    string Id,
    
    /// <summary>
    /// 操作用户 ID
    /// </summary>
    string UserId,
    
    /// <summary>
    /// 操作用户名
    /// </summary>
    string? Username,
    
    /// <summary>
    /// 操作类型
    /// </summary>
    string Action,
    
    /// <summary>
    /// 操作类型显示名称
    /// </summary>
    string ActionDisplayName,
    
    /// <summary>
    /// 操作对象类型
    /// </summary>
    string EntityType,
    
    /// <summary>
    /// 操作对象 ID
    /// </summary>
    string? EntityId,
    
    /// <summary>
    /// 操作详情
    /// </summary>
    object? Details,
    
    /// <summary>
    /// 客户端 IP 地址
    /// </summary>
    string? IpAddress,
    
    /// <summary>
    /// 客户端 User-Agent
    /// </summary>
    string? UserAgent,
    
    /// <summary>
    /// 操作结果：success, failure
    /// </summary>
    string Result,
    
    /// <summary>
    /// 创建时间
    /// </summary>
    DateTime CreatedAt
);

/// <summary>
/// 审计日志查询请求
/// </summary>
public record GetAuditLogsRequest(
    /// <summary>
    /// 用户 ID 筛选（操作者）
    /// </summary>
    string? UserId = null,
    
    /// <summary>
    /// 目标用户 ID 筛选（被操作者）
    /// </summary>
    string? TargetUserId = null,
    
    /// <summary>
    /// 操作类型筛选
    /// </summary>
    string? Action = null,
    
    /// <summary>
    /// 操作类型分类筛选（如：权限管理、配额管理）
    /// </summary>
    string? ActionCategory = null,
    
    /// <summary>
    /// 实体类型筛选
    /// </summary>
    string? EntityType = null,
    
    /// <summary>
    /// 开始时间
    /// </summary>
    DateTime? StartTime = null,
    
    /// <summary>
    /// 结束时间
    /// </summary>
    DateTime? EndTime = null,
    
    /// <summary>
    /// 搜索关键词（搜索详情）
    /// </summary>
    string? Search = null,
    
    /// <summary>
    /// 操作结果筛选（success, failure, partial）
    /// </summary>
    string? Result = null,
    
    /// <summary>
    /// 页码
    /// </summary>
    int Page = 1,
    
    /// <summary>
    /// 每页数量
    /// </summary>
    int PageSize = 20
);

/// <summary>
/// 审计日志列表响应
/// </summary>
public record AuditLogListResponse(
    /// <summary>
    /// 日志列表
    /// </summary>
    IEnumerable<AuditLogResponse> Items,
    
    /// <summary>
    /// 分页信息
    /// </summary>
    PaginationDto Pagination,
    
    /// <summary>
    /// 统计信息
    /// </summary>
    AuditLogStats? Stats = null
);

/// <summary>
/// 审计日志统计信息
/// </summary>
public record AuditLogStats(
    /// <summary>
    /// 总日志数
    /// </summary>
    long TotalCount,
    
    /// <summary>
    /// 今日日志数
    /// </summary>
    long TodayCount,
    
    /// <summary>
    /// 本周日志数
    /// </summary>
    long WeekCount,
    
    /// <summary>
    /// 按操作类型统计
    /// </summary>
    Dictionary<string, long> ByAction,
    
    /// <summary>
    /// 按实体类型统计
    /// </summary>
    Dictionary<string, long> ByEntityType
);

/// <summary>
/// 创建审计日志请求（内部使用）
/// </summary>
public record CreateAuditLogRequest(
    /// <summary>
    /// 操作用户 ID（匿名操作可为 null）
    /// </summary>
    string? UserId,
    
    /// <summary>
    /// 操作类型
    /// </summary>
    string Action,
    
    /// <summary>
    /// 操作对象类型
    /// </summary>
    string EntityType,
    
    /// <summary>
    /// 操作对象 ID
    /// </summary>
    string? EntityId = null,
    
    /// <summary>
    /// 操作详情
    /// </summary>
    object? Details = null,
    
    /// <summary>
    /// 客户端 IP 地址
    /// </summary>
    string? IpAddress = null,
    
    /// <summary>
    /// 客户端 User-Agent
    /// </summary>
    string? UserAgent = null,
    
    /// <summary>
    /// 操作结果
    /// </summary>
    string Result = "success"
);

/// <summary>
/// 审计日志导出请求
/// </summary>
public record ExportAuditLogsRequest(
    /// <summary>
    /// 用户 ID 筛选
    /// </summary>
    string? UserId = null,
    
    /// <summary>
    /// 操作类型筛选
    /// </summary>
    string? Action = null,
    
    /// <summary>
    /// 实体类型筛选
    /// </summary>
    string? EntityType = null,
    
    /// <summary>
    /// 开始时间
    /// </summary>
    DateTime? StartTime = null,
    
    /// <summary>
    /// 结束时间
    /// </summary>
    DateTime? EndTime = null,
    
    /// <summary>
    /// 导出格式：csv
    /// </summary>
    string Format = "csv"
);

/// <summary>
/// 审计日志清理设置
/// </summary>
public record AuditLogCleanupSettings(
    /// <summary>
    /// 是否启用自动清理
    /// </summary>
    bool Enabled,
    
    /// <summary>
    /// 保留天数
    /// </summary>
    int RetentionDays,
    
    /// <summary>
    /// 上次清理时间
    /// </summary>
    DateTime? LastCleanupTime,
    
    /// <summary>
    /// 上次清理数量
    /// </summary>
    long? LastCleanupCount
);

/// <summary>
/// 更新审计日志清理设置请求
/// </summary>
public record UpdateAuditCleanupSettingsRequest(
    /// <summary>
    /// 是否启用自动清理
    /// </summary>
    bool? Enabled = null,
    
    /// <summary>
    /// 保留天数
    /// </summary>
    int? RetentionDays = null
);

