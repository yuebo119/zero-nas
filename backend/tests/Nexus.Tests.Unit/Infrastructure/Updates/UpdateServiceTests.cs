using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Infrastructure.Updates;

namespace Nexus.Tests.Unit.Infrastructure.Updates;

/// <summary>
/// 升级检测与下载服务测试：
/// 用桩 HttpMessageHandler 模拟 GitHub Releases API 与升级包下载，锁定 SemVer 选择、
/// 预发布过滤、状态缓存与错误保留、并发单飞、下载校验/失败/取消/地址白名单与升级脚本生成。
/// </summary>
public class UpdateServiceTests : IDisposable
{
    private readonly string _root;

    public UpdateServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"nexus-update-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // 清理失败不影响结论
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;
        private int _requestCount;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            : this((request, _) => Task.FromResult(responder(request)))
        {
        }

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        public int RequestCount => Volatile.Read(ref _requestCount);

        public List<Uri> RequestUris { get; } = [];

        public List<string?> AuthorizationHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            lock (RequestUris)
            {
                RequestUris.Add(request.RequestUri!);
                AuthorizationHeaders.Add(request.Headers.Authorization?.ToString());
            }
            return _responder(request, cancellationToken);
        }
    }

    private UpdateService CreateService(
        HttpMessageHandler handler,
        UpdateCheckOptions? options = null,
        string? deploymentMode = null,
        string? operatingSystem = null,
        string? architecture = "x64")
        => new(
            new StubFactory(handler),
            Options.Create(options ?? new UpdateCheckOptions()),
            NullLogger<UpdateService>.Instance,
            _root,
            deploymentMode,
            operatingSystem,
            architecture);

    private static SemanticVersion CurrentVersion
        => SemanticVersion.TryParse(AppVersion.Current, out var parsed) ? parsed : new SemanticVersion(0, 1, 0, null);

    private static string NextReleaseVersion => $"{CurrentVersion.Major}.{CurrentVersion.Minor + 1}.0";

    private static string PreReleaseVersion => $"{CurrentVersion.Major}.{CurrentVersion.Minor + 2}.0-rc.1";

    private const string OlderVersion = "0.0.1";

    private static string ReleaseEntry(
        string tag,
        bool prerelease = false,
        bool draft = false,
        string body = "release notes",
        string? zipballUrl = null,
        string? assetsJson = null)
    {
        var zip = zipballUrl ?? $"https://api.github.com/repos/yuebo119/zero-nas/zipball/{tag}";
        return $$"""
        {
          "tag_name": "{{tag}}",
          "name": "Release {{tag}}",
          "body": "{{body}}",
          "published_at": "2026-12-17T10:00:00Z",
          "html_url": "https://github.com/yuebo119/zero-nas/releases/tag/{{tag}}",
          "prerelease": {{(prerelease ? "true" : "false")}},
          "draft": {{(draft ? "true" : "false")}},
          "zipball_url": "{{zip}}",
          "tarball_url": "{{zip}}",
          "assets": [{{assetsJson ?? string.Empty}}]
        }
        """;
    }

    private static string AssetEntry(string name, long size, string url, string? digest = null)
    {
        var digestJson = digest is null ? "null" : $"\"{digest}\"";
        return $$"""
        {
          "name": "{{name}}",
          "size": {{size}},
          "browser_download_url": "{{url}}",
          "digest": {{digestJson}}
        }
        """;
    }

    private static string ReleaseJson(params string[] releases) => "[" + string.Join(",", releases) + "]";

    private static HttpResponseMessage JsonOk(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static byte[] BuildZipBytes()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("zero-nas/README.md");
            using var stream = entry.Open();
            var data = Encoding.UTF8.GetBytes("upgrade package");
            stream.Write(data, 0, data.Length);
        }
        return memory.ToArray();
    }

    private static string Sha256Hex(byte[] bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static async Task<UpdateDownloadProgressDto> WaitForTerminalAsync(UpdateService service)
    {
        for (var i = 0; i < 400; i++)
        {
            var progress = service.GetDownloadProgress();
            if (progress.State is "completed" or "failed" or "cancelled")
            {
                return progress;
            }
            await Task.Delay(20);
        }
        return service.GetDownloadProgress();
    }

    private static StubHandler ReleasesHandler(params string[] releaseEntries)
        => new(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.Contains("/releases", StringComparison.Ordinal))
            {
                return JsonOk(ReleaseJson(releaseEntries));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

    [Fact]
    public async Task 初始状态_不访问网络且无可用更新()
    {
        var handler = ReleasesHandler(ReleaseEntry("v" + NextReleaseVersion));
        var service = CreateService(handler, deploymentMode: "docker", operatingSystem: "linux");

        var status = await service.GetStatusAsync();

        handler.RequestCount.Should().Be(0);
        status.CurrentVersion.Should().Be(AppVersion.Current);
        status.Enabled.Should().BeTrue();
        status.UpdateAvailable.Should().BeFalse();
        status.CheckedAt.Should().BeNull();
        status.LatestRelease.Should().BeNull();
        status.Error.Should().BeNull();
        status.UpgradeSteps.Should().BeEmpty();
        status.Download.State.Should().Be("idle");
        status.Environment.DeploymentMode.Should().Be("docker");
        status.Environment.OperatingSystem.Should().Be("linux");
        status.Environment.UpdateDirectory.Should().Be(Path.Combine(_root, "updates"));
    }

    [Fact]
    public async Task 检查更新_选择最高正式版并解析字段与请求头()
    {
        var next = NextReleaseVersion;
        var pre = PreReleaseVersion;
        var handler = ReleasesHandler(
            ReleaseEntry("v" + OlderVersion),
            ReleaseEntry("v" + pre, prerelease: true),
            ReleaseEntry("v" + next, body: "新功能与修复"),
            ReleaseEntry("v9.9.9", draft: true));
        var service = CreateService(
            handler,
            new UpdateCheckOptions { GitHubToken = "test-token" },
            deploymentMode: "docker",
            operatingSystem: "linux");

        var status = await service.CheckNowAsync();

        handler.RequestCount.Should().Be(1);
        handler.RequestUris[0].ToString().Should()
            .Be("https://api.github.com/repos/yuebo119/zero-nas/releases?per_page=30");
        handler.AuthorizationHeaders[0].Should().Be("Bearer test-token");

        status.UpdateAvailable.Should().BeTrue();
        status.Checking.Should().BeFalse();
        status.Error.Should().BeNull();
        status.CheckedAt.Should().NotBeNull();
        var release = status.LatestRelease!;
        release.Version.Should().Be(next);
        release.TagName.Should().Be("v" + next);
        release.Name.Should().Be("Release v" + next);
        release.Notes.Should().Be("新功能与修复");
        release.PublishedAt.Should().Be(new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc));
        release.HtmlUrl.Should().Be($"https://github.com/yuebo119/zero-nas/releases/tag/v{next}");
        release.Prerelease.Should().BeFalse();
        release.PackageName.Should().Be($"zero-nas-{next}.zip");
        release.PackageSource.Should().Be("source-archive");
        release.PackageUrl.Should().Be($"https://api.github.com/repos/yuebo119/zero-nas/zipball/v{next}");
        release.Assets.Should().BeEmpty();
        status.UpgradeSteps.Select(s => s.Id).Should().Equal("backup", "dockerCompose", "verify");
        status.Download.State.Should().Be("idle");
    }

    [Fact]
    public async Task 检查更新_包含预发布时选择最高预发布版本()
    {
        var next = NextReleaseVersion;
        var pre = PreReleaseVersion;
        var handler = ReleasesHandler(
            ReleaseEntry("v" + next),
            ReleaseEntry("v" + pre, prerelease: true));
        var service = CreateService(handler, new UpdateCheckOptions { IncludePrereleases = true });

        var status = await service.CheckNowAsync();

        status.UpdateAvailable.Should().BeTrue();
        status.LatestRelease!.Version.Should().Be(pre);
        status.LatestRelease.Prerelease.Should().BeTrue();
    }

    [Fact]
    public async Task 检查更新_仅旧版本时不提示更新()
    {
        var handler = ReleasesHandler(ReleaseEntry("v" + OlderVersion));
        var service = CreateService(handler);

        var status = await service.CheckNowAsync();

        status.UpdateAvailable.Should().BeFalse();
        status.LatestRelease!.Version.Should().Be(OlderVersion);
        status.UpgradeSteps.Should().BeEmpty();
        status.Error.Should().BeNull();
    }

    [Fact]
    public async Task 检查更新_发布附件优先于源码归档()
    {
        var next = NextReleaseVersion;
        var digest = "sha256:" + new string('a', 64);
        var assetUrl = $"https://github.com/yuebo119/zero-nas/releases/download/v{next}/zero-nas-upgrade-{next}.zip";
        var handler = ReleasesHandler(ReleaseEntry(
            "v" + next,
            assetsJson: AssetEntry($"zero-nas-upgrade-{next}.zip", 4096, assetUrl, digest)));
        var service = CreateService(handler);

        var status = await service.CheckNowAsync();

        var release = status.LatestRelease!;
        release.PackageName.Should().Be($"zero-nas-upgrade-{next}.zip");
        release.PackageUrl.Should().Be(assetUrl);
        release.PackageSize.Should().Be(4096);
        release.PackageDigest.Should().Be(digest);
        release.PackageSource.Should().Be("asset");
        release.Assets.Should().ContainSingle(a => a.Name == $"zero-nas-upgrade-{next}.zip");
    }

    [Fact]
    public async Task 检查更新_HTTP错误保留上次结果并记录错误()
    {
        var next = NextReleaseVersion;
        var fail = false;
        var handler = new StubHandler(request =>
        {
            if (fail)
            {
                return new HttpResponseMessage(HttpStatusCode.Forbidden)
                {
                    Content = new StringContent("{\"message\":\"API rate limit exceeded\"}", Encoding.UTF8, "application/json")
                };
            }
            return JsonOk(ReleaseJson(ReleaseEntry("v" + next)));
        });
        var service = CreateService(handler);

        var first = await service.CheckNowAsync();
        first.UpdateAvailable.Should().BeTrue();
        var firstCheckedAt = first.CheckedAt;

        fail = true;
        var second = await service.CheckNowAsync();

        second.LatestRelease!.Version.Should().Be(next, "失败时保留上次成功结果");
        second.Error.Should().Contain("HTTP 403").And.Contain("API rate limit exceeded");
        second.CheckedAt.Should().NotBeNull().And.BeOnOrAfter(firstCheckedAt!.Value);
        second.Checking.Should().BeFalse();
    }

    [Fact]
    public async Task 检查更新_无效JSON记录解析失败()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>not json</html>")
        });
        var service = CreateService(handler);

        var status = await service.CheckNowAsync();

        status.LatestRelease.Should().BeNull();
        status.UpdateAvailable.Should().BeFalse();
        status.Error.Should().Contain("解析失败");
        status.Checking.Should().BeFalse();
    }

    [Fact]
    public async Task 检查更新_网络异常记录连接错误()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("connection refused"));
        var service = CreateService(handler);

        var status = await service.CheckNowAsync();

        status.Error.Should().Contain("无法连接 GitHub").And.Contain("connection refused");
    }

    [Fact]
    public async Task 检查更新_禁用配置时拒绝检查与下载()
    {
        var handler = ReleasesHandler(ReleaseEntry("v" + NextReleaseVersion));
        var service = CreateService(handler, new UpdateCheckOptions { Enabled = false });

        var status = await service.GetStatusAsync();
        status.Enabled.Should().BeFalse();

        var checkAct = async () => await service.CheckNowAsync();
        await checkAct.Should().ThrowAsync<InvalidOperationException>().WithMessage("*禁用*");

        var downloadAct = async () => await service.StartDownloadAsync();
        await downloadAct.Should().ThrowAsync<InvalidOperationException>().WithMessage("*禁用*");

        var scriptAct = async () => await service.GetUpgradeScriptAsync();
        await scriptAct.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task 检查更新_非法仓库配置直接报错不请求网络()
    {
        var handler = ReleasesHandler(ReleaseEntry("v" + NextReleaseVersion));
        var service = CreateService(handler, new UpdateCheckOptions { Repository = "not a repo/path/extra" });

        var status = await service.CheckNowAsync();

        handler.RequestCount.Should().Be(0);
        status.Error.Should().Contain("仓库格式无效");
    }

    [Fact]
    public async Task 检查更新_并发请求单飞共享一次HTTP请求()
    {
        var next = NextReleaseVersion;
        var handler = new StubHandler(async (request, ct) =>
        {
            if (request.RequestUri!.AbsolutePath.Contains("/releases", StringComparison.Ordinal))
            {
                await Task.Delay(150, ct);
                return JsonOk(ReleaseJson(ReleaseEntry("v" + next)));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = CreateService(handler);

        var first = service.CheckNowAsync();
        var second = service.CheckNowAsync();
        var results = await Task.WhenAll(first, second);

        handler.RequestCount.Should().Be(1);
        results.Should().OnlyContain(r => r.UpdateAvailable && r.LatestRelease!.Version == next);
    }

    [Fact]
    public async Task 下载升级包_成功保存并计算SHA256与步骤脚本()
    {
        var next = NextReleaseVersion;
        var zipBytes = BuildZipBytes();
        var handler = new StubHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.Contains("/releases", StringComparison.Ordinal))
            {
                return JsonOk(ReleaseJson(ReleaseEntry("v" + next)));
            }
            if (uri.AbsolutePath.Contains("/zipball/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = CreateService(handler, deploymentMode: "native", operatingSystem: "linux");

        await service.CheckNowAsync();
        var started = await service.StartDownloadAsync();
        started.State.Should().Be("downloading");

        var progress = await WaitForTerminalAsync(service);
        progress.State.Should().Be("completed");
        progress.Error.Should().BeNull();
        progress.Version.Should().Be(next);
        progress.FileName.Should().Be($"zero-nas-{next}.zip");
        progress.Percent.Should().Be(100);
        progress.DownloadedBytes.Should().Be(zipBytes.Length);
        progress.TotalBytes.Should().Be(zipBytes.Length);
        progress.Sha256.Should().Be(Sha256Hex(zipBytes));
        progress.Verified.Should().BeFalse("源码归档无发布摘要可比对");
        progress.ChecksumSource.Should().Be("computed");

        var expectedPath = Path.Combine(_root, "updates", next, $"zero-nas-{next}.zip");
        progress.SavedPath.Should().Be(expectedPath);
        File.Exists(expectedPath).Should().BeTrue();
        File.ReadAllBytes(expectedPath).Should().Equal(zipBytes);
        var checksumFile = expectedPath + ".sha256";
        File.Exists(checksumFile).Should().BeTrue();
        File.ReadAllText(checksumFile).Should().Contain(progress.Sha256!);

        var status = await service.GetStatusAsync();
        status.UpgradeSteps.Select(s => s.Id).Should()
            .Equal("backup", "extract", "build", "restart", "verify");
        status.UpgradeSteps.First(s => s.Id == "extract").Commands
            .Should().Contain(c => c.Contains($"unzip -o '{expectedPath}'", StringComparison.Ordinal));

        var script = await service.GetUpgradeScriptAsync();
        script.FileName.Should().Be($"upgrade-zero-nas-{next}.sh");
        script.Content.Should().Contain($"EXPECTED_SHA256=\"{progress.Sha256}\"");
        script.Content.Should().Contain(expectedPath);
        script.Content.Should().Contain("dotnet publish");
    }

    [Fact]
    public async Task 下载升级包_附件摘要匹配时标记已校验()
    {
        var next = NextReleaseVersion;
        var zipBytes = BuildZipBytes();
        var digest = "sha256:" + Sha256Hex(zipBytes);
        var assetUrl = $"https://github.com/yuebo119/zero-nas/releases/download/v{next}/zero-nas-upgrade-{next}.zip";
        var handler = new StubHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.Contains("/releases?per_page", StringComparison.Ordinal)
                || uri.AbsolutePath.EndsWith("/releases", StringComparison.Ordinal))
            {
                return JsonOk(ReleaseJson(ReleaseEntry(
                    "v" + next,
                    assetsJson: AssetEntry($"zero-nas-upgrade-{next}.zip", zipBytes.Length, assetUrl, digest))));
            }
            if (uri.AbsolutePath.Contains("/releases/download/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = CreateService(handler, deploymentMode: "docker", operatingSystem: "linux");

        await service.CheckNowAsync();
        await service.StartDownloadAsync();
        var progress = await WaitForTerminalAsync(service);

        progress.State.Should().Be("completed");
        progress.Verified.Should().BeTrue();
        progress.ChecksumSource.Should().Be("release-digest");
        progress.FileName.Should().Be($"zero-nas-upgrade-{next}.zip");
        progress.SavedPath.Should().EndWith($"zero-nas-upgrade-{next}.zip");
        File.Exists(progress.SavedPath!).Should().BeTrue();
    }

    [Fact]
    public async Task 下载升级包_摘要不匹配时失败且不落地()
    {
        var next = NextReleaseVersion;
        var zipBytes = BuildZipBytes();
        var digest = "sha256:" + new string('0', 64);
        var assetUrl = $"https://github.com/yuebo119/zero-nas/releases/download/v{next}/zero-nas-upgrade-{next}.zip";
        var handler = new StubHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.Contains("/releases", StringComparison.Ordinal)
                && !uri.AbsolutePath.Contains("/download/", StringComparison.Ordinal))
            {
                return JsonOk(ReleaseJson(ReleaseEntry(
                    "v" + next,
                    assetsJson: AssetEntry($"zero-nas-upgrade-{next}.zip", zipBytes.Length, assetUrl, digest))));
            }
            if (uri.AbsolutePath.Contains("/releases/download/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = CreateService(handler, deploymentMode: "native", operatingSystem: "linux");

        await service.CheckNowAsync();
        await service.StartDownloadAsync();
        var progress = await WaitForTerminalAsync(service);

        progress.State.Should().Be("failed");
        progress.Error.Should().Contain("校验失败");
        var finalPath = Path.Combine(_root, "updates", next, $"zero-nas-upgrade-{next}.zip");
        File.Exists(finalPath).Should().BeFalse();
        File.Exists(finalPath + ".part").Should().BeFalse();
    }

    [Fact]
    public async Task 下载升级包_无可用更新时抛异常()
    {
        var handler = ReleasesHandler();
        var service = CreateService(handler);

        var act = async () => await service.StartDownloadAsync();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*没有可下载*");

        var scriptAct = async () => await service.GetUpgradeScriptAsync();
        await scriptAct.Should().ThrowAsync<InvalidOperationException>().WithMessage("*没有可用*");
    }

    [Fact]
    public async Task 下载升级包_拒绝不可信下载地址()
    {
        var next = NextReleaseVersion;
        var handler = ReleasesHandler(ReleaseEntry(
            "v" + next,
            zipballUrl: "https://evil.example.com/zero-nas.zip"));
        var service = CreateService(handler);

        await service.CheckNowAsync();
        var act = async () => await service.StartDownloadAsync();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*未提供可用*");
    }

    private sealed class BlockingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(
            byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task 下载升级包_取消后进入cancelled且不残留临时文件()
    {
        var next = NextReleaseVersion;
        var handler = new StubHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.Contains("/releases", StringComparison.Ordinal)
                && !uri.AbsolutePath.Contains("/zipball/", StringComparison.Ordinal))
            {
                return JsonOk(ReleaseJson(ReleaseEntry("v" + next)));
            }
            if (uri.AbsolutePath.Contains("/zipball/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new BlockingStream())
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = CreateService(handler, deploymentMode: "native", operatingSystem: "linux");

        await service.CheckNowAsync();
        await service.StartDownloadAsync();
        await Task.Delay(80);
        await service.CancelDownloadAsync();
        var progress = await WaitForTerminalAsync(service);

        progress.State.Should().Be("cancelled");
        progress.Error.Should().BeNull();
        var finalPath = Path.Combine(_root, "updates", next, $"zero-nas-{next}.zip");
        File.Exists(finalPath + ".part").Should().BeFalse();
        File.Exists(finalPath).Should().BeFalse();
    }

    [Fact]
    public async Task 升级脚本_Windows原生部署生成PowerShell脚本与步骤()
    {
        var next = NextReleaseVersion;
        var handler = ReleasesHandler(ReleaseEntry("v" + next));
        var service = CreateService(handler, deploymentMode: "native", operatingSystem: "windows");

        await service.CheckNowAsync();
        var status = await service.GetStatusAsync();
        status.UpgradeSteps.Select(s => s.Id).Should()
            .Equal("backup", "extract", "build", "restart", "verify");
        status.UpgradeSteps.First(s => s.Id == "extract").Commands
            .Should().Contain(c => c.Contains("Expand-Archive", StringComparison.Ordinal));

        var script = await service.GetUpgradeScriptAsync();
        script.FileName.Should().Be($"upgrade-zero-nas-{next}.ps1");
        script.DeploymentMode.Should().Be("native");
        script.Content.Should().Contain("Expand-Archive").And.Contain("Start-Service").And.Contain("Stop-Service");
    }

    [Fact]
    public async Task 升级脚本_Docker部署生成可切换镜像与源码构建的脚本()
    {
        var next = NextReleaseVersion;
        var handler = ReleasesHandler(ReleaseEntry("v" + next));
        var service = CreateService(handler, deploymentMode: "docker", operatingSystem: "windows");

        await service.CheckNowAsync();
        var script = await service.GetUpgradeScriptAsync();

        script.FileName.Should().Be($"upgrade-zero-nas-{next}.ps1");
        script.Content.Should().Contain("docker compose pull").And.Contain("docker compose up -d")
            .And.Contain("ValidateSet").And.Contain("health/live");
    }
}
