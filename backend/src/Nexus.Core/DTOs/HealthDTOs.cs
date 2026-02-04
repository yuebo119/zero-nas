namespace Nexus.Core.DTOs;

/// <summary>
/// 健康检查项 DTO
/// 单个健康检查的结果
/// 需求: 7.1
/// </summary>
public record HealthCheckDto
{
    /// <summary>
    /// 检查项名称
    /// </summary>
    public string Name { get; init; } = string.Empty;
    
    /// <summary>
    /// 检查状态（pass/warning/fail）
    /// </summary>
    public string Status { get; init; } = "pass";
    
    /// <summary>
    /// 状态消息
    /// </summary>
    public string Message { get; init; } = string.Empty;
    
    /// <summary>
    /// 建议操作（可选）
    /// </summary>
    public string? Suggestion { get; init; }
    
    /// <summary>
    /// 检查时间
    /// </summary>
    public DateTime CheckTime { get; init; } = DateTime.UtcNow;
    
    /// <summary>
    /// 附加数据（可选）
    /// </summary>
    public Dictionary<string, object>? Data { get; init; }
}

/// <summary>
/// 整体健康状态 DTO
/// 表示备份系统的整体运行状况
/// 需求: 7.1
/// </summary>
public record HealthStatusDto
{
    /// <summary>
    /// 整体状态（healthy/warning/error）
    /// </summary>
    public string Overall { get; init; } = "healthy";
    
    /// <summary>
    /// 各项检查结果
    /// </summary>
    public List<HealthCheckDto> Checks { get; init; } = new();
    
    /// <summary>
    /// 最后检查时间
    /// </summary>
    public DateTime LastCheckTime { get; init; } = DateTime.UtcNow;
    
    /// <summary>
    /// 健康检查摘要
    /// </summary>
    public HealthSummaryDto Summary { get; init; } = new();
}

/// <summary>
/// 健康检查摘要 DTO
/// </summary>
public record HealthSummaryDto
{
    /// <summary>
    /// 通过的检查数量
    /// </summary>
    public int PassCount { get; init; }
    
    /// <summary>
    /// 警告的检查数量
    /// </summary>
    public int WarningCount { get; init; }
    
    /// <summary>
    /// 失败的检查数量
    /// </summary>
    public int FailCount { get; init; }
    
    /// <summary>
    /// 总检查数量
    /// </summary>
    public int TotalCount { get; init; }
}

/// <summary>
/// 健康检查状态枚举
/// </summary>
public static class HealthCheckStatus
{
    public const string Pass = "pass";
    public const string Warning = "warning";
    public const string Fail = "fail";
}

/// <summary>
/// 整体健康状态枚举
/// </summary>
public static class OverallHealthStatus
{
    public const string Healthy = "healthy";
    public const string Warning = "warning";
    public const string Error = "error";
}
