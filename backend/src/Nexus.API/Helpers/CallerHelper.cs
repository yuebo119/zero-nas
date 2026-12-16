using System.Security.Claims;

namespace Nexus.API.Helpers;

/// <summary>
/// 端点中从 ClaimsPrincipal 提取调用者身份的统一入口。
/// </summary>
internal static class CallerHelper
{
    public static (string? UserId, bool IsAdmin) GetCaller(HttpContext context) =>
        (context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.User.IsInRole("Admin"));
}
