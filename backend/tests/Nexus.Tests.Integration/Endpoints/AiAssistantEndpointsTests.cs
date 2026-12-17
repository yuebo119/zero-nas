using System.Net;
using System.Net.Http.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// AI 助手端点集成测试：
/// 锁定管理员配置权限、密钥绝不明文返回、未配置问答的错误码与普通用户可读状态。
/// </summary>
public class AiAssistantEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private async Task<string> GetAdminTokenAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123",
            rememberMe = false
        });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        return result!.Data!.Tokens.AccessToken;
    }

    [Fact]
    public async Task Status_普通用户应可读取且初始为未配置()
    {
        var token = await RegisterAndLoginAsync($"assistant_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.GetAsync("/api/v1/ai/assistant/status");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("\"configured\":false");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Config_普通用户访问应返回403()
    {
        var token = await RegisterAndLoginAsync($"assistant_cfg_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.GetAsync("/api/v1/ai/assistant/config");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    private async Task ResetAssistantConfigAsync()
    {
        var adminToken = await GetAdminTokenAsync();
        SetAuthHeader(adminToken);
        try
        {
            var response = await Client.PutAsJsonAsync("/api/v1/ai/assistant/config", new
            {
                enabled = false,
                baseUrl = "",
                model = "",
                apiKey = ""
            });
            response.EnsureSuccessStatusCode();
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Ask_未配置时返回400与明确错误码()
    {
        await ResetAssistantConfigAsync();
        var token = await RegisterAndLoginAsync($"assistant_ask_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/ai/assistant/ask", new { question = "预算多少？" });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("AI_ASSISTANT_NOT_CONFIGURED");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Config_管理员保存后密钥只回显掩码_状态变为已配置()
    {
        var token = await GetAdminTokenAsync();
        SetAuthHeader(token);
        try
        {
            var put = await Client.PutAsJsonAsync("/api/v1/ai/assistant/config", new
            {
                enabled = true,
                baseUrl = "http://127.0.0.1:11434/v1",
                model = "qwen2.5:7b",
                apiKey = "sk-integration-secret-9988"
            });

            put.StatusCode.Should().Be(HttpStatusCode.OK);
            var putBody = await put.Content.ReadAsStringAsync();
            putBody.Should().Contain("••••9988");
            putBody.Should().NotContain("sk-integration-secret-9988");
            putBody.Should().Contain("\"apiKeyConfigured\":true");

            var status = await Client.GetAsync("/api/v1/ai/assistant/status");
            var statusBody = await status.Content.ReadAsStringAsync();
            statusBody.Should().Contain("\"configured\":true");
            statusBody.Should().Contain("qwen2.5:7b");
            statusBody.Should().NotContain("sk-integration-secret-9988");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Config_非法地址应返回400()
    {
        var token = await GetAdminTokenAsync();
        SetAuthHeader(token);
        try
        {
            var response = await Client.PutAsJsonAsync("/api/v1/ai/assistant/config", new
            {
                baseUrl = "file:///etc/passwd"
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("AI_ASSISTANT_CONFIG_INVALID");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Ask_空问题应返回400()
    {
        var token = await RegisterAndLoginAsync($"assistant_empty_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/ai/assistant/ask", new { question = "   " });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("INVALID_ARGUMENT");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task AskStream_未配置返回400()
    {
        await ResetAssistantConfigAsync();
        var token = await RegisterAndLoginAsync($"asst_s_unconf_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/ai/assistant/ask/stream", new { question = "预算多少？" });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("AI_ASSISTANT_NOT_CONFIGURED");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task AskStream_空问题返回400()
    {
        var token = await RegisterAndLoginAsync($"asst_s_empty_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/ai/assistant/ask/stream", new { question = "" });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("INVALID_ARGUMENT");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task AskStream_无检索命中时返回SSE事件与即时回答且不调用模型()
    {
        var adminToken = await GetAdminTokenAsync();
        SetAuthHeader(adminToken);
        try
        {
            var config = await Client.PutAsJsonAsync("/api/v1/ai/assistant/config", new
            {
                enabled = true,
                baseUrl = "http://127.0.0.1:1/v1",
                model = "unreachable-model"
            });
            config.EnsureSuccessStatusCode();

            var response = await Client.PostAsJsonAsync("/api/v1/ai/assistant/ask/stream",
                new { question = "完全不存在的关键词zzz" });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("event: sources");
            body.Should().Contain("\"usedLlm\":false");
            body.Should().Contain("event: delta");
            body.Should().Contain("没有在你的文件中找到");
            body.Should().Contain("event: done");
        }
        finally
        {
            ClearAuthHeader();
        }
    }
}
