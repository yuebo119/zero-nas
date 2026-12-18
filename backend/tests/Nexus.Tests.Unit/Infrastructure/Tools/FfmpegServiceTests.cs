using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Infrastructure.Tools;
using Xunit;

namespace Nexus.Tests.Unit.Infrastructure.Tools;

/// <summary>
/// ffmpeg 一键安装服务测试：
/// 按平台构造内存归档模拟官方构建下载（Windows ZIP / Unix tar.xz），锁定目标目录选择、
/// 进度状态流转、解压白名单（只取 bin 下的 ffmpeg 与 ffprobe）、版本校验与失败状态。
/// </summary>
public class FfmpegServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _projectDir;
    private readonly string _systemDir;

    public FfmpegServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"nexus-ffmpeg-test-{Guid.NewGuid():N}");
        _projectDir = Path.Combine(_root, "project-tools", "ffmpeg");
        _systemDir = Path.Combine(_root, "system-tools", "ffmpeg");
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

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public string? LastUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastUrl = request.RequestUri?.ToString();
            return Task.FromResult(responder(request));
        }
    }

    private static byte[] BuildWindowsZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(zip, "ffmpeg-test/bin/ffmpeg.exe", [0x4D, 0x5A, 0x01, 0x02, 0x03]);
            WriteEntry(zip, "ffmpeg-test/bin/ffprobe.exe", [0x4D, 0x5A, 0x04, 0x05]);
            WriteEntry(zip, "ffmpeg-test/README.txt", Encoding.UTF8.GetBytes("readme"));
        }
        return ms.ToArray();
    }

    private static void WriteEntry(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name);
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static byte[] BuildTestArchive()
        => OperatingSystem.IsWindows() ? BuildWindowsZip() : BuildUnixTarXz();

    private static byte[] BuildUnixTarXz()
    {
        var workDir = Path.Combine(Path.GetTempPath(), $"nexus-ffmpeg-archive-{Guid.NewGuid():N}");
        var binDir = Path.Combine(workDir, "ffmpeg-test", "bin");
        Directory.CreateDirectory(binDir);
        try
        {
            File.WriteAllBytes(Path.Combine(binDir, "ffmpeg"), [0x7F, 0x45, 0x4C, 0x46]);
            File.WriteAllBytes(Path.Combine(binDir, "ffprobe"), [0x7F, 0x45, 0x4C, 0x46]);
            File.WriteAllText(Path.Combine(workDir, "ffmpeg-test", "README.txt"), "readme");

            var archivePath = Path.Combine(workDir, "ffmpeg-test.tar.xz");
            var psi = new ProcessStartInfo("tar")
            {
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-cJf");
            psi.ArgumentList.Add(archivePath);
            psi.ArgumentList.Add("-C");
            psi.ArgumentList.Add(workDir);
            psi.ArgumentList.Add("ffmpeg-test");

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("无法启动 tar 生成测试归档");
            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"tar 生成测试归档失败: {stderr}");
            }

            return File.ReadAllBytes(archivePath);
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); }
            catch { /* 清理失败不影响结论 */ }
        }
    }

    private static StubFactory OkFactory(out StubHandler handler)
    {
        handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(BuildTestArchive())
        });
        return new StubFactory(handler);
    }

    private static async Task<FfmpegInstallProgressDto> WaitForTerminalAsync(FfmpegService service)
    {
        for (var i = 0; i < 250; i++)
        {
            var progress = service.GetProgress();
            if (progress.State is "completed" or "failed" or "cancelled")
            {
                return progress;
            }
            await Task.Delay(20);
        }
        return service.GetProgress();
    }

    [Theory]
    [InlineData(FfmpegInstallTargets.Project)]
    [InlineData(FfmpegInstallTargets.System)]
    public async Task 下载安装_应解压白名单二进制并校验可用(string target)
    {
        var factory = OkFactory(out _);
        var probedPaths = new List<string>();
        var service = new FfmpegService(
            factory,
            NullLogger<FfmpegService>.Instance,
            _projectDir,
            _systemDir,
            (path, _) =>
            {
                probedPaths.Add(path);
                return Task.FromResult<string?>("ffmpeg version test-build");
            });

        var started = await service.StartDownloadAsync(target);
        started.State.Should().Be("downloading");

        var progress = await WaitForTerminalAsync(service);
        progress.State.Should().Be("completed");
        progress.Percent.Should().Be(100);
        progress.Version.Should().Be("ffmpeg version test-build");

        var expectedDir = target == FfmpegInstallTargets.System ? _systemDir : _projectDir;
        var installedFfmpeg = Path.Combine(expectedDir,
            OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        progress.InstalledPath.Should().Be(installedFfmpeg);
        File.Exists(installedFfmpeg).Should().BeTrue();
        probedPaths.Should().ContainSingle();
        // 先移入最终目录再校验（避免执行暂存目录 exe 后被 Windows 文件锁阻塞替换）
        probedPaths[0].Should().Be(installedFfmpeg);

        if (OperatingSystem.IsWindows())
        {
            File.ReadAllBytes(installedFfmpeg).Should().Equal(0x4D, 0x5A, 0x01, 0x02, 0x03);
            File.Exists(Path.Combine(expectedDir, "ffprobe.exe")).Should().BeTrue();
            File.Exists(Path.Combine(expectedDir, "README.txt")).Should().BeFalse("只抽取白名单内的可执行文件");
        }

        var status = await service.GetStatusAsync();
        status.Available.Should().BeTrue();
        status.Version.Should().Be("ffmpeg version test-build");
        status.Source.Should().Be(target);
        status.ExecutablePath.Should().Be(installedFfmpeg);
        status.ProjectInstallDirectory.Should().Be(_projectDir);
        status.SystemInstallDirectory.Should().Be(_systemDir);
        status.RecommendedTarget.Should().Be(FfmpegInstallTargets.Project);
    }

    [Fact]
    public async Task 下载失败_进度应进入failed并带错误信息()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("maintenance")
        });
        var service = new FfmpegService(
            new StubFactory(handler),
            NullLogger<FfmpegService>.Instance,
            _projectDir,
            _systemDir,
            (_, _) => Task.FromResult<string?>("unused"));

        await service.StartDownloadAsync(null);

        var progress = await WaitForTerminalAsync(service);
        progress.State.Should().Be("failed");
        progress.Error.Should().Contain("503");
    }

    [Fact]
    public async Task 校验失败_不应留下最终二进制且标记failed()
    {
        var factory = OkFactory(out _);
        var service = new FfmpegService(
            factory,
            NullLogger<FfmpegService>.Instance,
            _projectDir,
            _systemDir,
            (_, _) => Task.FromResult<string?>(null));

        await service.StartDownloadAsync(FfmpegInstallTargets.Project);

        var progress = await WaitForTerminalAsync(service);
        progress.State.Should().Be("failed");
        progress.Error.Should().Contain("校验失败");
        File.Exists(Path.Combine(_projectDir, OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg"))
            .Should().BeFalse();
    }

    [Fact]
    public async Task 非法安装位置_应抛出ArgumentException()
    {
        var factory = OkFactory(out _);
        var service = new FfmpegService(
            factory,
            NullLogger<FfmpegService>.Instance,
            _projectDir,
            _systemDir,
            (_, _) => Task.FromResult<string?>("v"));

        var act = () => service.StartDownloadAsync("not-a-target");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task 默认目标为项目目录_且下载地址使用官方HTTPS源()
    {
        var factory = OkFactory(out var handler);
        var service = new FfmpegService(
            factory,
            NullLogger<FfmpegService>.Instance,
            _projectDir,
            _systemDir,
            (_, _) => Task.FromResult<string?>("v"));

        var started = await service.StartDownloadAsync(null);

        started.Target.Should().Be(FfmpegInstallTargets.Project);
        var progress = await WaitForTerminalAsync(service);
        progress.State.Should().Be("completed");
        handler.LastUrl.Should().NotBeNull();
        handler.LastUrl!.Should().StartWith("https://");
        if (OperatingSystem.IsWindows())
        {
            handler.LastUrl.Should().Contain("gyan.dev/ffmpeg/builds/");
        }
    }
}
