using System.Security.Claims;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.API.Helpers;

namespace Nexus.API.Middleware;

/// <summary>
/// 权限验证中间件
/// 基于角色的功能权限验证，在请求处理前检查用户是否有权限访问特定功能
/// </summary>
public class PermissionMiddleware(RequestDelegate next, ILogger<PermissionMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<PermissionMiddleware> _logger = logger;

    /// <summary>
    /// 功能模块与所需权限的映射
    ///
    /// 这张表历史上从未真正生效过（PublicPaths 里放 "/api/v1" 让整棵子树短路），
    /// 因此其中若干条目与产品实际授权模型并不一致：例如 /downloads 要求 DownloadView，
    /// 但默认 User 角色不含该位，而下载中心对普通用户本就该可用。启用校验时若照搬旧表，
    /// 会把这些端点从「能访问」变成 403 —— 那是产品行为变更，不在缺陷修复范围内。
    /// 现在只保留与「按角色档位限制」这一既有语义一致的条目，其余端点维持原有放行行为，
    /// 待产品确认目标授权模型后再补（见台账待决策项）。
    /// </summary>
    private static readonly Dictionary<string, FeaturePermission> PathPermissionMap = new()
    {
        // 文件管理：四个内置角色都持有 FileRead，不会改变任何现有可用性
        ["/api/v1/files"] = FeaturePermission.FileRead,

        // 用户管理：仅 UserView（Admin/Power 持有），普通用户本就不能访问
        ["/api/v1/users"] = FeaturePermission.UserView,

        // 系统设置：仅 SettingsView。注意不能写 "/api/v1/settings" —— 该前缀下
        // /settings/root-directory、/settings/directories 是普通用户也要读的自身配置
        // （既有集成测试锁定普通用户读根目录返回 200）。
        ["/api/v1/system/settings"] = FeaturePermission.SettingsView,

        // 备份恢复：仅 BackupView，普通用户本就不能访问（实测越权读已确认）
        ["/api/v1/backup"] = FeaturePermission.BackupView,

        // 审计日志：仅 AuditView
        ["/api/v1/audit"] = FeaturePermission.AuditView,

        // 安全中心：防火墙/登录保护/2FA/会话管理，设置级功能
        ["/api/v1/security"] = FeaturePermission.SettingsView,

        // Docker 管理：仅 DockerView
        ["/api/v1/docker"] = FeaturePermission.DockerView,

        // 配额与权限查询：FileRead（四个角色都有，维持现状）
        ["/api/v1/quota"] = FeaturePermission.FileRead,
        ["/api/v1/permissions"] = FeaturePermission.FileRead,
    };

    /// <summary>
    /// 写操作所需的额外权限映射
    /// </summary>
    private static readonly Dictionary<string, FeaturePermission> WritePermissionMap = new()
    {
        ["/api/v1/files"] = FeaturePermission.FileWrite,
        ["/api/v1/users"] = FeaturePermission.UserEdit,
        ["/api/v1/system/settings"] = FeaturePermission.SettingsEdit,
        ["/api/v1/backup"] = FeaturePermission.BackupCreate,
        // 恢复单独要求 BackupRestore（最长前缀优先）：只有 BackupCreate 的委托角色
        // 不能再把归档恢复到存储根内任意位置。
        ["/api/v1/backup/restore"] = FeaturePermission.BackupRestore,
        ["/api/v1/audit"] = FeaturePermission.AuditExport,
        ["/api/v1/docker"] = FeaturePermission.DockerManage,

        // 安全中心写操作（改防火墙 / 开关全局登录保护 / 踢会话）必须能改系统设置。
        // 实测漏洞：任意登录用户可 PUT /security/login-protection 关掉全局防爆破、
        // 可 POST /security/firewall 加阻断规则。
        ["/api/v1/security"] = FeaturePermission.SettingsEdit,
    };

    /// <summary>
    /// 不需要权限检查的路径（公开端点）
    /// 注意：这里只列真正的匿名/自身端点前缀。绝不能放入 "/api/v1" 这类上层前缀——
    /// 本表按 StartsWith 匹配，放一个上层前缀会让整棵子树（含全部业务端点）跳过校验。
    /// </summary>
    private static readonly string[] PublicPaths =
    [
        "/api/v1/auth",
        "/api/v1/public",
        "/api/health",
        "/hubs",
        "/hangfire",
        "/scalar",
        "/openapi"
    ];

    /// <summary>
    /// 当前用户信息端点（只需要认证，不需要特定权限）
    /// 安全中心里 2FA / 会话 / 自身安全状态是每用户功能，普通用户必须能用；
    /// 防火墙规则、登录保护、安全事件是全局配置，仍走 SettingsView。
    /// </summary>
    private static readonly string[] SelfAccessPaths =
    [
        "/api/v1/users/me",
        "/api/v1/quota/me",
        "/api/v1/permissions/me",
        "/api/v1/security/2fa",
        "/api/v1/security/sessions",
        "/api/v1/security/status"
    ];

    public async Task InvokeAsync(
        HttpContext context,
        IPermissionService permissionService,
        IAuditService auditService)
    {
        var path = context.Request.Path.Value ?? "";
        var method = context.Request.Method;

        // 检查是否是公开端点
        if (IsPublicPath(path))
        {
            await _next(context);
            return;
        }

        // 检查是否是自身访问端点
        if (IsSelfAccessPath(path))
        {
            await _next(context);
            return;
        }

        // 获取用户信息
        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var roleClaimValue = context.User.FindFirst(ClaimTypes.Role)?.Value;

        // 未认证用户
        if (string.IsNullOrEmpty(userId))
        {
            await _next(context);
            return;
        }

        // 解析用户角色
        if (!Enum.TryParse<UserRole>(roleClaimValue, out var userRole))
        {
            userRole = UserRole.Guest;
        }

        // Admin 角色拥有所有权限，直接放行
        if (userRole == UserRole.Admin)
        {
            await _next(context);
            return;
        }

        // 获取所需权限
        var requiredPermission = GetRequiredPermission(path, method);
        if (requiredPermission == FeaturePermission.None)
        {
            // 没有配置权限要求的端点，放行
            await _next(context);
            return;
        }

        // 优先从 JWT Claims 读取权限位标志（零数据库查询）
        // 仅在 Claims 缺失时回退查库（兼容旧 Token）
        bool hasPermission;
        var permissionsClaim = context.User.FindFirst("permissions")?.Value;
        if (!string.IsNullOrEmpty(permissionsClaim) && long.TryParse(permissionsClaim, out var permBits))
        {
            var userPermissions = (FeaturePermission)permBits;
            hasPermission = userPermissions.HasFlag(requiredPermission);
        }
        else
        {
            // 回退：查库获取权限（旧 Token 或权限未编码的情况）
            hasPermission = await permissionService.HasFeaturePermissionAsync(userId, requiredPermission);
        }

        if (!hasPermission)
        {
            _logger.LogWarning(
                "权限拒绝: UserId={UserId}, Role={Role}, Path={Path}, Method={Method}, RequiredPermission={Permission}",
                userId, userRole, path, method, requiredPermission);

            // 记录审计日志
            await auditService.LogAsync(new CreateAuditLogRequest(
                UserId: userId,
                Action: "PERMISSION_DENIED",
                EntityType: "Permission",
                EntityId: null,
                Details: new Dictionary<string, object>
                {
                    ["path"] = path,
                    ["method"] = method,
                    ["requiredPermission"] = requiredPermission.ToString(),
                    ["userRole"] = userRole.ToString()
                },
                IpAddress: IpAddressHelper.GetClientIpAddress(context),
                UserAgent: context.Request.Headers.UserAgent.ToString(),
                Result: "denied"
            ));

            // 返回 403 Forbidden
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            
            var response = ApiResponse<object>.Fail(
                "PERM_001",
                "权限不足，您没有执行此操作的权限",
                new { requiredPermission = requiredPermission.ToString() }
            );
            
            await context.Response.WriteAsJsonAsync(response);
            return;
        }

        await _next(context);
    }

    /// <summary>
    /// 检查是否是公开路径
    /// </summary>
    private static bool IsPublicPath(string path)
    {
        foreach (var publicPath in PublicPaths)
        {
            if (path.StartsWith(publicPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 检查是否是自身访问路径
    /// </summary>
    private static bool IsSelfAccessPath(string path)
    {
        foreach (var selfPath in SelfAccessPaths)
        {
            if (path.Equals(selfPath, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(selfPath + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 获取路径所需的权限
    /// </summary>
    private static FeaturePermission GetRequiredPermission(string path, string method)
    {
        // 零分配查找最长匹配路径
        string? matchedPath = null;
        var matchedLength = 0;
        foreach (var key in PathPermissionMap.Keys)
        {
            if (key.Length > matchedLength && path.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                matchedPath = key;
                matchedLength = key.Length;
            }
        }

        if (matchedPath == null)
        {
            return FeaturePermission.None;
        }

        // 根据 HTTP 方法确定所需权限
        var isWriteOperation = method is "POST" or "PUT" or "PATCH" or "DELETE";

        if (isWriteOperation)
        {
            // 写权限独立按最长前缀匹配，不能沿用 PathPermissionMap 的匹配结果：
            // /backup/restore 在读映射中只命中 /backup，否则其专用 BackupRestore 永远失效。
            string? matchedWritePath = null;
            var matchedWriteLength = 0;
            foreach (var key in WritePermissionMap.Keys)
            {
                if (key.Length > matchedWriteLength && path.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    matchedWritePath = key;
                    matchedWriteLength = key.Length;
                }
            }

            if (matchedWritePath != null)
            {
                return WritePermissionMap[matchedWritePath];
            }
        }

        return PathPermissionMap.GetValueOrDefault(matchedPath, FeaturePermission.None);
    }

}

/// <summary>
/// PermissionMiddleware 扩展方法
/// </summary>
public static class PermissionMiddlewareExtensions
{
    /// <summary>
    /// 注册权限验证中间件
    /// </summary>
    public static IApplicationBuilder UsePermissionValidation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<PermissionMiddleware>();
    }
}
