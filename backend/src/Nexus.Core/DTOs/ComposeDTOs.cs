// Nexus.Core/DTOs/ComposeDTOs.cs
// Docker Compose 管理相关数据传输对象

namespace Nexus.Core.DTOs;

// ============================================
// 项目相关 DTO
// ============================================

/// <summary>
/// Compose 项目列表项 DTO
/// </summary>
public record ComposeProjectDto(
    string Id,
    string Name,
    string? Description,
    string Status,
    int ServiceCount,
    int RunningServiceCount,
    int CurrentVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastDeployedAt
);

/// <summary>
/// Compose 项目详情 DTO
/// </summary>
public record ComposeProjectDetailDto(
    string Id,
    string Name,
    string? Description,
    string ComposeContent,
    string Status,
    int CurrentVersion,
    IReadOnlyList<ComposeServiceDto> Services,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastDeployedAt
);

/// <summary>
/// 创建 Compose 项目请求
/// </summary>
public record CreateComposeProjectRequest(
    string? Name,
    string? Description,
    string ComposeContent,
    IReadOnlyList<ComposeEnvVarDto>? Environment = null
);

/// <summary>
/// 更新 Compose 项目请求
/// </summary>
public record UpdateComposeProjectRequest(
    string? Name,
    string? Description,
    string? ComposeContent
);

// ============================================
// 服务相关 DTO
// ============================================

/// <summary>
/// Compose 服务状态 DTO
/// </summary>
public record ComposeServiceDto(
    string Name,
    string Image,
    string Status,
    int Replicas,
    int RunningReplicas,
    IReadOnlyList<string> Ports,
    double? CpuPercent,
    long? MemoryUsage
);

/// <summary>
/// 服务日志 DTO
/// </summary>
public record ComposeServiceLogsDto(
    string ProjectId,
    string ServiceName,
    string Logs,
    DateTime Timestamp
);

/// <summary>
/// 扩缩容请求
/// </summary>
public record ScaleServiceRequest(
    int Replicas
);

// ============================================
// 环境变量相关 DTO
// ============================================

/// <summary>
/// 环境变量 DTO
/// </summary>
public record ComposeEnvVarDto(
    string Key,
    string Value,
    bool IsSensitive
);

// ============================================
// 验证相关 DTO
// ============================================

/// <summary>
/// Compose 文件验证结果
/// </summary>
public record ComposeValidationResult(
    bool IsValid,
    IReadOnlyList<ComposeValidationError> Errors,
    IReadOnlyList<ComposeServicePreview>? ServicePreviews
);

/// <summary>
/// Compose 验证错误
/// </summary>
public record ComposeValidationError(
    int Line,
    string Message
);

/// <summary>
/// Compose 服务预览（验证时返回）
/// </summary>
public record ComposeServicePreview(
    string Name,
    string Image,
    IReadOnlyList<string> Ports,
    IReadOnlyList<string> Volumes,
    IReadOnlyList<string> DependsOn
);

// ============================================
// 版本历史相关 DTO
// ============================================

/// <summary>
/// Compose 版本历史 DTO
/// </summary>
public record ComposeVersionDto(
    string Id,
    int VersionNumber,
    string? ChangeSummary,
    DateTime CreatedAt
);

/// <summary>
/// 版本详情 DTO（包含完整内容，用于回滚预览）
/// </summary>
public record ComposeVersionDetailDto(
    string Id,
    int VersionNumber,
    string ComposeContent,
    string? EnvSnapshot,
    string? ChangeSummary,
    DateTime CreatedAt
);

// ============================================
// 模板相关 DTO
// ============================================

/// <summary>
/// Compose 模板 DTO
/// </summary>
public record ComposeTemplateDto(
    string Id,
    string Name,
    string Description,
    string Category,
    string Icon,
    string ComposeContent,
    IReadOnlyList<TemplateParameterDto> Parameters
);

/// <summary>
/// 模板参数定义 DTO
/// </summary>
public record TemplateParameterDto(
    string Name,
    string Label,
    string Description,
    string DefaultValue,
    string Type
);

/// <summary>
/// 从模板部署请求
/// </summary>
public record DeployFromTemplateRequest(
    string ProjectName,
    IReadOnlyDictionary<string, string> Parameters
);

// ============================================
// SignalR 推送相关 DTO
// ============================================

/// <summary>
/// 部署进度 DTO（SignalR 推送）
/// </summary>
public record ComposeDeployProgressDto(
    string ProjectId,
    string Stage,
    string Message,
    int ProgressPercent
);

/// <summary>
/// 服务日志条目 DTO（SignalR 推送）
/// </summary>
public record ComposeLogEntryDto(
    string ProjectId,
    string ServiceName,
    string Line,
    DateTime Timestamp
);

/// <summary>
/// 服务状态变更 DTO（SignalR 推送）
/// </summary>
public record ComposeServiceStatusChangedDto(
    string ProjectId,
    string ServiceName,
    string OldStatus,
    string NewStatus,
    DateTime Timestamp
);

// ============================================
// CLI 执行相关 DTO
// ============================================

/// <summary>
/// Compose CLI 执行结果
/// </summary>
public record ComposeExecutionResult(
    bool Success,
    int ExitCode,
    string Output,
    string Error,
    TimeSpan Duration
);
