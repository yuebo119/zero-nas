using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 安全中心 API 端点
/// </summary>
public static class SecurityEndpoints
{
    public static void MapSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/security")
            .WithTags("安全中心")
            .RequireAuthorization();

        // 安全状态
        group.MapGet("/status", GetSecurityStatus)
            .WithName("GetSecurityStatus")
            .WithSummary("获取安全状态")
            .WithDescription("获取系统整体安全状态概览")
            .Produces<ApiResponse<SecurityStatusDto>>(StatusCodes.Status200OK);

        // 防火墙规则
        group.MapGet("/firewall", GetFirewallRules)
            .WithName("GetFirewallRules")
            .WithSummary("获取防火墙规则列表")
            .WithDescription("获取所有配置的防火墙规则，支持分页")
            .Produces<ApiResponse<PagedResult<FirewallRuleDto>>>(StatusCodes.Status200OK);

        group.MapGet("/firewall/{id}", GetFirewallRuleById)
            .WithName("GetFirewallRuleById")
            .WithSummary("获取防火墙规则详情")
            .WithDescription("根据 ID 获取防火墙规则详细信息")
            .Produces<ApiResponse<FirewallRuleDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/firewall", CreateFirewallRule)
            .WithName("CreateFirewallRule")
            .WithSummary("创建防火墙规则")
            .WithDescription("创建新的 IP 白名单/黑名单规则")
            .Produces<ApiResponse<FirewallRuleDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPut("/firewall/{id}", UpdateFirewallRule)
            .WithName("UpdateFirewallRule")
            .WithSummary("更新防火墙规则")
            .WithDescription("更新指定的防火墙规则")
            .Produces<ApiResponse<FirewallRuleDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapDelete("/firewall/{id}", DeleteFirewallRule)
            .WithName("DeleteFirewallRule")
            .WithSummary("删除防火墙规则")
            .WithDescription("删除指定的防火墙规则")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 登录保护
        group.MapGet("/login-protection", GetLoginProtection)
            .WithName("GetLoginProtection")
            .WithSummary("获取登录保护设置")
            .WithDescription("获取登录失败锁定策略配置")
            .Produces<ApiResponse<LoginProtectionDto>>(StatusCodes.Status200OK);

        group.MapPut("/login-protection", UpdateLoginProtection)
            .WithName("UpdateLoginProtection")
            .WithSummary("更新登录保护设置")
            .WithDescription("更新登录失败锁定策略配置")
            .Produces<ApiResponse<LoginProtectionDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // 两步验证
        group.MapGet("/2fa", GetTwoFactorSettings)
            .WithName("GetTwoFactorSettings")
            .WithSummary("获取两步验证设置")
            .WithDescription("获取当前用户的两步验证配置状态")
            .Produces<ApiResponse<TwoFactorSettingsDto>>(StatusCodes.Status200OK);

        group.MapPost("/2fa/enable", EnableTwoFactor)
            .WithName("EnableTwoFactor")
            .WithSummary("启用两步验证")
            .WithDescription("为当前用户启用 TOTP 两步验证，返回密钥和二维码")
            .Produces<ApiResponse<TwoFactorSetupResponse>>(StatusCodes.Status200OK);

        group.MapPost("/2fa/verify", VerifyTwoFactor)
            .WithName("VerifyTwoFactor")
            .WithSummary("验证两步验证码")
            .WithDescription("验证 TOTP 验证码，完成两步验证启用流程")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/2fa/disable", DisableTwoFactor)
            .WithName("DisableTwoFactor")
            .WithSummary("禁用两步验证")
            .WithDescription("禁用当前用户的两步验证")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        // 安全事件
        group.MapGet("/events", GetSecurityEvents)
            .WithName("GetSecurityEvents")
            .WithSummary("获取安全事件列表")
            .WithDescription("获取系统安全事件日志，支持分页和筛选")
            .Produces<ApiResponse<PagedResult<SecurityEventDto>>>(StatusCodes.Status200OK);

        // 会话管理
        group.MapGet("/sessions", GetActiveSessions)
            .WithName("GetActiveSessions")
            .WithSummary("获取活跃会话列表")
            .WithDescription("获取当前用户的所有活跃登录会话")
            .Produces<ApiResponse<List<ActiveSessionDto>>>(StatusCodes.Status200OK);

