using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

/// <summary>
/// 登录请求
/// </summary>
public record LoginRequest(
    string Username,
    string Password,
    bool RememberMe = false,
    /// <summary>
    /// 两步验证码。账号启用 2FA 时必填；未启用时忽略。
    /// 首次请求不带该字段，服务端返回 AUTH_2FA_REQUIRED，客户端补传后重新提交。
    /// </summary>
    string? TwoFactorCode = null
);

/// <summary>
/// 注册请求
/// </summary>
public record RegisterRequest(
    string Username,
    string Email,
    string Password,
    UserRole? Role = null  // 可选，管理员创建用户时可指定角色
);

/// <summary>
/// 认证结果
/// </summary>
public record AuthResult(
    UserDto User,
    TokenResult Tokens,
    UserPermissionInfoDto? Permissions = null  // 完整权限信息
);

/// <summary>
/// Token 结果
/// </summary>
public record TokenResult(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn
);

/// <summary>
/// 用户 DTO
/// </summary>
public record UserDto(
    string Id,
    string Username,
    string Email,
    string? Avatar,
    string Role,
    long StorageQuota,
    long StorageUsed,
    double StorageUsagePercent,
    List<string>? FeaturePermissions = null  // 功能权限列表
)
{
    /// <summary>
    /// 从实体创建 DTO
    /// </summary>
    public static UserDto FromEntity(User user) => new(
        user.Id,
        user.Username,
        user.Email,
        user.Avatar,
        user.Role.ToString().ToLower(),
        user.StorageQuota,
        user.StorageUsed,
        user.StorageQuota > 0 ? (double)user.StorageUsed / user.StorageQuota * 100 : 0,
        null
    );

    /// <summary>
    /// 从实体创建 DTO（包含权限信息）
    /// </summary>
    public static UserDto FromEntityWithPermissions(User user, List<string> permissions) => new(
        user.Id,
        user.Username,
        user.Email,
        user.Avatar,
        user.Role.ToString().ToLower(),
        user.StorageQuota,
        user.StorageUsed,
        user.StorageQuota > 0 ? (double)user.StorageUsed / user.StorageQuota * 100 : 0,
        permissions
    );
}
