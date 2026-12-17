using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// OpenAI Chat Completions 兼容协议的对话模型客户端。
/// 本地 Ollama（http://localhost:11434/v1）、llama.cpp server、vLLM 与云端 OpenAI
/// 兼容服务均可复用；BaseUrl 应包含版本前缀（如 .../v1），此处追加 /chat/completions。
/// 支持非流式与 SSE 流式（stream:true）两种响应。
/// </summary>
public class OpenAiCompatibleLlmClient(HttpClient http) : ILlmClient
{
    public async Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct = default)
    {
        using var message = CreateHttpRequest(request, stream: false);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            throw new AiAssistantUpstreamException($"无法连接模型服务：{ex.Message}", ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new AiAssistantUpstreamException(
                    $"模型服务返回 {(int)response.StatusCode}: {Truncate(body, 300)}");
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0
                    || !choices[0].TryGetProperty("message", out var messageElement)
                    || !messageElement.TryGetProperty("content", out var contentElement))
                {
                    throw new AiAssistantUpstreamException("模型服务响应缺少 choices[0].message.content");
                }

                var content = contentElement.GetString();
                if (string.IsNullOrWhiteSpace(content))
                {
                    throw new AiAssistantUpstreamException("模型返回了空回答");
                }

                return content.Trim();
            }
            catch (JsonException ex)
            {
                throw new AiAssistantUpstreamException($"模型服务响应不是合法 JSON：{ex.Message}", ex);
            }
        }
    }

    public async IAsyncEnumerable<string> ChatStreamAsync(
        LlmChatRequest request, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var message = CreateHttpRequest(request, stream: true);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            throw new AiAssistantUpstreamException($"无法连接模型服务：{ex.Message}", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                throw new AiAssistantUpstreamException(
                    $"模型服务返回 {(int)response.StatusCode}: {Truncate(errorBody, 300)}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (true)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line == null)
                {
                    break;
                }
                if (!line.StartsWith("data:", StringComparison.Ordinal))
                {
                    continue;
                }

                var data = line[5..].Trim();
                if (data.Length == 0)
                {
                    continue;
                }
                if (data == "[DONE]")
                {
                    break;
                }

                var delta = TryReadDelta(data);
                if (!string.IsNullOrEmpty(delta))
                {
                    yield return delta;
                }
            }
        }
    }

    private static string? TryReadDelta(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (doc.RootElement.TryGetProperty("choices", out var choices)
                && choices.ValueKind == JsonValueKind.Array
                && choices.GetArrayLength() > 0
                && choices[0].TryGetProperty("delta", out var delta)
                && delta.ValueKind == JsonValueKind.Object
                && delta.TryGetProperty("content", out var content)
                && content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }
        }
        catch (JsonException)
        {
            // 心跳/注释行或非标准事件，忽略
        }
        return null;
    }

    private static HttpRequestMessage CreateHttpRequest(LlmChatRequest request, bool stream)
    {
        var endpoint = ResolveEndpoint(request.BaseUrl);

        var messages = new List<object>
        {
            new { role = "system", content = request.SystemPrompt }
        };
        if (request.History is { Count: > 0 })
        {
            foreach (var item in request.History)
            {
                messages.Add(new
                {
                    role = item.Role == "assistant" ? "assistant" : "user",
                    content = item.Content
                });
            }
        }
        messages.Add(new { role = "user", content = request.UserPrompt });

        var payload = new
        {
            model = request.Model,
            messages,
            temperature = 0.2,
            stream
        };

        var message = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey.Trim());
        }
        return message;
    }

    private static string ResolveEndpoint(string baseUrl)
    {
        var normalized = baseUrl.Trim().TrimEnd('/');
        return normalized.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : $"{normalized}/chat/completions";
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