        group.MapDelete("/sessions/{sessionId}", TerminateSession)
            .WithName("TerminateSession")
            .WithSummary("终止指定会话")
            .WithDescription("终止指定的登录会话")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/sessions/terminate-all", TerminateAllSessions)
            .WithName("TerminateAllSessions")
            .WithSummary("终止所有其他会话")
            .WithDescription("终止除当前会话外的所有其他活跃会话")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);
    }

    private static async Task<IResult> GetSecurityStatus(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var status = await securityService.GetSecurityStatusAsync(userId, cancellationToken);
        return Results.Ok(ApiResponse<SecurityStatusDto>.Ok(status));
    }

    private static async Task<IResult> GetFirewallRules(
        ISecurityService securityService,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var rules = await securityService.GetFirewallRulesAsync(page, pageSize, cancellationToken);
        return Results.Ok(ApiResponse<PagedResult<FirewallRuleDto>>.Ok(rules));
    }

    private static async Task<IResult> GetFirewallRuleById(
        string id,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var rule = await securityService.GetFirewallRuleByIdAsync(id, cancellationToken);
        if (rule == null)
            return Results.NotFound(ApiResponse<object>.Fail("NOT_FOUND", "防火墙规则不存在"));
        
        return Results.Ok(ApiResponse<FirewallRuleDto>.Ok(rule));
    }

    private static async Task<IResult> CreateFirewallRule(
        [FromBody] CreateFirewallRuleRequest request,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var rule = await securityService.CreateFirewallRuleAsync(request, cancellationToken);
        return Results.Created($"/api/v1/security/firewall/{rule.Id}", ApiResponse<FirewallRuleDto>.Ok(rule));
    }

    private static async Task<IResult> UpdateFirewallRule(
        string id,
        [FromBody] UpdateFirewallRuleRequest request,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        try
        {
            var rule = await securityService.UpdateFirewallRuleAsync(id, request, cancellationToken);
            return Results.Ok(ApiResponse<FirewallRuleDto>.Ok(rule));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("NOT_FOUND", ex.Message));
        }
    }

    private static async Task<IResult> DeleteFirewallRule(
        string id,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        await securityService.DeleteFirewallRuleAsync(id, cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(new { }, "防火墙规则已删除"));
    }

    private static async Task<IResult> GetLoginProtection(
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var settings = await securityService.GetLoginProtectionAsync(cancellationToken);
        return Results.Ok(ApiResponse<LoginProtectionDto>.Ok(settings));
    }

    private static async Task<IResult> UpdateLoginProtection(
        [FromBody] UpdateLoginProtectionRequest request,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var settings = await securityService.UpdateLoginProtectionAsync(request, cancellationToken);
        return Results.Ok(ApiResponse<LoginProtectionDto>.Ok(settings));
    }

    private static async Task<IResult> GetTwoFactorSettings(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var settings = await securityService.GetTwoFactorSettingsAsync(userId, cancellationToken);
        return Results.Ok(ApiResponse<TwoFactorSettingsDto>.Ok(settings));
    }

    private static async Task<IResult> EnableTwoFactor(
        [FromBody] EnableTwoFactorRequest request,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var response = await securityService.EnableTwoFactorAsync(userId, request, cancellationToken);
        return Results.Ok(ApiResponse<TwoFactorSetupResponse>.Ok(response));
    }

    private static async Task<IResult> VerifyTwoFactor(
        [FromBody] VerifyTwoFactorRequest request,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var isValid = await securityService.VerifyTwoFactorCodeAsync(userId, request.Code, cancellationToken);
        
        if (!isValid)
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_CODE", "验证码无效"));
        
        return Results.Ok(ApiResponse<object>.Ok(new { }, "验证成功"));
    }

    private static async Task<IResult> DisableTwoFactor(
        [FromBody] DisableTwoFactorRequest request,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("CODE_REQUIRED", "请输入当前验证码或备份码"));
        }

        // 敏感操作再认证：仅凭会话不能关闭 2FA，防止被盗会话直接降级安全设置
        var verified = await securityService.VerifyTwoFactorCodeAsync(userId, request.Code, cancellationToken);
        if (!verified)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_CODE", "验证码无效"));
        }

        await securityService.DisableTwoFactorAsync(userId, cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(new { }, "两步验证已禁用"));
    }

    private static async Task<IResult> GetSecurityEvents(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        ISecurityService securityService = null!,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var events = await securityService.GetSecurityEventsAsync(page, pageSize, cancellationToken);
        return Results.Ok(ApiResponse<PagedResult<SecurityEventDto>>.Ok(events));
    }

    private static async Task<IResult> GetActiveSessions(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var sessions = await securityService.GetActiveSessionsAsync(userId, cancellationToken);

        // 「当前会话」由 access token 的 sid claim 判定：服务层拿不到请求上下文，
        // 这里补齐。缺了这个标记，前端会把当前会话也列成「其他会话」并给出踢出按钮。
        var currentSessionId = user.FindFirst("sid")?.Value;
        var mapped = !string.IsNullOrEmpty(currentSessionId)
            ? sessions.Select(s => s with { IsCurrent = s.Id == currentSessionId }).ToList()
            : sessions;

        return Results.Ok(ApiResponse<List<ActiveSessionDto>>.Ok(mapped));
    }

    private static async Task<IResult> TerminateSession(
        string sessionId,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        await securityService.TerminateSessionAsync(sessionId, userId, cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(new { }, "会话已终止"));
    }

    private static async Task<IResult> TerminateAllSessions(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

        // 当前会话从 access token 的 sid claim 取。原先读 X-Session-Id 请求头，
        // 但前端从不发这个头，导致「终止其他会话」把当前会话也删掉，
        // 列表随即清空而用户仍处于登录态。
        var currentSessionId = user.FindFirst("sid")?.Value;

        await securityService.TerminateAllSessionsAsync(userId, currentSessionId, cancellationToken);
        return Results.Ok(ApiResponse<object>.Ok(new { }, "所有其他会话已终止"));
    }
}
