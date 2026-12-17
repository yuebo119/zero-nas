using System.Net;
using System.Net.Http.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// ffmpeg 安装端点集成测试：
/// 锁定状态可读（普通用户）、下载/取消仅管理员、非法安装位置返回 400。
/// </summary>
public class FfmpegEndpointsTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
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
        var response = await Client.GetAsync("/api/v1/system/ffmpeg/status");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Status_普通用户可读取目录与状态字段()
    {
        var token = await RegisterAndLoginAsync($"ffprobe_st_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.GetAsync("/api/v1/system/ffmpeg/status");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("\"projectInstallDirectory\"");
            body.Should().Contain("\"systemInstallDirectory\"");
            body.Should().Contain("\"recommendedTarget\":\"project\"");
            body.Should().Contain("\"progress\"");
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Download_普通用户应返回403()
    {
        var token = await RegisterAndLoginAsync($"ffprobe_dl_{Guid.NewGuid():N}");
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/system/ffmpeg/download",
                new { target = "project" });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        finally
        {
            ClearAuthHeader();
        }
    }

    [Fact]
    public async Task Download_管理员非法位置应返回400()
    {
        var token = await GetAdminTokenAsync();
        SetAuthHeader(token);
        try
        {
            var response = await Client.PostAsJsonAsync("/api/v1/system/ffmpeg/download",
                new { target = "somewhere-else" });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("INVALID_ARGUMENT");
        }
        finally
        {
            ClearAuthHeader();
        }
    }
}
