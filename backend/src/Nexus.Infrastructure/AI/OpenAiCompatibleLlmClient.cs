using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// OpenAI Chat Completions 兼容协议的对话模型客户端。
/// 本地 Ollama（http://localhost:11434/v1）、llama.cpp server、vLLM 与云端 OpenAI
/// 兼容服务均可复用；BaseUrl 应包含版本前缀（如 .../v1），此处追加 /chat/completions。
/// </summary>
public class OpenAiCompatibleLlmClient(HttpClient http) : ILlmClient
{
    public async Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct = default)
    {
        var baseUrl = request.BaseUrl.Trim().TrimEnd('/');
        var endpoint = baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? baseUrl
            : $"{baseUrl}/chat/completions";

        var payload = new
        {
            model = request.Model,
            messages = new[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.UserPrompt }
            },
            temperature = 0.2,
            stream = false
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey.Trim());
        }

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

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
