using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// WebAuthn/Passkey API 端点
/// 注册（登录后）与免密登录（匿名）均为两阶段流程
/// </summary>
public static class WebAuthnEndpoints
{
    /// <summary>
    /// 注册 WebAuthn 相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapWebAuthnEndpoints(this IEndpointRouteBuilder app)
    {
        // ============ 注册与管理（需登录） ============
        var authorized = app.MapGroup("/api/v1/auth/passkeys")
            .WithTags("Passkey")
            .WithDescription("WebAuthn/Passkey 注册与管理（需登录）")
            .RequireAuthorization();

        authorized.MapPost("/register/begin", BeginRegistrationAsync)
            .WithName("BeginPasskeyRegistration")
            .WithSummary("开始注册 Passkey")
            .WithDescription("返回 CredentialCreateOptions JSON，交浏览器 navigator.credentials.create()")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        authorized.MapPost("/register/complete", CompleteRegistrationAsync)
            .WithName("CompletePasskeyRegistration")
            .WithSummary("完成注册 Passkey")
            .WithDescription("请求体为 authenticator attestation 原始 JSON；nickname 通过查询参数传入")
            .Produces<ApiResponse<PasskeyCredentialDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        authorized.MapGet("/", ListCredentialsAsync)
            .WithName("ListPasskeys")
            .WithSummary("我的 Passkey 列表")
            .Produces<ApiResponse<List<PasskeyCredentialDto>>>(StatusCodes.Status200OK);

        authorized.MapDelete("/{id}", DeleteCredentialAsync)
            .WithName("DeletePasskey")
            .WithSummary("删除 Passkey")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        // ============ 免密登录（匿名） ============
        app.MapPost("/api/v1/auth/passkeys/login/begin", BeginLoginAsync)
            .WithTags("Passkey")
            .WithSummary("开始 Passkey 登录")
            .WithDescription("返回 AssertionOptions JSON，交浏览器 navigator.credentials.get()")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .RequireRateLimiting("anonymous")
            .AllowAnonymous();

        app.MapPost("/api/v1/auth/passkeys/login/complete", CompleteLoginAsync)
            .WithTags("Passkey")
            .WithSummary("完成 Passkey 登录")
            .WithDescription("请求体为 authenticator assertion 原始 JSON；成功后返回 JWT 双令牌")
            .Produces<ApiResponse<TokenResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .RequireRateLimiting("anonymous")
            .AllowAnonymous();

        return app;
    }

    private static async Task<IResult> BeginRegistrationAsync(
        HttpContext context,
        IWebAuthnService webAuthnService)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var options = await webAuthnService.BeginRegistrationAsync(userId);
            return Results.Content(options, "application/json");
        }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PASSKEY_BEGIN_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> CompleteRegistrationAsync(
        HttpContext context,
        IWebAuthnService webAuthnService,
        [FromQuery] string? nickname)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var body = await new StreamReader(context.Request.Body).ReadToEndAsync();

        try
        {
            var credential = await webAuthnService.CompleteRegistrationAsync(userId, body, nickname);
            return Results.Ok(ApiResponse<PasskeyCredentialDto>.Ok(credential, "Passkey 注册成功"));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or JsonException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PASSKEY_REGISTER_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> ListCredentialsAsync(
        HttpContext context,
        IWebAuthnService webAuthnService)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var credentials = await webAuthnService.ListCredentialsAsync(userId);
        return Results.Ok(ApiResponse<List<PasskeyCredentialDto>>.Ok(credentials));
    }

    private static async Task<IResult> DeleteCredentialAsync(
        string id,
        HttpContext context,
        IWebAuthnService webAuthnService)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await webAuthnService.DeleteCredentialAsync(id, userId);
        return Results.Ok(ApiResponse<object>.Ok(null, "Passkey 已删除"));
    }

    private static async Task<IResult> BeginLoginAsync(
        [FromBody] PasskeyLoginBeginRequest request,
        IWebAuthnService webAuthnService)
    {
        try
        {
            var options = await webAuthnService.BeginLoginAsync(request.Username);
            return Results.Content(options, "application/json");
        }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PASSKEY_BEGIN_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> CompleteLoginAsync(
        [FromBody] PasskeyLoginCompleteRequest request,
        HttpContext context,
        IWebAuthnService webAuthnService)
    {
        try
        {
            var tokens = await webAuthnService.CompleteLoginAsync(
                request.Username, request.ClientResponseJson, request.ChallengeId, request.TwoFactorCode);

            // 与口令登录一致地写入 httpOnly Cookie：此前只返回响应体令牌，
            // 前端无法建立 Cookie 会话，刷新页面即丢失登录态。
            AuthEndpoints.SetAuthCookies(context, tokens);

            return Results.Ok(ApiResponse<TokenResult>.Ok(tokens, "登录成功"));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or JsonException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PASSKEY_LOGIN_FAILED", ex.Message));
        }
    }
}

/// <summary>
/// Passkey 登录开始请求
/// </summary>
public record PasskeyLoginBeginRequest(string Username);

/// <summary>
/// Passkey 登录完成请求（ClientResponseJson 为 authenticator assertion 原始 JSON 字符串）。
/// 账号启用两步验证时必须同时提供 TwoFactorCode。
/// </summary>
public record PasskeyLoginCompleteRequest(string Username, string ClientResponseJson, string ChallengeId, string? TwoFactorCode = null);
