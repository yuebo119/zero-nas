using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 系统更新端点集成测试（测试环境禁用外部 GitHub 请求）：
/// 锁定状态可读、检查/下载/取消/脚本仅管理员、禁用时返回 400 INVALID_OPERATION。
/// </summary>
public class UpdateEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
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
    public async Task Status_未登录返回401()
    {
        var response = await Client.GetAsync("/api/v1/system/update/status");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Status_普通用户可读取版本与环境字段()
    {
        var token = await RegisterAndLoginAsync($"update_st_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.GetAsync("/api/v1/system/update/status");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            root.GetProperty("success").GetBoolean().Should().BeTrue();
            var data = root.GetProperty("data");
            data.GetProperty("currentVersion").GetString().Should().NotBeNullOrWhiteSpace();
            data.GetProperty("enabled").GetBoolean().Should().BeFalse("测试宿主禁用外部更新检查");
            data.GetProperty("updateAvailable").GetBoolean().Should().BeFalse();
            data.GetProperty("repository").GetString().Should().Be("yuebo119/zero-nas");
            data.GetProperty("download").GetProperty("state").GetString().Should().Be("idle");
            data.GetProperty("environment").TryGetProperty("deploymentMode", out _).Should().BeTrue();
            data.GetProperty("environment").TryGetProperty("operatingSystem", out _).Should().BeTrue();
            data.GetProperty("upgradeSteps").GetArrayLength().Should().Be(0);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task DownloadProgress_登录用户可读取()
    {
        var token = await RegisterAndLoginAsync($"update_prog_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.GetAsync("/api/v1/system/update/download/progress");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("\"state\":\"idle\"");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Theory]
    [InlineData("/api/v1/system/update/check")]
    [InlineData("/api/v1/system/update/download")]
    [InlineData("/api/v1/system/update/download/cancel")]
    [InlineData("/api/v1/system/update/upgrade-script")]
    public async Task 管理操作_普通用户返回403(string path)
    {
        var token = await RegisterAndLoginAsync($"update_forbidden_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = path.EndsWith("upgrade-script", StringComparison.Ordinal)
                ? await Client.GetAsync(path)
                : await Client.PostAsJsonAsync(path, new { });
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Theory]
    [InlineData("/api/v1/system/update/check")]
    [InlineData("/api/v1/system/update/download")]
    [InlineData("/api/v1/system/update/upgrade-script")]
    public async Task 管理操作_禁用检查时管理员返回400(string path)
    {
        var token = await GetAdminTokenAsync();
        SetAuthHeader(token);
        try
        {
            var response = path.EndsWith("upgrade-script", StringComparison.Ordinal)
                ? await Client.GetAsync(path)
                : await Client.PostAsJsonAsync(path, new { });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("INVALID_OPERATION");
        }
        finally
        {
            ClearAuthHeader();
        }
    }
}
