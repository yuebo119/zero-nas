using Hangfire.Dashboard;

namespace Nexus.API.Filters;

/// <summary>
/// Hangfire 仪表盘认证过滤器
/// 仅允许已认证的管理员用户访问
/// </summary>
public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        
        // 必须已认证
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return false;
        }
        
        // 必须是管理员角色
        return httpContext.User.IsInRole("Admin");
    }
}
