using System.Security.Claims;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.API.Middleware;

/// <summary>
/// 认证后的写请求按用户串行化，并与删除用户共用同一把锁。
/// 排队请求拿到锁后重新检查账号状态，避免删除完成后旧请求继续写入。
/// </summary>
public sealed class UserOperationLockMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IUserRepository userRepository)
    {
        if (context.Request.Method is "GET" or "HEAD" or "OPTIONS")
        {
            await next(context);
            return;
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            await next(context);
            return;
        }

        using var userLock = await UserOperationLock.AcquireAsync(userId, context.RequestAborted);
        var user = await userRepository.GetByIdAsync(userId, context.RequestAborted);
        if (user == null || !user.IsActive)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }
}
