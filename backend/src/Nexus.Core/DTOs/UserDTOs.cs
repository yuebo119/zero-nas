using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

/// <summary>
/// 用户列表查询请求
/// </summary>
public record GetUsersRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Role = null,
    bool? IsActive = null
);

/// <summary>
/// 创建用户请求
/// </summary>
public record CreateUserRequest(
    string Username,
    string Email,
    string Password,
    string Role = "user",
    long? StorageQuota = null
);

/// <summary>
/// 更新用户请求
/// </summary>
public record UpdateUserRequest(
    string? Username = null,
    string? Email = null,
    string? Avatar = null
);

/// <summary>
/// 更新用户配额请求
/// </summary>
public record UpdateQuotaRequest(
    long StorageQuota
);

/// <summary>
/// 更新用户状态请求
/// </summary>
public record UpdateUserStatusRequest(
    bool IsActive
);

/// <summary>
/// 更新用户角色请求
/// </summary>
public record UpdateUserRoleRequest(
    string Role
);

/// <summary>
/// 修改密码请求
/// </summary>
public record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword
);

/// <summary>
/// 管理员重置密码请求
/// </summary>
public record ResetPasswordRequest(
    string NewPassword
);

/// <summary>
/// 用户详情 DTO（包含更多管理信息）
/// </summary>
public record UserDetailDto(
    string Id,
    string Username,
    string Email,
    string? Avatar,
    string Role,
    long StorageQuota,
    long StorageUsed,
    double StorageUsagePercent,
    bool IsActive,
    bool IsLockedOut,
    int? LockoutRemainingMinutes,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string PreferredLocale
)
{
    /// <summary>
    /// 从实体创建详情 DTO
    /// </summary>
    public static UserDetailDto FromEntity(User user) => new(
        user.Id,
        user.Username,
        user.Email,
        user.Avatar,
        user.Role.ToString().ToLower(),
        user.StorageQuota,
        user.StorageUsed,
        user.StorageQuota > 0 ? (double)user.StorageUsed / user.StorageQuota * 100 : 0,
        user.IsActive,
        user.IsLockedOut,
        user.LockoutRemainingMinutes,
        user.LastLoginAt,
        user.CreatedAt,
        user.UpdatedAt,
        user.PreferredLocale
    );
}

/// <summary>
/// 用户列表项 DTO
/// </summary>
public record UserListItemDto(
    string Id,
    string Username,
    string Email,
    string? Avatar,
    string Role,
    long StorageQuota,
    long StorageUsed,
    double StorageUsagePercent,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt
)
{
    /// <summary>
    /// 从实体创建列表项 DTO
    /// </summary>
    public static UserListItemDto FromEntity(User user) => new(
        user.Id,
        user.Username,
        user.Email,
        user.Avatar,
        user.Role.ToString().ToLower(),
        user.StorageQuota,
        user.StorageUsed,
        user.StorageQuota > 0 ? (double)user.StorageUsed / user.StorageQuota * 100 : 0,
        user.IsActive,
        user.LastLoginAt,
        user.CreatedAt
    );
}

/// <summary>
/// 用户列表响应
/// </summary>
public record UserListResponse(
    IEnumerable<UserListItemDto> Items,
    int Total,
    int Page,
    int PageSize,
    int TotalPages
);

/// <summary>
/// 存储配额检查结果
/// </summary>
public record StorageQuotaCheckResult(
    bool HasQuota,
    long StorageQuota,
    long StorageUsed,
    long AvailableSpace,
    double UsagePercent
);

/// <summary>
/// 批量用户操作请求
/// </summary>
public record BatchUserOperationRequest(
    List<string> UserIds,
    string Operation,  // enable, disable, delete, change-role
    string? NewRole = null
);

/// <summary>
/// 用户批量操作错误
/// </summary>
public record UserBatchOperationError(
    string UserId,
    string Username,
    string ErrorMessage
);

/// <summary>
/// 用户批量操作响应
/// </summary>
public record UserBatchOperationResponse(
    int SuccessCount,
    int FailureCount,
    List<UserBatchOperationError> Errors
);

/// <summary>
/// 用户语言偏好响应
/// </summary>
public record UserLocaleResponse(
    /// <summary>
    /// 用户语言偏好
    /// </summary>
    string Locale,

    /// <summary>
    /// 支持的语言列表
    /// </summary>
    string[] SupportedLocales
);

/// <summary>
/// 更新用户语言偏好请求
/// </summary>
public record UpdateUserLocaleRequest(
    /// <summary>
    /// 语言偏好，支持的值：zh-CN、en
    /// </summary>
    string Locale
);
