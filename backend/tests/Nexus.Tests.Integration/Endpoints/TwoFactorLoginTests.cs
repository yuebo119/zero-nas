using System.Net;
using System.Net.Http.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 两步验证登录闸门测试。
/// 缺陷背景：2FA 启用后 LoginAsync 完全不校验验证码，直接签发 accessToken，
/// 用户以为开了 2FA 实际只靠密码。这组用例锁定「启用 2FA 后密码不再是充分条件」。
/// </summary>
public class TwoFactorLoginTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private sealed record TwoFactorSetup(string Secret, string QrCodeUrl, List<string> BackupCodes);
    private sealed record ErrorPayload(string Code, string Message);

    private async Task<List<string>> EnableTwoFactorAsync(string token)
    {
        SetAuthHeader(token);

        var enableResponse = await Client.PostAsJsonAsync("/api/v1/security/2fa/enable", new
        {
            method = 0, // Authenticator
        });
        enableResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var setup = await enableResponse.Content.ReadFromJsonAsync<ApiResponse<TwoFactorSetup>>(JsonOptions);
        setup.Should().NotBeNull();
        var codes = setup!.Data!.BackupCodes;
        codes.Should().NotBeEmpty();

        // 用第一个备份码完成启用（等价于用户首次验证成功）
        var verifyResponse = await Client.PostAsJsonAsync("/api/v1/security/2fa/verify", new { code = codes[0] });
        verifyResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        ClearAuthHeader();
        return codes;
    }

    [Fact]
    public async Task 禁用2FA_缺少验证码_应拒绝()
    {
        var username = $"tfa_disable_empty_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        await EnableTwoFactorAsync(token);

        SetAuthHeader(token);
        var response = await Client.PostAsJsonAsync("/api/v1/security/2fa/disable", new { code = "" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ClearAuthHeader();

        // 2FA 仍启用：仅密码登录仍应要求验证码
        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            rememberMe = false
        });
        login.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task 禁用2FA_使用未消费备份码_应成功且随后密码登录不再需要验证码()
    {
        var username = $"tfa_disable_ok_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        var codes = await EnableTwoFactorAsync(token);
        codes.Count.Should().BeGreaterThan(1);

        SetAuthHeader(token);
        var disable = await Client.PostAsJsonAsync("/api/v1/security/2fa/disable", new { code = codes[1] });
        disable.StatusCode.Should().Be(HttpStatusCode.OK);
        ClearAuthHeader();

        // 禁用后密码登录直接成功
        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            rememberMe = false
        });
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await login.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        result!.Data!.Tokens.AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task 禁用2FA_使用错误码_应拒绝()
    {
        var username = $"tfa_disable_bad_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        await EnableTwoFactorAsync(token);

        SetAuthHeader(token);
        var response = await Client.PostAsJsonAsync("/api/v1/security/2fa/disable", new { code = "000000" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ClearAuthHeader();
    }

    [Fact]
    public async Task 启用2FA后_仅凭密码登录_应返回需要两步验证且不签发令牌()
    {
        var username = $"tfa_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        await EnableTwoFactorAsync(token);

        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            rememberMe = false
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        payload.Should().NotBeNull();
        // 关键断言：不签发任何令牌
        payload!.Success.Should().BeFalse();
        payload.Data.Should().BeNull();
        payload.Error!.Code.Should().Be("AUTH_2FA_REQUIRED");
    }

    [Fact]
    public async Task 启用2FA后_验证码错误_应拒绝登录()
    {
        var username = $"tfa_bad_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        await EnableTwoFactorAsync(token);

        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            twoFactorCode = "00000000"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        payload!.Data.Should().BeNull();
        payload.Error!.Code.Should().Be("AUTH_2FA_INVALID");
    }

    [Fact]
    public async Task 启用2FA后_备份码正确_应放行且该码只能用一次()
    {
        var username = $"tfa_ok_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        var codes = await EnableTwoFactorAsync(token);

        // 第二个备份码登录
        var success = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            twoFactorCode = codes[1]
        });
        success.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await success.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        payload!.Success.Should().BeTrue();
        payload.Data!.Tokens.AccessToken.Should().NotBeNullOrEmpty();

        // 同一个备份码不能再用
        var reuse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456",
            twoFactorCode = codes[1]
        });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var reusePayload = await reuse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        reusePayload!.Error!.Code.Should().Be("AUTH_2FA_INVALID");
    }

    [Fact]
    public async Task 未启用2FA的用户_登录不受影响()
    {
        var username = $"tfa_none_{Guid.NewGuid():N}";
        await RegisterAndLoginAsync(username);

        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password = "Test@123456"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        payload!.Data!.Tokens.AccessToken.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// 登录成功后应登记活跃会话，否则安全中心的会话列表恒为空（原 _activeSessions 从未被写入）。
    /// </summary>
    [Fact]
    public async Task 登录成功后_会话列表应包含当前会话()
    {
        var username = $"tfa_sess_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        SetAuthHeader(token);
        var response = await Client.GetAsync("/api/v1/security/sessions");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<List<ActiveSessionDto>>>(JsonOptions);
        payload!.Data.Should().NotBeNull();
        // 测试 HttpClient 默认不带 User-Agent，只断言会话已被登记
        payload.Data!.Should().NotBeEmpty();
        payload.Data!.Should().OnlyContain(s => s.Username == username);
    }

    /// <summary>
    /// 当前会话必须被标记 IsCurrent，否则前端把当前会话也列成「其他会话」
    /// 并给出踢出按钮（SessionManager 用 isCurrent 区分高亮与按钮）。
    /// </summary>
    [Fact]
    public async Task 会话列表_当前会话应标记IsCurrent()
    {
        var username = $"tfa_cur_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        SetAuthHeader(token);
        var response = await Client.GetAsync("/api/v1/security/sessions");
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<List<ActiveSessionDto>>>(JsonOptions);

        payload!.Data.Should().ContainSingle(s => s.IsCurrent);
    }

    /// <summary>
    /// 「终止其他会话」不能删掉当前会话：原实现读前端从不发送的 X-Session-Id 头，
    /// currentSessionId 恒为空，结果把自己也删了（列表清空但仍在登录态）。
    /// </summary>
    [Fact]
    public async Task 终止其他会话_当前会话应保留()
    {
        var username = $"tfa_kill_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        SetAuthHeader(token);

        var terminate = await Client.PostAsync("/api/v1/security/sessions/terminate-all", null);
        terminate.StatusCode.Should().Be(HttpStatusCode.OK);

        var listResponse = await Client.GetAsync("/api/v1/security/sessions");
        var payload = await listResponse.Content.ReadFromJsonAsync<ApiResponse<List<ActiveSessionDto>>>(JsonOptions);

        payload!.Data.Should().ContainSingle(s => s.IsCurrent);
    }

    /// <summary>
    /// 登出时 Token 全撤销与会话清理必须同口径：会话记录删除后，
    /// 原 access token 也必须立即失效（sid 校验），不能靠 JWT 无状态继续访问。
    /// </summary>
    [Fact]
    public async Task 登出后_原访问令牌应立即失效()
    {
        var username = $"tfa_out_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        SetAuthHeader(token);
        var logout = await Client.PostAsync("/api/v1/auth/logout", null);
        logout.StatusCode.Should().Be(HttpStatusCode.OK);

        // 会话记录已删除，sid 校验必须拒绝原令牌
        var listResponse = await Client.GetAsync("/api/v1/security/sessions");
        listResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record ActiveSessionDto(
        string Id,
        string UserId,
        string Username,
        string IpAddress,
        string UserAgent,
        DateTime LoginTime,
        DateTime LastActivityTime,
        bool IsCurrent);
}
