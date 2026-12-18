using System.Text;
using Microsoft.AspNetCore.Http;
using Nexus.API.Frontend;

namespace Nexus.Tests.Unit.API;

/// <summary>
/// 前端静态托管基础设施单元测试：
/// 内嵌资源 FileProvider（单文件 exe 内嵌前端产物）与语言探测（Cookie / Accept-Language）。
/// </summary>
public class FrontendHostingTests
{
    private static EmbeddedAssetFileProvider CreateProvider()
    {
        var provider = EmbeddedAssetFileProvider.TryCreate(
            typeof(FrontendHostingTests).Assembly, "TestFrontendAssets/");
        provider.Should().NotBeNull();
        return provider!;
    }

    [Fact]
    public void 内嵌资源提供器_应枚举并读取静态文件()
    {
        var provider = CreateProvider();

        provider.FileCount.Should().Be(3);

        var home = provider.GetFileInfo("zh-CN/index.html");
        home.Exists.Should().BeTrue();
        home.IsDirectory.Should().BeFalse();
        using (var reader = new StreamReader(home.CreateReadStream(), Encoding.UTF8))
        {
            reader.ReadToEnd().Should().Contain("zh home");
        }

        provider.GetFileInfo("/_next/static/chunks/app.js").Exists.Should().BeTrue();
        provider.GetFileInfo("zh-CN/not-found.html").Exists.Should().BeFalse();
        provider.GetFileInfo("zh-CN").IsDirectory.Should().BeTrue();
        provider.GetFileInfo("zh-CN/s").IsDirectory.Should().BeTrue();
    }

    [Fact]
    public void 内嵌资源提供器_目录内容包含子目录与文件()
    {
        var provider = CreateProvider();

        var rootEntries = provider.GetDirectoryContents("").ToList();
        rootEntries.Should().Contain(entry => entry.Name == "zh-CN" && entry.IsDirectory);
        rootEntries.Should().Contain(entry => entry.Name == "_next" && entry.IsDirectory);

        var zhEntries = provider.GetDirectoryContents("zh-CN").ToList();
        zhEntries.Should().Contain(entry => entry.Name == "index.html" && !entry.IsDirectory);
        zhEntries.Should().Contain(entry => entry.Name == "s" && entry.IsDirectory);

        provider.GetDirectoryContents("missing").Exists.Should().BeFalse();
    }

    [Fact]
    public void 内嵌资源提供器_前缀不匹配时返回空()
    {
        EmbeddedAssetFileProvider.TryCreate(typeof(FrontendHostingTests).Assembly, "NoSuchPrefix/")
            .Should().BeNull();
    }

    [Fact]
    public void 语言探测_优先Cookie再按AcceptLanguage质量排序()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "NEXT_LOCALE=en";
        context.Request.Headers.AcceptLanguage = "zh-CN,zh;q=0.9";
        FrontendHostingExtensions.ResolveLocale(context.Request).Should().Be("en");

        context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = "fr-FR, en;q=0.8, zh-CN;q=0.5";
        FrontendHostingExtensions.ResolveLocale(context.Request).Should().Be("en");

        context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = "zh-TW,zh;q=0.9,en;q=0.8";
        FrontendHostingExtensions.ResolveLocale(context.Request).Should().Be("zh-CN");

        context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "NEXT_LOCALE=fr";
        context.Request.Headers.AcceptLanguage = "en-GB";
        FrontendHostingExtensions.ResolveLocale(context.Request).Should().Be("en");

        context = new DefaultHttpContext();
        FrontendHostingExtensions.ResolveLocale(context.Request).Should().Be("zh-CN");
    }
}
