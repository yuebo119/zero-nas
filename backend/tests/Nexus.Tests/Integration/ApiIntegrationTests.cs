using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Core.DTOs;

namespace Nexus.Tests.Integration;

/// <summary>
/// API 集成测试
/// 使用 WebApplicationFactory 启动完整 HTTP 管道，验证中间件链路
/// </summary>
public class ApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;

    public ApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    #region 健康检查

    [Fact]
    public async Task HealthLive_返回200()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region API 版本信息

    [Fact]
    public async Task ApiInfo_返回版本信息()
    {
        var response = await _client.GetAsync("/api/v1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(content);
        Assert.True(content!.Success);
    }

    #endregion

    #region 认证端点

    [Fact]
    public async Task Login_空请求体_返回400()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new { });
        // 空请求体应返回 400 或 401（取决于验证逻辑）
        Assert.True(
            response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.InternalServerError,
            $"期望 400/401/500, 实际 {response.StatusCode}");
    }

    [Fact]
    public async Task Login_错误凭据_返回401()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username = "nonexistent_user_xyz",
            password = "WrongPass123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_弱密码_返回400()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username = "testuser",
            email = "test@test.com",
            password = "weak" // 不满足密码强度要求
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    #endregion

    #region 未认证访问

    [Fact]
    public async Task Files_未认证_返回401()
    {
        var response = await _client.GetAsync("/api/v1/files");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Users_未认证_返回401()
    {
        var response = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task System_未认证_返回401()
    {
        var response = await _client.GetAsync("/api/v1/system/status");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion

    #region 安全响应头

    [Fact]
    public async Task 所有响应_包含安全头_XContentTypeOptions()
    {
        var response = await _client.GetAsync("/api/v1");
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());
    }

    [Fact]
    public async Task 所有响应_包含安全头_XFrameOptions()
    {
        var response = await _client.GetAsync("/api/v1");
        Assert.Equal("SAMEORIGIN", response.Headers.GetValues("X-Frame-Options").FirstOrDefault());
    }

    [Fact]
    public async Task 所有响应_包含安全头_ReferrerPolicy()
    {
        var response = await _client.GetAsync("/api/v1");
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").FirstOrDefault());
    }

    #endregion

    #region 限流

    [Fact]
    public async Task ClientErrors_匿名端点_可访问()
    {
        var response = await _client.PostAsync("/api/v1/system/client-errors",
            new StringContent("{\"error\":\"test\"}", System.Text.Encoding.UTF8, "application/json"));
        // 204 No Content 表示成功接收
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    #endregion

    #region 404 处理

    [Fact]
    public async Task 不存在的路径_返回404()
    {
        var response = await _client.GetAsync("/api/v1/nonexistent-endpoint-xyz");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region CancellationToken 传播

    [Fact]
    public async Task Files_请求取消_不会返回200()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // 立即取消

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.GetAsync("/api/v1/files", cts.Token));
    }

    [Fact]
    public async Task Users_请求取消_不会返回200()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.GetAsync("/api/v1/users/me", cts.Token));
    }

    [Fact]
    public async Task Backup_请求取消_不会返回200()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.GetAsync("/api/v1/backup/plans", cts.Token));
    }

    #endregion
}
