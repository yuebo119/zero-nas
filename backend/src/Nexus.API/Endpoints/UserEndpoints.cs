using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 用户管理 API 端点
/// </summary>
public static class UserEndpoints
{
    /// <summary>
    /// 注册用户管理相关的 API 端点
    /// </summary>
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users")
            .WithTags("用户管理")
            .RequireAuthorization();

        // GET /api/v1/users - 获取用户列表（管理员）
        group.MapGet("", GetUsers)
            .WithName("GetUsers")
            .WithSummary("获取用户列表")
            .WithDescription("获取系统中的用户列表，支持分页、搜索和筛选（需要管理员权限）")
            .Produces<ApiResponse<UserListResponse>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403);

        // GET /api/v1/users/me - 获取当前用户信息
        group.MapGet("/me", GetCurrentUser)
            .WithName("GetCurrentUser")
            .WithSummary("获取当前用户信息")
            .WithDescription("获取当前登录用户的详细信息")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(401);

        // PUT /api/v1/users/me - 更新当前用户信息
        group.MapPut("/me", UpdateCurrentUser)
            .WithName("UpdateCurrentUser")
            .WithSummary("更新当前用户信息")
            .WithDescription("更新当前登录用户的基本信息（用户名、邮箱、头像）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401);

        // PUT /api/v1/users/me/password - 修改当前用户密码
        group.MapPut("/me/password", ChangePassword)
            .WithName("ChangePassword")
            .WithSummary("修改密码")
            .WithDescription("修改当前登录用户的密码")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .RequireRateLimiting("auth");

        // GET /api/v1/users/me/locale - 获取当前用户语言偏好
        group.MapGet("/me/locale", GetCurrentUserLocale)
            .WithName("GetCurrentUserLocale")
            .WithSummary("获取用户语言偏好")
            .WithDescription("获取当前登录用户的语言偏好设置")
            .Produces<ApiResponse<UserLocaleResponse>>(200)
            .Produces<ApiResponse<object>>(401);

        // PUT /api/v1/users/me/locale - 更新当前用户语言偏好
        group.MapPut("/me/locale", UpdateCurrentUserLocale)
            .WithName("UpdateCurrentUserLocale")
            .WithSummary("更新用户语言偏好")
            .WithDescription("更新当前登录用户的语言偏好，支持的语言：zh-CN（简体中文）、en（英文）")
            .Produces<ApiResponse<UserLocaleResponse>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401);

        // GET /api/v1/users/{id} - 获取指定用户信息
        group.MapGet("/{id}", GetUserById)
            .WithName("GetUserById")
            .WithSummary("获取用户详情")
            .WithDescription("根据用户 ID 获取用户详细信息")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/users - 创建用户（管理员）
        group.MapPost("", CreateUser)
            .WithName("CreateUser")
            .WithSummary("创建用户")
            .WithDescription("创建新用户（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(201)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(409);

        // PUT /api/v1/users/{id} - 更新用户信息（管理员）
        group.MapPut("/{id}", UpdateUser)
            .WithName("UpdateUser")
            .WithSummary("更新用户信息")
            .WithDescription("更新指定用户的基本信息（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // PUT /api/v1/users/{id}/quota - 更新用户存储配额（管理员）
        group.MapPut("/{id}/quota", UpdateUserQuota)
            .WithName("UpdateUserQuota")
            .WithSummary("更新用户存储配额")
            .WithDescription("更新指定用户的存储配额（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // PUT /api/v1/users/{id}/status - 更新用户状态（管理员）
        group.MapPut("/{id}/status", UpdateUserStatus)
            .WithName("UpdateUserStatus")
            .WithSummary("更新用户状态")
            .WithDescription("启用或禁用指定用户（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // PUT /api/v1/users/{id}/role - 更新用户角色（管理员）
        group.MapPut("/{id}/role", UpdateUserRole)
            .WithName("UpdateUserRole")
            .WithSummary("更新用户角色")
            .WithDescription("更新指定用户的角色（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/users/{id}/unlock - 解锁用户账号（管理员）
        group.MapPost("/{id}/unlock", UnlockUser)
            .WithName("UnlockUser")
            .WithSummary("解锁用户账号")
            .WithDescription("解锁被锁定的用户账号（需要管理员权限）")
            .Produces<ApiResponse<UserDetailDto>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/users/{id}/reset-password - 重置用户密码（管理员）
        group.MapPost("/{id}/reset-password", ResetPassword)
            .WithName("ResetPassword")
            .WithSummary("重置用户密码")
            .WithDescription("重置指定用户的密码（需要管理员权限）")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // DELETE /api/v1/users/{id} - 删除用户（管理员）
        group.MapDelete("/{id}", DeleteUser)
            .WithName("DeleteUser")
            .WithSummary("删除用户")
            .WithDescription("删除指定用户（需要管理员权限）")
            .Produces<ApiResponse<object>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // GET /api/v1/users/{id}/quota - 获取用户存储配额信息
        group.MapGet("/{id}/quota", GetUserQuota)
            .WithName("GetUserQuota")
            .WithSummary("获取用户存储配额")
            .WithDescription("获取指定用户的存储配额使用情况")
            .Produces<ApiResponse<StorageQuotaCheckResult>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/users/{id}/recalculate-storage - 重新计算存储使用量（管理员）
        group.MapPost("/{id}/recalculate-storage", RecalculateStorage)
            .WithName("RecalculateStorage")
            .WithSummary("重新计算存储使用量")
            .WithDescription("重新计算指定用户的存储使用量（需要管理员权限）")
            .Produces<ApiResponse<long>>(200)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403)
            .Produces<ApiResponse<object>>(404);

        // POST /api/v1/users/batch - 批量用户操作（管理员）
        group.MapPost("/batch", BatchOperation)
            .WithName("BatchUserOperation")
            .WithSummary("批量用户操作")
            .WithDescription("批量启用、禁用、删除用户或修改角色（需要管理员权限）")
            .Produces<ApiResponse<UserBatchOperationResponse>>(200)
            .Produces<ApiResponse<object>>(400)
            .Produces<ApiResponse<object>>(401)
            .Produces<ApiResponse<object>>(403);
    }

    #region 端点处理方法

    /// <summary>
    /// 获取用户列表
    /// </summary>
    private static async Task<IResult> GetUsers(
        IUserService userService,
        CancellationToken ct,
        [FromQuery] string? search,
        [FromQuery] string? role,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // 限制参数范围
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize == 0 ? 20 : pageSize, 1, 100);

        var request = new GetUsersRequest(page, pageSize, search, role, isActive);
        var result = await userService.GetUsersAsync(request);
        
        return Results.Ok(ApiResponse<UserListResponse>.Ok(result));
    }

    /// <summary>
    /// 获取当前用户信息
    /// </summary>
    private static async Task<IResult> GetCurrentUser(IUserService userService, CancellationToken ct)
    {
        var result = await userService.GetCurrentUserAsync();
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result));
    }

    /// <summary>
    /// 更新当前用户信息
    /// </summary>
    private static async Task<IResult> UpdateCurrentUser(
        [FromBody] UpdateUserRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateCurrentUserAsync(request);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, "用户信息更新成功"));
    }

    /// <summary>
    /// 修改当前用户密码
    /// </summary>
    private static async Task<IResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        await userService.ChangePasswordAsync(request);
        return Results.Ok(ApiResponse<object>.Ok(null!, "密码修改成功"));
    }

    /// <summary>
    /// 获取当前用户语言偏好
    /// </summary>
    private static async Task<IResult> GetCurrentUserLocale(IUserService userService, CancellationToken ct)
    {
        var result = await userService.GetCurrentUserLocaleAsync();
        return Results.Ok(ApiResponse<UserLocaleResponse>.Ok(result));
    }

    /// <summary>
    /// 更新当前用户语言偏好
    /// </summary>
    private static async Task<IResult> UpdateCurrentUserLocale(
        [FromBody] UpdateUserLocaleRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateCurrentUserLocaleAsync(request);
        return Results.Ok(ApiResponse<UserLocaleResponse>.Ok(result, "语言偏好更新成功"));
    }

    /// <summary>
    /// 获取指定用户信息
    /// </summary>
    private static async Task<IResult> GetUserById(
        string id,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.GetUserByIdAsync(id);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result));
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    private static async Task<IResult> CreateUser(
        [FromBody] CreateUserRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.CreateUserAsync(request);
        return Results.Created($"/api/v1/users/{result.Id}", 
            ApiResponse<UserDetailDto>.Ok(result, "用户创建成功"));
    }

    /// <summary>
    /// 更新用户信息
    /// </summary>
    private static async Task<IResult> UpdateUser(
        string id,
        [FromBody] UpdateUserRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateUserAsync(id, request);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, "用户信息更新成功"));
    }

    /// <summary>
    /// 更新用户存储配额
    /// </summary>
    private static async Task<IResult> UpdateUserQuota(
        string id,
        [FromBody] UpdateQuotaRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateUserQuotaAsync(id, request);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, "存储配额更新成功"));
    }

    /// <summary>
    /// 更新用户状态
    /// </summary>
    private static async Task<IResult> UpdateUserStatus(
        string id,
        [FromBody] UpdateUserStatusRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateUserStatusAsync(id, request);
        var message = request.IsActive ? "用户已启用" : "用户已禁用";
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, message));
    }

    /// <summary>
    /// 更新用户角色
    /// </summary>
    private static async Task<IResult> UpdateUserRole(
        string id,
        [FromBody] UpdateUserRoleRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UpdateUserRoleAsync(id, request);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, "用户角色更新成功"));
    }

    /// <summary>
    /// 解锁用户账号
    /// </summary>
    private static async Task<IResult> UnlockUser(
        string id,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.UnlockUserAsync(id);
        return Results.Ok(ApiResponse<UserDetailDto>.Ok(result, "用户账号已解锁"));
    }

    /// <summary>
    /// 重置用户密码
    /// </summary>
    private static async Task<IResult> ResetPassword(
        string id,
        [FromBody] ResetPasswordRequest request,
        IUserService userService,
        CancellationToken ct)
    {
        await userService.ResetPasswordAsync(id, request);
        return Results.Ok(ApiResponse<object>.Ok(null!, "密码重置成功"));
    }

    /// <summary>
    /// 删除用户
    /// </summary>
    private static async Task<IResult> DeleteUser(
        string id,
        IUserService userService,
        CancellationToken ct)
    {
        await userService.DeleteUserAsync(id);
        return Results.Ok(ApiResponse<object>.Ok(null!, "用户删除成功"));
    }

    /// <summary>
    /// 获取用户存储配额信息
    /// </summary>
    private static async Task<IResult> GetUserQuota(
        string id,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.CheckStorageQuotaAsync(id);
        return Results.Ok(ApiResponse<StorageQuotaCheckResult>.Ok(result));
    }

    /// <summary>
    /// 重新计算存储使用量
    /// </summary>
    private static async Task<IResult> RecalculateStorage(
        string id,
        IUserService userService,
        CancellationToken ct)
    {
        var result = await userService.RecalculateStorageUsedAsync(id);
        return Results.Ok(ApiResponse<long>.Ok(result, "存储使用量重新计算完成"));
    }

    /// <summary>
    /// 批量用户操作
    /// </summary>
    private static async Task<IResult> BatchOperation(
        [FromBody] BatchUserOperationRequest request,
        HttpContext httpContext,
        IUserService userService,
        CancellationToken ct)
    {
        var currentUserId = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
        var result = await userService.BatchOperationAsync(request, currentUserId);
        return Results.Ok(ApiResponse<UserBatchOperationResponse>.Ok(result, $"批量操作完成：成功 {result.SuccessCount} 个，失败 {result.FailureCount} 个"));
    }

    #endregion
}
