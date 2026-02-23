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
            .WithSummary("获取安全状态");

        // 防火墙规则
        group.MapGet("/firewall", GetFirewallRules)
            .WithName("GetFirewallRules")
            .WithSummary("获取防火墙规则列表");

        group.MapGet("/firewall/{id}", GetFirewallRuleById)
            .WithName("GetFirewallRuleById")
            .WithSummary("获取防火墙规则详情");

        group.MapPost("/firewall", CreateFirewallRule)
            .WithName("CreateFirewallRule")
            .WithSummary("创建防火墙规则");

        group.MapPut("/firewall/{id}", UpdateFirewallRule)
            .WithName("UpdateFirewallRule")
            .WithSummary("更新防火墙规则");

        group.MapDelete("/firewall/{id}", DeleteFirewallRule)
            .WithName("DeleteFirewallRule")
            .WithSummary("删除防火墙规则");

        // 登录保护
        group.MapGet("/login-protection", GetLoginProtection)
            .WithName("GetLoginProtection")
            .WithSummary("获取登录保护设置");

        group.MapPut("/login-protection", UpdateLoginProtection)
            .WithName("UpdateLoginProtection")
            .WithSummary("更新登录保护设置");

        // 两步验证
        group.MapGet("/2fa", GetTwoFactorSettings)
            .WithName("GetTwoFactorSettings")
            .WithSummary("获取两步验证设置");

        group.MapPost("/2fa/enable", EnableTwoFactor)
            .WithName("EnableTwoFactor")
            .WithSummary("启用两步验证");

        group.MapPost("/2fa/verify", VerifyTwoFactor)
            .WithName("VerifyTwoFactor")
            .WithSummary("验证两步验证码");

        group.MapPost("/2fa/disable", DisableTwoFactor)
            .WithName("DisableTwoFactor")
            .WithSummary("禁用两步验证");

        // 安全事件
        group.MapGet("/events", GetSecurityEvents)
            .WithName("GetSecurityEvents")
            .WithSummary("获取安全事件列表");

        // 会话管理
        group.MapGet("/sessions", GetActiveSessions)
            .WithName("GetActiveSessions")
            .WithSummary("获取活跃会话列表");

        group.MapDelete("/sessions/{sessionId}", TerminateSession)
            .WithName("TerminateSession")
            .WithSummary("终止指定会话");

        group.MapPost("/sessions/terminate-all", TerminateAllSessions)
            .WithName("TerminateAllSessions")
            .WithSummary("终止所有其他会话");
    }

    private static async Task<IResult> GetSecurityStatus(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var status = await securityService.GetSecurityStatusAsync(userId, cancellationToken);
        return Results.Ok(new ApiResponse<SecurityStatusDto> { Data = status });
    }

    private static async Task<IResult> GetFirewallRules(
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var rules = await securityService.GetFirewallRulesAsync(cancellationToken);
        return Results.Ok(new ApiResponse<List<FirewallRuleDto>> { Data = rules });
    }

    private static async Task<IResult> GetFirewallRuleById(
        string id,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var rule = await securityService.GetFirewallRuleByIdAsync(id, cancellationToken);
        if (rule == null)
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = "防火墙规则不存在" });
        
        return Results.Ok(new ApiResponse<FirewallRuleDto> { Data = rule });
    }

    private static async Task<IResult> CreateFirewallRule(
        [FromBody] CreateFirewallRuleRequest request,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var rule = await securityService.CreateFirewallRuleAsync(request, cancellationToken);
        return Results.Created($"/api/v1/security/firewall/{rule.Id}", new ApiResponse<FirewallRuleDto> { Data = rule });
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
            return Results.Ok(new ApiResponse<FirewallRuleDto> { Data = rule });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new ApiResponse<object> { Success = false, Message = ex.Message });
        }
    }

    private static async Task<IResult> DeleteFirewallRule(
        string id,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        await securityService.DeleteFirewallRuleAsync(id, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "防火墙规则已删除" });
    }

    private static async Task<IResult> GetLoginProtection(
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var settings = await securityService.GetLoginProtectionAsync(cancellationToken);
        return Results.Ok(new ApiResponse<LoginProtectionDto> { Data = settings });
    }

    private static async Task<IResult> UpdateLoginProtection(
        [FromBody] UpdateLoginProtectionRequest request,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var settings = await securityService.UpdateLoginProtectionAsync(request, cancellationToken);
        return Results.Ok(new ApiResponse<LoginProtectionDto> { Data = settings });
    }

    private static async Task<IResult> GetTwoFactorSettings(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var settings = await securityService.GetTwoFactorSettingsAsync(userId, cancellationToken);
        return Results.Ok(new ApiResponse<TwoFactorSettingsDto> { Data = settings });
    }

    private static async Task<IResult> EnableTwoFactor(
        [FromBody] EnableTwoFactorRequest request,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var response = await securityService.EnableTwoFactorAsync(userId, request, cancellationToken);
        return Results.Ok(new ApiResponse<TwoFactorSetupResponse> { Data = response });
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
            return Results.BadRequest(new ApiResponse<object> { Success = false, Message = "验证码无效" });
        
        return Results.Ok(new ApiResponse<object> { Message = "验证成功" });
    }

    private static async Task<IResult> DisableTwoFactor(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        await securityService.DisableTwoFactorAsync(userId, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "两步验证已禁用" });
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
        return Results.Ok(new ApiResponse<List<SecurityEventDto>> { Data = events });
    }

    private static async Task<IResult> GetActiveSessions(
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var sessions = await securityService.GetActiveSessionsAsync(userId, cancellationToken);
        return Results.Ok(new ApiResponse<List<ActiveSessionDto>> { Data = sessions });
    }

    private static async Task<IResult> TerminateSession(
        string sessionId,
        ClaimsPrincipal user,
        ISecurityService securityService,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        await securityService.TerminateSessionAsync(sessionId, userId, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "会话已终止" });
    }

    private static async Task<IResult> TerminateAllSessions(
        ClaimsPrincipal user,
        ISecurityService securityService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var currentSessionId = httpContext.Request.Headers["X-Session-Id"].FirstOrDefault();
        await securityService.TerminateAllSessionsAsync(userId, currentSessionId, cancellationToken);
        return Results.Ok(new ApiResponse<object> { Message = "所有其他会话已终止" });
    }
}
