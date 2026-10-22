using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 外网访问 API 端点（frpc 反向代理管理）
/// </summary>
public static class RemoteAccessEndpoints
{
    /// <summary>
    /// 注册外网访问相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapRemoteAccessEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/remote-access")
            .WithTags("外网访问")
            .WithDescription("frpc 反向代理管理（无公网 IP 场景的外网访问）")
            .RequireAuthorization();

        group.MapGet("/status", GetStatusAsync)
            .WithName("GetRemoteAccessStatus")
            .WithSummary("外网访问状态")
            .Produces<ApiResponse<RemoteAccessStatus>>(StatusCodes.Status200OK)
            // 状态里含 frps 服务器地址/端口/认证 Token：只对管理员开放，
            // 否则任何登录用户都能读到可用于连接 frps 的凭据。
            .RequireAuthorization("AdminOnly");

        group.MapPut("/config", SaveConfigAsync)
            .WithName("SaveRemoteAccessConfig")
            .WithSummary("保存 frpc 配置（管理员）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/start", StartAsync)
            .WithName("StartRemoteAccess")
            .WithSummary("启动 frpc（管理员）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/stop", StopAsync)
            .WithName("StopRemoteAccess")
            .WithSummary("停止 frpc（管理员）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        return app;
    }

    private static async Task<IResult> GetStatusAsync(IRemoteAccessService service)
    {
        var status = await service.GetStatusAsync();
        return Results.Ok(ApiResponse<RemoteAccessStatus>.Ok(status));
    }

    private static async Task<IResult> SaveConfigAsync(
        [FromBody] RemoteAccessConfig config,
        HttpContext context,
        IRemoteAccessService service)
    {
        if (!context.User.IsInRole("Admin"))
        {
            return Results.Forbid();
        }

        try
        {
            await service.SaveConfigAsync(config);
            return Results.Ok(ApiResponse<object>.Ok(null, "配置已保存"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_CONFIG", ex.Message));
        }
    }

    private static async Task<IResult> StartAsync(
        HttpContext context,
        IRemoteAccessService service)
    {
        if (!context.User.IsInRole("Admin"))
        {
            return Results.Forbid();
        }

        try
        {
            await service.StartAsync();
            return Results.Ok(ApiResponse<object>.Ok(null, "frpc 已启动"));
        }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("START_FAILED", ex.Message));
        }
    }

    private static async Task<IResult> StopAsync(
        HttpContext context,
        IRemoteAccessService service)
    {
        if (!context.User.IsInRole("Admin"))
        {
            return Results.Forbid();
        }

        await service.StopAsync();
        return Results.Ok(ApiResponse<object>.Ok(null, "frpc 已停止"));
    }
}
