using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 权限管理 API 端点
/// 提供功能权限和资源权限的查询与管理
/// </summary>
public static class PermissionEndpoints
{
    /// <summary>
    /// 注册权限管理相关的 API 端点
    /// </summary>
    public static void MapPermissionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/permissions")
            .WithTags("权限管理")
            .RequireAuthorization();

        // GET /api/v1/permissions/me - 获取当前用户权限
        group.MapGet("/me", GetCurrentUserPermissions)
            .WithName("GetCurrentUserPermissions")
            .WithSummary("获取当前用户权限")
            .WithDescription("获取当前登录用户的完整权限信息，包括角色、功能权限和配额")
            .Produces<ApiResponse<UserPermissionInfoDto>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/permissions/folders/{folderId} - 获取文件夹权限
        group.MapGet("/folders/{folderId}", GetFolderPermissions)
            .WithName("GetFolderPermissions")
            .WithSummary("获取文件夹权限")
            .WithDescription("获取指定文件夹的所有权限设置")
            .Produces<ApiResponse<IEnumerable<FolderPermissionDto>>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/permissions/folders/{folderId} - 设置文件夹权限
        group.MapPost("/folders/{folderId}", SetFolderPermission)
            .WithName("SetFolderPermission")
            .WithSummary("设置文件夹权限")
            .WithDescription("为指定用户设置文件夹访问权限（需要文件夹管理权限）")
            .Produces<ApiResponse<FolderPermissionDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // DELETE /api/v1/permissions/folders/{folderId}/{userId} - 移除文件夹权限
        group.MapDelete("/folders/{folderId}/{userId}", RemoveFolderPermission)
            .WithName("RemoveFolderPermission")
            .WithSummary("移除文件夹权限")
            .WithDescription("移除指定用户对文件夹的访问权限（需要文件夹管理权限）")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/permissions/folders/batch - 批量设置权限
        group.MapPost("/folders/batch", BatchSetFolderPermissions)
            .WithName("BatchSetFolderPermissions")
            .WithSummary("批量设置文件夹权限")
            .WithDescription("批量为多个用户设置多个文件夹的访问权限")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403);

        // GET /api/v1/permissions/check/feature - 检查功能权限
        group.MapGet("/check/feature", CheckFeaturePermission)
            .WithName("CheckFeaturePermission")
            .WithSummary("检查功能权限")
            .WithDescription("检查当前用户是否拥有指定的功能权限")
            .Produces<ApiResponse<PermissionCheckResult>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/permissions/check/resource - 检查资源权限
        group.MapGet("/check/resource", CheckResourcePermission)
            .WithName("CheckResourcePermission")
            .WithSummary("检查资源权限")
            .WithDescription("检查当前用户是否拥有指定资源的操作权限")
            .Produces<ApiResponse<PermissionCheckResult>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/permissions/roles - 获取所有角色定义
        group.MapGet("/roles", GetAllRoles)
            .WithName("GetAllRoles")
            .WithSummary("获取所有角色定义")
            .WithDescription("获取系统中所有角色的定义信息")
            .Produces<ApiResponse<IEnumerable<RoleDefinitionDto>>>(200)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/permissions/roles/{role} - 获取角色默认配置
        group.MapGet("/roles/{role}", GetRoleDefaults)
            .WithName("GetRoleDefaults")
            .WithSummary("获取角色默认配置")
            .WithDescription("获取指定角色的默认权限和配额配置")
            .Produces<ApiResponse<RoleDefinitionDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(404);
    }

    #region 端点处理方法

    /// <summary>
    /// 获取当前用户权限
    /// </summary>
    private static async Task<IResult> GetCurrentUserPermissions(
        HttpContext httpContext,
        IPermissionService permissionService,
        IQuotaService quotaService,
        IRoleService roleService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var roleClaimValue = httpContext.User.FindFirst(ClaimTypes.Role)?.Value;
        if (!Enum.TryParse<UserRole>(roleClaimValue, out var userRole))
        {
            userRole = UserRole.Guest;
        }

        // 获取功能权限
        var featurePermissions = await permissionService.GetUserFeaturePermissionsAsync(userId);
        
        // 获取配额信息
        var quota = await quotaService.GetUserQuotaAsync(userId);

        // 将权限转换为字符串列表
        var permissionList = GetPermissionList(featurePermissions);

        var result = new UserPermissionInfoDto(
            UserId: userId,
            Role: userRole,
            FeaturePermissions: (long)featurePermissions,
            FeaturePermissionList: permissionList,
            Quota: quota
        );

        return Results.Ok(ApiResponse<UserPermissionInfoDto>.Ok(result));
    }

    /// <summary>
    /// 获取文件夹权限
    /// </summary>
    private static async Task<IResult> GetFolderPermissions(
        string folderId,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 检查用户是否有权限查看该文件夹的权限设置
        var hasPermission = await permissionService.HasResourcePermissionAsync(
            userId, folderId, ResourcePermission.Admin);

        if (!hasPermission)
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERM_002", "您没有权限查看此文件夹的权限设置"),
                statusCode: StatusCodes.Status403Forbidden);
        }

        var permissions = await permissionService.GetFolderPermissionsAsync(folderId);
        return Results.Ok(ApiResponse<IEnumerable<FolderPermissionDto>>.Ok(permissions));
    }

    /// <summary>
    /// 设置文件夹权限
    /// </summary>
    private static async Task<IResult> SetFolderPermission(
        string folderId,
        [FromBody] SetFolderPermissionRequest request,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 检查用户是否有权限管理该文件夹的权限
        var hasPermission = await permissionService.HasResourcePermissionAsync(
            userId, folderId, ResourcePermission.Admin);

        if (!hasPermission)
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERM_002", "您没有权限管理此文件夹的权限设置"),
                statusCode: StatusCodes.Status403Forbidden);
        }

        await permissionService.SetFolderPermissionAsync(
            userId, folderId, request.UserId, request.Permission);

        return Results.Ok(ApiResponse<object>.Ok(null!, "文件夹权限设置成功"));
    }

    /// <summary>
    /// 移除文件夹权限
    /// </summary>
    private static async Task<IResult> RemoveFolderPermission(
        string folderId,
        string userId,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var currentUserId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(currentUserId))
        {
            return Results.Unauthorized();
        }

        // 检查用户是否有权限管理该文件夹的权限
        var hasPermission = await permissionService.HasResourcePermissionAsync(
            currentUserId, folderId, ResourcePermission.Admin);

        if (!hasPermission)
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERM_002", "您没有权限管理此文件夹的权限设置"),
                statusCode: StatusCodes.Status403Forbidden);
        }

        await permissionService.RemoveFolderPermissionAsync(currentUserId, folderId, userId);

        return Results.Ok(ApiResponse<object>.Ok(null!, "文件夹权限已移除"));
    }

    /// <summary>
    /// 批量设置文件夹权限
    /// </summary>
    private static async Task<IResult> BatchSetFolderPermissions(
        [FromBody] BatchSetFolderPermissionsRequest request,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (request.Permissions == null || request.Permissions.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", "权限列表不能为空"));
        }

        await permissionService.BatchSetFolderPermissionsAsync(userId, request.Permissions);

        return Results.Ok(ApiResponse<object>.Ok(null!, $"成功设置 {request.Permissions.Count} 个权限"));
    }

    /// <summary>
    /// 检查功能权限
    /// </summary>
    private static async Task<IResult> CheckFeaturePermission(
        [FromQuery] string permission,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (!Enum.TryParse<FeaturePermission>(permission, true, out var featurePermission))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PERMISSION", "无效的权限名称"));
        }

        var hasPermission = await permissionService.HasFeaturePermissionAsync(userId, featurePermission);

        var result = new PermissionCheckResult(
            HasPermission: hasPermission,
            Permission: permission,
            ResourceId: null
        );

        return Results.Ok(ApiResponse<PermissionCheckResult>.Ok(result));
    }

    /// <summary>
    /// 检查资源权限
    /// </summary>
    private static async Task<IResult> CheckResourcePermission(
        [FromQuery] string resourceId,
        [FromQuery] string permission,
        HttpContext httpContext,
        IPermissionService permissionService)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (!Enum.TryParse<ResourcePermission>(permission, true, out var resourcePermission))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PERMISSION", "无效的权限名称"));
        }

        var hasPermission = await permissionService.HasResourcePermissionAsync(
            userId, resourceId, resourcePermission);

        var result = new PermissionCheckResult(
            HasPermission: hasPermission,
            Permission: permission,
            ResourceId: resourceId
        );

        return Results.Ok(ApiResponse<PermissionCheckResult>.Ok(result));
    }

    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    private static async Task<IResult> GetAllRoles(IRoleService roleService)
    {
        var roles = await roleService.GetAllRolesAsync();
        return Results.Ok(ApiResponse<IEnumerable<RoleDefinitionDto>>.Ok(roles));
    }

    /// <summary>
    /// 获取角色默认配置
    /// </summary>
    private static async Task<IResult> GetRoleDefaults(
        string role,
        IRoleService roleService)
    {
        if (!Enum.TryParse<UserRole>(role, true, out var userRole))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PERM_003", "无效的角色名称"));
        }

        var defaultPermissions = await roleService.GetRoleDefaultPermissionsAsync(userRole);
        var defaultQuota = await roleService.GetRoleQuotaDefaultsAsync(userRole);

        var permissionList = GetPermissionList(defaultPermissions);

        var result = new RoleDefinitionDto(
            Id: $"role-{role.ToLower()}",
            Name: userRole.ToString(),
            DisplayName: GetRoleDisplayName(userRole),
            Description: GetRoleDescription(userRole),
            Permissions: (long)defaultPermissions,
            PermissionList: permissionList,
            DefaultStorageLimit: defaultQuota.StorageLimit,
            DefaultSingleFileLimit: defaultQuota.SingleFileLimit,
            IsSystem: true,
            CreatedAt: DateTime.UtcNow,
            UpdatedAt: DateTime.UtcNow
        );

        return Results.Ok(ApiResponse<RoleDefinitionDto>.Ok(result));
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 将权限位标志转换为字符串列表
    /// </summary>
    private static List<string> GetPermissionList(FeaturePermission permissions)
    {
        var list = new List<string>();
        
        foreach (FeaturePermission value in Enum.GetValues<FeaturePermission>())
        {
            if (value != FeaturePermission.None && 
                value != FeaturePermission.AdminAll &&
                value != FeaturePermission.PowerUser &&
                value != FeaturePermission.StandardUser &&
                value != FeaturePermission.GuestUser &&
                permissions.HasFlag(value))
            {
                list.Add(value.ToString());
            }
        }
        
        return list;
    }

    /// <summary>
    /// 获取角色显示名称
    /// </summary>
    private static string GetRoleDisplayName(UserRole role) => role switch
    {
        UserRole.Admin => "管理员",
        UserRole.Power => "高级用户",
        UserRole.User => "普通用户",
        UserRole.Guest => "访客",
        _ => role.ToString()
    };

    /// <summary>
    /// 获取角色描述
    /// </summary>
    private static string GetRoleDescription(UserRole role) => role switch
    {
        UserRole.Admin => "系统管理员，拥有所有权限",
        UserRole.Power => "高级用户，拥有大部分功能权限",
        UserRole.User => "普通用户，基本功能权限",
        UserRole.Guest => "访客用户，只读权限",
        _ => ""
    };

    #endregion
}
