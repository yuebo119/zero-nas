using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 当前用户服务接口
/// 从 HttpContext 提取已认证用户信息，消除各端点重复的 Claims 解析逻辑
/// </summary>
public interface ICurrentUserService
{
    /// <summary>
    /// 当前用户 ID（未认证时为 null）
    /// </summary>
    string? UserId { get; }

    /// <summary>
    /// 当前用户名
    /// </summary>
    string? Username { get; }

    /// <summary>
    /// 当前用户邮箱
    /// </summary>
    string? Email { get; }

    /// <summary>
    /// 当前用户角色
    /// </summary>
    UserRole? Role { get; }

    /// <summary>
    /// 是否已认证
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// 是否为管理员
    /// </summary>
    bool IsAdmin { get; }
}
