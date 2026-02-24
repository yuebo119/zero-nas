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
public class PermissionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<PermissionMiddleware> _logger;

    /// <summary>
    /// 功能模块与所需权限的映射
    /// </summary>
    private static readonly Dictionary<string, FeaturePermission> PathPermissionMap = new()
    {
        // 文件管理
        ["/api/v1/files"] = FeaturePermission.FileRead,
        
        // 分享管理
        ["/api/v1/share"] = FeaturePermission.ShareCreate,
        
        // 下载中心
        ["/api/v1/downloads"] = FeaturePermission.DownloadView,
        
        // AI 相册
        ["/api/v1/ai"] = FeaturePermission.AIAlbumView,
        ["/api/v1/media"] = FeaturePermission.AIAlbumView,
        
        // Docker 管理
        ["/api/v1/docker"] = FeaturePermission.DockerView,
        
        // 用户管理
        ["/api/v1/users"] = FeaturePermission.UserView,
        
        // 系统设置
        ["/api/v1/settings"] = FeaturePermission.SettingsView,
        ["/api/v1/system/settings"] = FeaturePermission.SettingsView,
        
        // 备份恢复
        ["/api/v1/backup"] = FeaturePermission.BackupView,
        
        // 审计日志
        ["/api/v1/audit"] = FeaturePermission.AuditView,
        
        // 配额管理
        ["/api/v1/quota"] = FeaturePermission.FileRead,
        
        // 权限管理
        ["/api/v1/permissions"] = FeaturePermission.FileRead,
    };

    /// <summary>
    /// 写操作所需的额外权限映射
    /// </summary>
    private static readonly Dictionary<string, FeaturePermission> WritePermissionMap = new()
    {
        ["/api/v1/files"] = FeaturePermission.FileWrite,
        ["/api/v1/share"] = FeaturePermission.ShareManage,
        ["/api/v1/downloads"] = FeaturePermission.DownloadCreate,
        ["/api/v1/ai"] = FeaturePermission.AIAlbumManage,
        ["/api/v1/docker"] = FeaturePermission.DockerManage,
        ["/api/v1/users"] = FeaturePermission.UserEdit,
        ["/api/v1/settings"] = FeaturePermission.SettingsEdit,
        ["/api/v1/backup"] = FeaturePermission.BackupCreate,
        ["/api/v1/audit"] = FeaturePermission.AuditExport,
    };

    /// <summary>
    /// 不需要权限检查的路径（公开端点）
    /// </summary>
    private static readonly string[] PublicPaths =
    [
        "/api/v1/auth",
        "/api/v1/public",
        "/api/health",
        "/api/v1",
        "/hubs",
        "/hangfire",
        "/scalar",
        "/openapi"
    ];

    /// <summary>
    /// 当前用户信息端点（只需要认证，不需要特定权限）
    /// </summary>
    private static readonly string[] SelfAccessPaths =
    [
        "/api/v1/users/me",
        "/api/v1/quota/me",
        "/api/v1/permissions/me"
    ];

    public PermissionMiddleware(RequestDelegate next, ILogger<PermissionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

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

        if (isWriteOperation && WritePermissionMap.TryGetValue(matchedPath, out var writePermission))
        {
            return writePermission;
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
