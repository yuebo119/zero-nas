using System.Net;
using System.Net.Http.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 安全状态面板的数据来源测试。
/// 缺陷背景：FailedLoginAttempts 一度恒为 0（改造时移除了内存计数但没有接上
/// Users 表的真实值），接口契约里的字段与事实不符。
/// </summary>
public class SecurityStatusTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private sealed record StatusDto(
        int SecurityScore,
        bool TwoFactorEnabled,
        int FailedLoginAttempts,
        int ActiveSessions);

    [Fact]
    public async Task 连续登录失败后_状态面板应反映真实失败次数()
    {
        var username = $"sec_status_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        // 用注册时拿到的 token（仍然有效），先制造两次密码错误
        for (var i = 0; i < 2; i++)
        {
            var bad = await Client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                username,
                password = "WrongPass123"
            });
            bad.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        SetAuthHeader(token);
        var response = await Client.GetAsync("/api/v1/security/status");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<StatusDto>>(JsonOptions);
        payload!.Data!.FailedLoginAttempts.Should().Be(2);

        ClearAuthHeader();
    }

    [Fact]
    public async Task 登录成功后_失败次数应清零()
    {
        var username = $"sec_reset_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        await Client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = "WrongPass123" });

        // 正确登录会重置计数并签发新 token
        var ok = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456"
        });
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginPayload = await ok.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        var freshToken = loginPayload!.Data!.Tokens.AccessToken;

        SetAuthHeader(freshToken);
        var response = await Client.GetAsync("/api/v1/security/status");
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<StatusDto>>(JsonOptions);
        payload!.Data!.FailedLoginAttempts.Should().Be(0);

        ClearAuthHeader();
        _ = token;
    }
}
