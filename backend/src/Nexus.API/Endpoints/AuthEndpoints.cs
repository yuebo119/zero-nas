using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 认证 API 端点
/// 提供用户登录、注册、Token 刷新、登出等功能
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// 注册认证相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth")
            .WithTags("认证")
            .WithDescription("用户认证相关接口");

        // POST /api/v1/auth/login - 用户登录
        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("用户登录")
            .WithDescription("使用用户名和密码进行登录，返回 JWT Token")
            .Produces<ApiResponse<AuthResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden)
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        // POST /api/v1/auth/register - 用户注册
        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("用户注册")
            .WithDescription("注册新用户账号，返回 JWT Token")
            .Produces<ApiResponse<AuthResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict)
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        // POST /api/v1/auth/refresh - 刷新 Token
        group.MapPost("/refresh", RefreshTokenAsync)
            .WithName("RefreshToken")
            .WithSummary("刷新 Token")
            .WithDescription("使用 Refresh Token 获取新的 Access Token")
            .Produces<ApiResponse<TokenResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        // POST /api/v1/auth/logout - 用户登出
        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("用户登出")
            .WithDescription("登出当前用户，使 Refresh Token 失效")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        return app;
    }

    /// <summary>
    /// 用户登录
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 1.1: 验证凭据并返回 JWT Token
    /// - 1.2: 无效凭据返回 AUTH_INVALID_CREDENTIALS
    /// - 1.7: 连续失败5次锁定账号15分钟
    /// </remarks>
    private static async Task<IResult> LoginAsync(
        [FromBody] LoginRequest request,
        IAuthService authService)
    {
        var result = await authService.LoginAsync(request);
        return Results.Ok(ApiResponse<AuthResult>.Ok(result, "登录成功"));
    }

    /// <summary>
    /// 用户注册
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 1.3: 用户名已存在返回 AUTH_USERNAME_EXISTS
    /// - 1.4: 邮箱已被使用返回 AUTH_EMAIL_EXISTS
    /// - 1.5: 密码强度不足返回 AUTH_WEAK_PASSWORD
    /// </remarks>
    private static async Task<IResult> RegisterAsync(
        [FromBody] RegisterRequest request,
        IAuthService authService)
    {
        var result = await authService.RegisterAsync(request);
        return Results.Ok(ApiResponse<AuthResult>.Ok(result, "注册成功"));
    }

    /// <summary>
    /// 刷新 Token
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 1.6: 支持使用 Refresh Token 获取新的 Access Token
    /// </remarks>
    private static async Task<IResult> RefreshTokenAsync(
        [FromBody] RefreshTokenRequest request,
        IAuthService authService)
    {
        var result = await authService.RefreshTokenAsync(request.RefreshToken);
        return Results.Ok(ApiResponse<TokenResult>.Ok(result, "Token 刷新成功"));
    }

    /// <summary>
    /// 用户登出
    /// </summary>
    /// <remarks>
    /// 登出当前用户，清除服务端存储的 Refresh Token
    /// </remarks>
    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        IAuthService authService)
    {
        // 从 JWT Claims 中获取用户 ID
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await authService.LogoutAsync(userId);
        return Results.Ok(ApiResponse<object>.Ok(new { }, "登出成功"));
    }
}

/// <summary>
/// 刷新 Token 请求
/// </summary>
public record RefreshTokenRequest(string RefreshToken);
