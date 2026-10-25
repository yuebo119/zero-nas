using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 限流策略真实生效的验证。
///
/// 背景：集成测试环境的限流默认关闭（高频请求会被 429 打断），
/// 于是“限流接线对不对”长期只靠代码审阅。这个用独立工厂显式打开
/// RateLimiting:Enabled，用真实请求证明策略会拒绝，属门禁类验证
/// （“执行过吗/拒绝过吗”两轴中的第二轴）。
/// </summary>
public class RateLimitingTests : IAsyncLifetime
{
    private sealed class RateLimitedFactory : NexusWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("RateLimiting:Enabled", "true");
        }
    }

    private readonly RateLimitedFactory _factory = new();
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private Task<HttpResponseMessage> LoginAsync(string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "rate-limit-probe",
            password
        });

    [Fact]
    public async Task Login_ShouldBeRejectedWith429_AfterAuthPolicyPermitLimit()
    {
        // auth 策略：每 IP 每分钟 10 次。前 10 次是正常的认证失败（401/403），
        // 第 11 次必须被限流层拦下，证明策略确实按调用者分区并会拒绝。
        var statuses = new List<HttpStatusCode>();
        for (var attempt = 1; attempt <= 11; attempt++)
        {
            using var response = await LoginAsync("wrong-password-" + attempt);
            statuses.Add(response.StatusCode);
        }

        statuses.Take(10).Should().OnlyContain(
            code => code == HttpStatusCode.Unauthorized || code == HttpStatusCode.Forbidden,
            "前 10 次应是认证失败而不是限流拒绝");
        statuses[10].Should().Be(HttpStatusCode.TooManyRequests,
            $"第 11 次应被 auth 策略限流，实际序列：{string.Join(",", statuses)}");
    }

    [Fact]
    public async Task RejectedResponse_ShouldCarryRetryAfterHeader()
    {
        for (var attempt = 1; attempt <= 10; attempt++)
        {
            using var warmup = await LoginAsync("wrong-" + attempt);
        }

        using var response = await LoginAsync("wrong-final");

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter.Should().NotBeNull(
            "429 必须带 Retry-After，客户端才能按服务端指定的间隔退避");
    }
}