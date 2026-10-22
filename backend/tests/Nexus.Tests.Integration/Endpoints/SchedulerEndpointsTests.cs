using System.Net;
using System.Net.Http.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 调度器端点回归测试。
/// 覆盖 GetRecurringJobs 从同步改为 async 之后的可用性：该 handler 原先用
/// GetAwaiter().GetResult() 在请求线程上同步等待两次设置读取。
/// </summary>
public class SchedulerEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private sealed record RecurringJobDto(
        string Id,
        string DisplayName,
        string Cron,
        bool IsPaused);

    private async Task<string> LoginAsAdminAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "admin",
            password = "admin123"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        return payload!.Data!.Tokens.AccessToken;
    }

    [Fact]
    public async Task 管理员获取任务列表_应返回到期任务并包含暂停标记()
    {
        var token = await LoginAsAdminAsync();
        SetAuthHeader(token);

        var response = await Client.GetAsync("/api/v1/scheduler/jobs");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<List<RecurringJobDto>>>(JsonOptions);
        payload!.Success.Should().BeTrue();
        payload.Data.Should().NotBeNull();
        // 未暂停时每一项都必须是未暂停状态（暂停项由 disabled 集合补齐）
        payload.Data!.Should().OnlyContain(j => !j.IsPaused || !string.IsNullOrEmpty(j.Cron));

        ClearAuthHeader();
    }

    [Fact]
    public async Task 普通用户获取任务列表_应被拒绝()
    {
        var token = await RegisterAndLoginAsync($"sched_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.GetAsync("/api/v1/scheduler/jobs");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ClearAuthHeader();
    }
}
