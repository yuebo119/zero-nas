using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Shared.Constants;

namespace Nexus.API.Endpoints;

/// <summary>
/// AI 助手 API 端点：本地知识库问答（OpenAI 兼容 BYOM 模型 + Lucene 检索引用）
/// </summary>
public static class AiAssistantEndpoints
{
    public static IEndpointRouteBuilder MapAiAssistantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/ai/assistant")
            .WithTags("AI 助手")
            .WithDescription("基于 OpenAI 兼容模型与全文检索的本地知识库问答")
            .RequireAuthorization();

        group.MapGet("/status", GetStatusAsync)
            .WithName("GetAiAssistantStatus")
            .WithSummary("获取 AI 助手状态")
            .WithDescription("返回助手是否已配置启用、模型名称与全文索引文档数（不含密钥）")
            .Produces<ApiResponse<AiAssistantStatusDto>>(StatusCodes.Status200OK);

        group.MapGet("/config", GetConfigAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("GetAiAssistantConfig")
            .WithSummary("获取 AI 助手配置（管理员）")
            .WithDescription("返回模型服务地址、模型名称与 API Key 掩码，绝不返回明文密钥")
            .Produces<ApiResponse<AiAssistantConfigDto>>(StatusCodes.Status200OK);

        group.MapPut("/config", UpdateConfigAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("UpdateAiAssistantConfig")
            .WithSummary("更新 AI 助手配置（管理员）")
            .WithDescription("更新 OpenAI 兼容服务地址、模型与 API Key；apiKey 为 null 保持原值，空串清除")
            .Produces<ApiResponse<AiAssistantConfigDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        group.MapPost("/test", TestConnectionAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("TestAiAssistantConnection")
            .WithSummary("测试模型连接（管理员）")
            .WithDescription("使用已保存配置向模型发起一次最小对话，验证连通性与鉴权")
            .Produces<ApiResponse<AiAssistantTestResponse>>(StatusCodes.Status200OK);

        group.MapPost("/ask", AskAsync)
            .WithName("AskAiAssistant")
            .WithSummary("知识库问答")
            .WithDescription("在当前用户自己的文件（文件名/正文/图片 OCR）中检索资料并由模型生成带引用的回答")
            .Produces<ApiResponse<AskAiResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status502BadGateway);

        return app;
    }

    private static async Task<IResult> GetStatusAsync(
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        var status = await assistantService.GetStatusAsync(ct);
        return Results.Ok(ApiResponse<AiAssistantStatusDto>.Ok(status));
    }

    private static async Task<IResult> GetConfigAsync(
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        var config = await assistantService.GetConfigAsync(ct);
        return Results.Ok(ApiResponse<AiAssistantConfigDto>.Ok(config));
    }

    private static async Task<IResult> UpdateConfigAsync(
        [FromBody] UpdateAiAssistantConfigRequest request,
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        try
        {
            var config = await assistantService.UpdateConfigAsync(request, ct);
            return Results.Ok(ApiResponse<AiAssistantConfigDto>.Ok(config, "AI 助手配置已保存"));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail(ErrorCodes.AiAssistantConfigInvalid, ex.Message));
        }
    }

    private static async Task<IResult> TestConnectionAsync(
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        var result = await assistantService.TestConnectionAsync(ct);
        return Results.Ok(ApiResponse<AiAssistantTestResponse>.Ok(result));
    }

    private static async Task<IResult> AskAsync(
        [FromBody] AskAiRequest request,
        HttpContext context,
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var result = await assistantService.AskAsync(userId, request, ct);
            return Results.Ok(ApiResponse<AskAiResponse>.Ok(result));
        }
        catch (AiAssistantNotConfiguredException ex)
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail(ErrorCodes.AiAssistantNotConfigured, ex.Message));
        }
        catch (AiAssistantUpstreamException ex)
        {
            return Results.Json(
                ApiResponse<object>.Fail(ErrorCodes.AiAssistantUpstreamError, ex.Message),
                statusCode: StatusCodes.Status502BadGateway);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(
                ApiResponse<object>.Fail(ErrorCodes.InvalidArgument, ex.Message));
        }
    }
}
