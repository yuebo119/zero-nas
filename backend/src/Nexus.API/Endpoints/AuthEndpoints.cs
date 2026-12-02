using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Nexus.API.Filters;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 认证 API 端点
/// 提供用户登录、注册、Token 刷新、登出等功能
/// Token 通过 httpOnly Cookie 传输，防止 XSS 窃取
/// </summary>
public static class AuthEndpoints
{
    // Cookie 名称常量
    private const string AccessTokenCookie = "nexus_access_token";
    private const string RefreshTokenCookie = "nexus_refresh_token";
    private const string CsrfTokenCookie = "nexus_csrf_token";

    /// <summary>
    /// 注册认证相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth")
            .WithTags("认证")
            .WithDescription("用户认证相关接口");

        // GET /api/v1/auth/captcha - 获取一次性登录验证码
        group.MapGet("/captcha", GetCaptcha)
            .WithName("GetLoginCaptcha")
            .WithSummary("获取登录验证码")
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        // POST /api/v1/auth/login - 用户登录
        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("用户登录")
            .WithDescription("使用用户名和密码进行登录，返回 JWT Token（通过 httpOnly Cookie）")
            .Produces<ApiResponse<AuthResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden)
            .AllowAnonymous()
            .RequireRateLimiting("auth")
            .WithValidation<LoginRequest>();

        // POST /api/v1/auth/register - 用户注册
        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("用户注册")
            .WithDescription("注册新用户账号，返回 JWT Token（通过 httpOnly Cookie）")
            .Produces<ApiResponse<AuthResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict)
            .AllowAnonymous()
            .RequireRateLimiting("auth")
            .WithValidation<RegisterRequest>();

        // POST /api/v1/auth/refresh - 刷新 Token
        group.MapPost("/refresh", RefreshTokenAsync)
            .WithName("RefreshToken")
            .WithSummary("刷新 Token")
            .WithDescription("使用 Refresh Token（从 Cookie 读取）获取新的 Access Token")
            .Produces<ApiResponse<TokenResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        // POST /api/v1/auth/logout - 用户登出
        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("用户登出")
            .WithDescription("登出当前用户，清除 Cookie 和服务端 Refresh Token")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        return app;
    }

    /// <summary>
    /// 用户登录
    /// </summary>
    private static async Task<IResult> GetCaptcha(
        [FromQuery] string username,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 50)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_USERNAME", "用户名无效"));
        }

        var challenge = await securityService.CreateCaptchaChallengeAsync(username, cancellationToken);
        return Results.Ok(ApiResponse<CaptchaChallengeDto>.Ok(challenge));
    }

    private static async Task<IResult> LoginAsync(
        HttpContext httpContext,
        [FromBody] LoginRequest request,
        IAuthService authService,
        CancellationToken ct)
    {
        var result = await authService.LoginAsync(request);

        // 设置 httpOnly Cookie
        SetAuthCookies(httpContext, result.Tokens);

        return Results.Ok(ApiResponse<AuthResult>.Ok(result, "登录成功"));
    }

    /// <summary>
    /// 用户注册
    /// </summary>
    private static async Task<IResult> RegisterAsync(
        HttpContext httpContext,
        [FromBody] RegisterRequest request,
        IAuthService authService,
        CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request);

        // 设置 httpOnly Cookie
        SetAuthCookies(httpContext, result.Tokens);

        return Results.Ok(ApiResponse<AuthResult>.Ok(result, "注册成功"));
    }

    /// <summary>
    /// 刷新 Token
    /// 优先从 Cookie 读取 Refresh Token，回退到请求体
    /// </summary>
    private static async Task<IResult> RefreshTokenAsync(
        HttpContext httpContext,
        IAuthService authService,
        CancellationToken ct)
    {
        // 优先从 Cookie 读取 Refresh Token
        var refreshToken = httpContext.Request.Cookies[RefreshTokenCookie];

        // 回退：从请求体读取（向后兼容）
        if (string.IsNullOrEmpty(refreshToken))
        {
            try
            {
                var body = await httpContext.Request.ReadFromJsonAsync<RefreshTokenRequest>();
                refreshToken = body?.RefreshToken;
            }
            catch (Exception ex) { _ = ex; /* 请求体非 JSON 或格式不匹配，静默回退到 Cookie */ }
        }

        if (string.IsNullOrEmpty(refreshToken))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_001", "Refresh Token 缺失"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await authService.RefreshTokenAsync(refreshToken);

        // 设置新的 httpOnly Cookie
        SetAuthCookies(httpContext, result);

        return Results.Ok(ApiResponse<TokenResult>.Ok(result, "Token 刷新成功"));
    }

    /// <summary>
    /// 用户登出
    /// </summary>
    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        IAuthService authService,
        CancellationToken ct)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await authService.LogoutAsync(userId);

        // 清除认证 Cookie
        ClearAuthCookies(httpContext);

        return Results.Ok(ApiResponse<object>.Ok(new { }, "登出成功"));
    }

    /// <summary>
    /// 设置认证 Cookie（httpOnly + Secure + SameSite=Lax）
    /// Access Token: httpOnly Cookie（不可被 JS 读取）
    /// Refresh Token: httpOnly Cookie（不可被 JS 读取）
    /// CSRF Token: 非 httpOnly Cookie（前端可读，用于 Double Submit）
    ///
    /// Secure 按当前请求 scheme 判定，而不是按 ASPNETCORE_ENVIRONMENT：
    /// 只要环境是 Production 就设 Secure，会让明文 HTTP 部署（compose 默认只暴露
    /// 5000 端口、无 TLS 终止）下浏览器拒绝保存 Cookie，登录态完全建立不起来。
    /// 反向代理下 Request.IsHttps 由 ForwardedHeaders（受信代理时）按 X-Forwarded-Proto 改写。
    /// </summary>
    internal static void SetAuthCookies(HttpContext context, TokenResult tokens)
    {
        // Access Token Cookie
        // Path 必须为 "/"：SignalR 协商在 /hubs/*，若 Cookie 限定 /api
        // 浏览器不会把令牌带到 Hub，跨源实时连接会一直 401。
        context.Response.Cookies.Append(AccessTokenCookie, tokens.AccessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromSeconds(tokens.ExpiresIn)
        });

        // Refresh Token Cookie（MaxAge 与服务端过期时间一致）
        var refreshTokenExpDays = int.TryParse(
            Environment.GetEnvironmentVariable("JWT__REFRESHTOKENEXPIRATIONDAYS"), out var days) ? days : 7;
        context.Response.Cookies.Append(RefreshTokenCookie, tokens.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth",
            MaxAge = TimeSpan.FromDays(refreshTokenExpDays)
        });

        // CSRF Token Cookie（非 httpOnly，前端可读）— 使用加密安全随机数
        var csrfToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        context.Response.Cookies.Append(CsrfTokenCookie, csrfToken, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromSeconds(tokens.ExpiresIn)
        });
    }

    /// <summary>
    /// 清除认证 Cookie
    /// </summary>
    private static void ClearAuthCookies(HttpContext context)
    {
        context.Response.Cookies.Append(AccessTokenCookie, "", new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = DateTimeOffset.UnixEpoch
        });
        context.Response.Cookies.Append(RefreshTokenCookie, "", new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth",
            Expires = DateTimeOffset.UnixEpoch
        });
        context.Response.Cookies.Append(CsrfTokenCookie, "", new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = DateTimeOffset.UnixEpoch
        });
    }
}

/// <summary>
/// 刷新 Token 请求（向后兼容）
/// </summary>
public record RefreshTokenRequest(string RefreshToken);
