using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

/// <summary>
/// 登录请求
/// </summary>
public record LoginRequest(
    string Username,
    string Password,
    bool RememberMe = false
);

/// <summary>
/// 注册请求
/// </summary>
public record RegisterRequest(
    string Username,
    string Email,
    string Password
);

/// <summary>
/// 认证结果
/// </summary>
public record AuthResult(
    UserDto User,
    TokenResult Tokens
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
    double StorageUsagePercent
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
        user.StorageQuota > 0 ? (double)user.StorageUsed / user.StorageQuota * 100 : 0
    );
}
