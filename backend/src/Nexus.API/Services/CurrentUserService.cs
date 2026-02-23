using System.Security.Claims;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Services;

/// <summary>
/// 当前用户服务实现
/// 从 HttpContext.User Claims 提取已认证用户信息
/// 注册为 Scoped 服务，每个请求实例化一次
/// </summary>
public class CurrentUserService : ICurrentUserService
{
    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        var user = httpContextAccessor.HttpContext?.User;

        if (user?.Identity?.IsAuthenticated == true)
        {
            UserId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Username = user.FindFirst(ClaimTypes.Name)?.Value;
            Email = user.FindFirst(ClaimTypes.Email)?.Value;

            var roleValue = user.FindFirst(ClaimTypes.Role)?.Value;
            if (Enum.TryParse<UserRole>(roleValue, out var role))
            {
                Role = role;
            }

            IsAuthenticated = !string.IsNullOrEmpty(UserId);
        }
    }

    public string? UserId { get; }
    public string? Username { get; }
    public string? Email { get; }
    public UserRole? Role { get; }
    public bool IsAuthenticated { get; }
    public bool IsAdmin => Role == UserRole.Admin;
}
