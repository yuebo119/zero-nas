using System.Net;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 功能权限中间件的端到端锁定测试。
/// 背景：PermissionMiddleware 的 PublicPaths 曾包含 "/api/v1"，而匹配方式是 StartsWith，
/// 于是整棵 API 子树都被判为公开路径，功能权限校验从未生效——普通用户可读他人备份计划、
/// 任意登录用户可关闭全局登录保护。这组用例按角色锁住该行为，防止前缀表再次放宽。
/// </summary>
public class PermissionEnforcementTests(NexusWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    /// <summary>
    /// 注册得到的默认角色是 User（StandardUser：FileRead/FileWrite/FileDelete/FileShare/ShareCreate/AIAlbumView），
    /// 不含 BackupView，也不含 SettingsEdit。
    /// </summary>
    [Fact]
    public async Task 普通用户_访问备份计划列表_应被拒绝()
    {
        var token = await RegisterAndLoginAsync($"perm_backup_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.GetAsync("/api/v1/backup/plans");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ClearAuthHeader();
    }

    [Fact]
    public async Task 普通用户_创建备份计划_应被拒绝()
    {
        var token = await RegisterAndLoginAsync($"perm_backupc_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.PostAsJsonAsync("/api/v1/backup/plans", new
        {
            name = "forbidden-plan",
            sourcePath = "C:/",
            destinationPath = "C:/tmp/bk",
            type = "Full",
            schedule = new { },
            retentionDays = 30,
            maxVersions = 10
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ClearAuthHeader();
    }

    /// <summary>
    /// 登录保护是全局开关。任何登录用户能改它，等于任何人都能关掉暴力破解防护。
    /// </summary>
    [Fact]
    public async Task 普通用户_关闭全局登录保护_应被拒绝()
    {
        var token = await RegisterAndLoginAsync($"perm_login_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.PutAsJsonAsync("/api/v1/security/login-protection", new
        {
            isEnabled = false,
            maxFailedAttempts = 999,
            lockoutDurationMinutes = 1,
            ipWhitelistEnabled = false,
            ipWhitelist = Array.Empty<string>(),
            captchaEnabled = false,
            captchaThreshold = 3
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ClearAuthHeader();
    }

    [Fact]
    public async Task 普通用户_创建防火墙规则_应被拒绝()
    {
        var token = await RegisterAndLoginAsync($"perm_fw_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.PostAsJsonAsync("/api/v1/security/firewall", new
        {
            name = "blockall",
            type = 1,
            ipAddress = "*",
            isEnabled = true,
            description = "forbidden"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ClearAuthHeader();
    }

    /// <summary>
    /// 反向断言：收窄权限不能把仪表盘依赖的只读端点一起锁掉。
    /// /system/status 是首页数据源，四个内置角色都必须能读。
    /// </summary>
    [Fact]
    public async Task 普通用户_读取系统状态_应成功()
    {
        var token = await RegisterAndLoginAsync($"perm_status_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.GetAsync("/api/v1/system/status");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        ClearAuthHeader();
    }

    /// <summary>
    /// 反向断言：文件读取是所有内置角色都持有的权限，普通用户不应被新映射误伤。
    /// </summary>
    [Fact]
    public async Task 普通用户_读取文件列表_应成功()
    {
        var token = await RegisterAndLoginAsync($"perm_files_{Guid.NewGuid():N}");
        SetAuthHeader(token);

        var response = await Client.GetAsync("/api/v1/files");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        ClearAuthHeader();
    }
}
