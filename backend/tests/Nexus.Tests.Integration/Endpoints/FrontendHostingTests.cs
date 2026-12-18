using System.Net;
using Microsoft.AspNetCore.Hosting;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 前端静态托管集成测试：通过 Frontend:StaticPath 指向临时静态目录，
/// 锁定语言重定向、页面解析、分享页占位壳、404、缓存/CSP 头以及 API 不被 fallback 拦截。
/// </summary>
public sealed class FrontendStaticWebApplicationFactory : NexusWebApplicationFactory
{
    public string StaticRoot { get; }

    public FrontendStaticWebApplicationFactory()
    {
        StaticRoot = Path.Combine(Path.GetTempPath(), $"nexus-frontend-test-{Guid.NewGuid():N}");
        Write("zh-CN/index.html", "<!DOCTYPE html><html lang=\"zh-CN\"><body>zh home</body></html>");
        Write("zh-CN/files/index.html", "<!DOCTYPE html><html lang=\"zh-CN\"><body>files page</body></html>");
        Write("zh-CN/s/share/index.html", "<!DOCTYPE html><html lang=\"zh-CN\"><body>share shell</body></html>");
        Write("en/index.html", "<!DOCTYPE html><html lang=\"en\"><body>en home</body></html>");
        Write("404.html", "<!DOCTYPE html><html><body>not found</body></html>");
        Write("_next/static/chunks/app.js", "console.log('chunk');");
        Write("sw.js", "// service worker v2");
        Write("zh-CN/login/__next.$d$locale/!KGF1dGgp/login/__PAGE__.txt", "rsc-segment-payload");
    }

    private void Write(string relativePath, string content)
    {
        var fullPath = Path.Combine(StaticRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Frontend:StaticPath", StaticRoot);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            try
            {
                if (Directory.Exists(StaticRoot)) Directory.Delete(StaticRoot, recursive: true);
            }
            catch
            {
                // 清理失败不影响结论
            }
        }
    }
}

public class FrontendHostingTests(FrontendStaticWebApplicationFactory factory)
    : IClassFixture<FrontendStaticWebApplicationFactory>
{
    private HttpClient CreateClient()
        => factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

    [Fact]
    public async Task 根路径_按AcceptLanguage与Cookie重定向到语言前缀()
    {
        using var client = CreateClient();

        var zh = await client.GetAsync("/");
        zh.StatusCode.Should().Be(HttpStatusCode.Found);
        zh.Headers.Location!.ToString().Should().Be("/zh-CN/");

        using var enRequest = new HttpRequestMessage(HttpMethod.Get, "/");
        enRequest.Headers.Add("Accept-Language", "en-US,en;q=0.9");
        var en = await client.SendAsync(enRequest);
        en.StatusCode.Should().Be(HttpStatusCode.Found);
        en.Headers.Location!.ToString().Should().Be("/en/");

        using var cookieRequest = new HttpRequestMessage(HttpMethod.Get, "/?x=1");
        cookieRequest.Headers.Add("Cookie", "NEXT_LOCALE=en");
        var cookie = await client.SendAsync(cookieRequest);
        cookie.Headers.Location!.ToString().Should().Be("/en/?x=1");
    }

    [Fact]
    public async Task 语言页面_返回HTML与CSP及缓存头()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/zh-CN/");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        (await response.Content.ReadAsStringAsync()).Should().Contain("zh home");
        response.Headers.GetValues("Content-Security-Policy").Should()
            .ContainSingle(csp => csp.Contains("script-src 'self' 'unsafe-inline'"));
        response.Headers.CacheControl!.NoCache.Should().BeTrue();

        var files = await client.GetAsync("/zh-CN/files?folderId=abc");
        files.StatusCode.Should().Be(HttpStatusCode.OK);
        (await files.Content.ReadAsStringAsync()).Should().Contain("files page");

        var en = await client.GetAsync("/en/");
        en.StatusCode.Should().Be(HttpStatusCode.OK);
        (await en.Content.ReadAsStringAsync()).Should().Contain("en home");
    }

    [Fact]
    public async Task 旧无前缀路径_重定向到本地化路径并保留查询串()
    {
        using var client = CreateClient();

        var files = await client.GetAsync("/files?folderId=abc");
        files.StatusCode.Should().Be(HttpStatusCode.Found);
        files.Headers.Location!.ToString().Should().Be("/zh-CN/files?folderId=abc");

        var share = await client.GetAsync("/s/token123");
        share.StatusCode.Should().Be(HttpStatusCode.Found);
        share.Headers.Location!.ToString().Should().Be("/zh-CN/s/token123");
    }

    [Fact]
    public async Task 分享页动态token_返回占位壳HTML()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/zh-CN/s/abc123");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("share shell");
    }

    [Fact]
    public async Task 未知页面_返回404页面()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/zh-CN/missing-page");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("not found");
    }

    [Fact]
    public async Task 静态资源_直接返回并带不可变缓存()
    {
        using var client = CreateClient();

        var chunk = await client.GetAsync("/_next/static/chunks/app.js");
        chunk.StatusCode.Should().Be(HttpStatusCode.OK);
        chunk.Content.Headers.ContentType!.MediaType.Should().Be("text/javascript");
        chunk.Headers.CacheControl!.ToString().Should().Contain("immutable");
        (await chunk.Content.ReadAsStringAsync()).Should().Contain("chunk");

        var sw = await client.GetAsync("/sw.js");
        sw.StatusCode.Should().Be(HttpStatusCode.OK);
        sw.Headers.CacheControl!.NoCache.Should().BeTrue();
    }

    [Fact]
    public async Task 点分RSC预取路径_映射到嵌套导出文件()
    {
        using var client = CreateClient();

        var response = await client.GetAsync(
            "/zh-CN/login/__next.$d$locale.!KGF1dGgp.login.__PAGE__.txt?_rsc=abc");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("rsc-segment-payload");
    }

    [Fact]
    public async Task API与健康检查_不被前端fallback拦截()
    {
        using var client = CreateClient();

        var health = await client.GetAsync("/health/live");
        health.StatusCode.Should().Be(HttpStatusCode.OK);

        var api = await client.GetAsync("/api/v1/system/update/status");
        api.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var unknownApi = await client.GetAsync("/api/v1/not-a-real-endpoint");
        unknownApi.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await unknownApi.Content.ReadAsStringAsync()).Should().NotContain("not found");
    }
}
