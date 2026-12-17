using System.Net;
using System.Text;
using System.Text.Json;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using Xunit;

namespace Nexus.Tests.Unit.Infrastructure.AI;

/// <summary>
/// OpenAI 兼容对话客户端测试：请求形状（路径/鉴权/模型）与错误响应映射。
/// </summary>
public class OpenAiCompatibleLlmClientTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            LastBody = request.Content == null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private static LlmChatRequest CreateRequest() => new(
        "http://localhost:11434/v1/",
        "qwen2.5:7b",
        "sk-test-key",
        "你是助手",
        "问题内容");

    [Fact]
    public async Task ChatAsync_发送标准OpenAI协议请求并解析回答()
    {
        const string responseBody = """
            {"choices":[{"message":{"role":"assistant","content":"这是回答"}}]}
            """;
        var handler = new StubHandler(HttpStatusCode.OK, responseBody);
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var answer = await client.ChatAsync(CreateRequest());

        answer.Should().Be("这是回答");
        handler.LastRequest!.RequestUri!.ToString().Should().Be("http://localhost:11434/v1/chat/completions");
        handler.LastRequest.Headers.Authorization!.ToString().Should().Be("Bearer sk-test-key");
        using var doc = JsonDocument.Parse(handler.LastBody!);
        doc.RootElement.GetProperty("model").GetString().Should().Be("qwen2.5:7b");
        doc.RootElement.GetProperty("messages").GetArrayLength().Should().Be(2);
        doc.RootElement.GetProperty("stream").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ChatAsync_BaseUrl已含chat路径时不重复拼接()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"}}]}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        await client.ChatAsync(CreateRequest() with { BaseUrl = "http://localhost:8080/v1/chat/completions" });

        handler.LastRequest!.RequestUri!.ToString().Should().Be("http://localhost:8080/v1/chat/completions");
    }

    [Fact]
    public async Task ChatAsync_无ApiKey时不发Authorization头()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"}}]}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        await client.ChatAsync(CreateRequest() with { ApiKey = "" });

        handler.LastRequest!.Headers.Authorization.Should().BeNull();
    }

    [Fact]
    public async Task ChatAsync_上游错误状态码映射为上游异常()
    {
        var handler = new StubHandler(HttpStatusCode.Unauthorized, """{"error":"invalid api key"}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var act = async () => await client.ChatAsync(CreateRequest());

        var ex = await act.Should().ThrowAsync<AiAssistantUpstreamException>();
        ex.Which.Message.Should().Contain("401");
    }

    [Fact]
    public async Task ChatAsync_响应缺少choices时映射为上游异常()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"foo":"bar"}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var act = async () => await client.ChatAsync(CreateRequest());

        await act.Should().ThrowAsync<AiAssistantUpstreamException>();
    }

    [Fact]
    public async Task ChatAsync_非JSON响应映射为上游异常()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "<html>bad gateway</html>");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var act = async () => await client.ChatAsync(CreateRequest());

        await act.Should().ThrowAsync<AiAssistantUpstreamException>();
    }

    [Fact]
    public async Task ChatAsync_携带历史消息时按顺序发送system_history_user()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"}}]}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));
        var request = CreateRequest() with
        {
            History =
            [
                new LlmChatMessage("user", "第一问"),
                new LlmChatMessage("assistant", "第一答")
            ]
        };

        await client.ChatAsync(request);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var messages = doc.RootElement.GetProperty("messages");
        messages.GetArrayLength().Should().Be(4);
        messages[0].GetProperty("role").GetString().Should().Be("system");
        messages[1].GetProperty("role").GetString().Should().Be("user");
        messages[1].GetProperty("content").GetString().Should().Be("第一问");
        messages[2].GetProperty("role").GetString().Should().Be("assistant");
        messages[3].GetProperty("role").GetString().Should().Be("user");
        messages[3].GetProperty("content").GetString().Should().Be("问题内容");
    }

    [Fact]
    public async Task ChatStreamAsync_解析SSE增量并忽略心跳与结束标记()
    {
        const string sse = """
            data: {"choices":[{"delta":{"role":"assistant"}}]}

            data: {"choices":[{"delta":{"content":"你好"}}]}

            : keep-alive

            data: {"choices":[{"delta":{"content":"世界"}}]}

            data: [DONE]

            """;
        var handler = new StubHandler(HttpStatusCode.OK, sse);
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var chunks = new List<string>();
        await foreach (var chunk in client.ChatStreamAsync(CreateRequest()))
        {
            chunks.Add(chunk);
        }

        chunks.Should().Equal("你好", "世界");
        using var doc = JsonDocument.Parse(handler.LastBody!);
        doc.RootElement.GetProperty("stream").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("messages").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task ChatStreamAsync_上游非2xx应抛出上游异常()
    {
        var handler = new StubHandler(HttpStatusCode.ServiceUnavailable, """{"error":"overloaded"}""");
        var client = new OpenAiCompatibleLlmClient(new HttpClient(handler));

        var act = async () =>
        {
            await foreach (var _ in client.ChatStreamAsync(CreateRequest()))
            {
            }
        };

        var ex = await act.Should().ThrowAsync<AiAssistantUpstreamException>();
        ex.Which.Message.Should().Contain("503");
    }
}
