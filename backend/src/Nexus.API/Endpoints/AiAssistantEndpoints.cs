using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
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
    private static readonly JsonSerializerOptions SseJsonOptions = new(JsonSerializerDefaults.Web)
    {
        // SSE 文本不嵌 HTML：保留中文原文可减少体积并便于日志排障
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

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

        group.MapPost("/ask/stream", AskStreamAsync)
            .WithName("AskAiAssistantStream")
            .WithSummary("知识库问答（流式 SSE）")
            .WithDescription("与 /ask 相同的检索与多轮上下文，但以 text/event-stream 依次推送 sources / delta / done 事件")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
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

    private static async Task AskStreamAsync(
        [FromBody] AskAiRequest request,
        HttpContext context,
        IAiAssistantService assistantService,
        CancellationToken ct)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        AiAssistantStreamPlan plan;
        try
        {
            plan = await assistantService.PrepareStreamAsync(userId, request, ct);
        }
        catch (AiAssistantNotConfiguredException ex)
        {
            await WriteJsonErrorAsync(context, StatusCodes.Status400BadRequest, ErrorCodes.AiAssistantNotConfigured, ex.Message);
            return;
        }
        catch (ArgumentException ex)
        {
            await WriteJsonErrorAsync(context, StatusCodes.Status400BadRequest, ErrorCodes.InvalidArgument, ex.Message);
            return;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            await WriteJsonErrorAsync(context, StatusCodes.Status502BadGateway, ErrorCodes.AiAssistantUpstreamError, ex.Message);
            return;
        }

        // 先写 SSE 响应头并禁用代理/服务器缓冲，保证增量文本实时到达
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache, no-transform";
        context.Response.Headers["X-Accel-Buffering"] = "no";
        context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        try
        {
            await WriteSseEventAsync(context, "sources",
                new { sources = plan.Sources, usedLlm = plan.UsedLlm, model = plan.Model }, ct);

            if (plan.Deltas == null)
            {
                await WriteSseEventAsync(context, "delta",
                    new { content = plan.ImmediateAnswer ?? string.Empty }, ct);
                await WriteSseEventAsync(context, "done",
                    new { usedLlm = plan.UsedLlm, model = plan.Model }, ct);
                return;
            }

            await foreach (var delta in plan.Deltas.WithCancellation(ct))
            {
                await WriteSseEventAsync(context, "delta", new { content = delta }, ct);
            }
            await WriteSseEventAsync(context, "done", new { usedLlm = true, model = plan.Model }, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 客户端断开/取消，不视为服务端错误
        }
        catch (Exception ex)
        {
            // 响应头已发送：用 error 事件通知前端，而不是重新返回 JSON
            try
            {
                await WriteSseEventAsync(context, "error",
                    new { code = ErrorCodes.AiAssistantUpstreamError, message = ex.Message }, CancellationToken.None);
            }
            catch
            {
                // 连接已断开，忽略
            }
        }
    }

    private static async Task WriteSseEventAsync(
        HttpContext context, string eventName, object payload, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(payload, SseJsonOptions);
        await context.Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", ct);
        await context.Response.Body.FlushAsync(ct);
    }

    private static async Task WriteJsonErrorAsync(
        HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(code, message));
    }
}
