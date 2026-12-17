using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Docker;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Infrastructure.Docker;

/// <summary>
/// 容器运行时探测测试：按操作系统验证 Docker / wslc 检测、状态判定与权威安装选项。
/// </summary>
public class ContainerRuntimeServiceTests
{
    private sealed class FakeRuntimeProbeHost : IRuntimeProbeHost
    {
        public bool IsWindows { get; init; }
        public bool IsLinux { get; init; }
        public bool IsMacOS { get; init; }
        public string Architecture { get; init; } = "x64";
        public string? DockerExecutable { get; init; }
        public string? DockerDesktopExecutable { get; init; }
        public string? WslcExecutable { get; init; }
        public string? WslExecutable { get; init; }
        public bool UnixDockerSocket { get; init; }
        public bool AuthenticodeResult { get; init; } = true;
        public Dictionary<string, RuntimeCommandResult> Responses { get; } = [];
        public List<string> Invocations { get; } = [];
        public List<string> StartedDetached { get; } = [];

        public string? FindDockerExecutable() => DockerExecutable;
        public string? FindDockerDesktopExecutable() => DockerDesktopExecutable;
        public string? FindWslcExecutable() => WslcExecutable;
        public string? FindWslExecutable() => WslExecutable;
        public bool HasUnixDockerSocket() => UnixDockerSocket;

        public Task<RuntimeCommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken ct = default)
        {
            var key = Key(executable, arguments);
            Invocations.Add(key);
            var result = Responses.TryGetValue(key, out var configured)
                ? configured
                : new RuntimeCommandResult(-1, string.Empty, "not configured");
            return Task.FromResult(result);
        }

        public void StartDetached(string executable, IReadOnlyList<string> arguments)
        {
            StartedDetached.Add(Key(executable, arguments));
        }

        public Task<bool> VerifyAuthenticodeAsync(string filePath, string expectedPublisher, CancellationToken ct = default)
            => Task.FromResult(AuthenticodeResult);

        public static string Key(string executable, IReadOnlyList<string> arguments)
            => $"{executable}|{string.Join(" ", arguments)}";
    }

    private static ContainerRuntimeService CreateService(
        FakeRuntimeProbeHost host,
        bool dockerDaemonAvailable = false)
    {
        var dockerService = Substitute.For<IDockerService>();
        dockerService.IsDockerAvailableAsync().Returns(Task.FromResult(dockerDaemonAvailable));
        return new ContainerRuntimeService(
            host,
            Substitute.For<IHttpClientFactory>(),
            dockerService,
            NullLogger<ContainerRuntimeService>.Instance);
    }

    [Fact]
    public async Task Windows_仅安装Wslc_应识别为wslc_only并给出Docker官方安装选项()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsWindows = true,
            WslcExecutable = "wslc.exe",
            WslExecutable = "wsl.exe",
            Architecture = "x64",
        };
        host.Responses[FakeRuntimeProbeHost.Key("wslc.exe", ["version"])] =
            new RuntimeCommandResult(0, "wslc 3.0.5.0", string.Empty);
        host.Responses[FakeRuntimeProbeHost.Key("wsl.exe", ["--version"])] =
            new RuntimeCommandResult(0, string.Concat("WSL 3.0.5.0".Select(c => c + "\0")), string.Empty);

        var service = CreateService(host);
        var info = await service.GetRuntimeInfoAsync();

        info.Platform.Should().Be("windows");
        info.State.Should().Be(ContainerRuntimeStates.WslcOnly);
        info.ActiveRuntime.Should().Be(ContainerRuntimeKinds.Wslc);
        info.DockerManagerAvailable.Should().BeFalse();
        info.Docker.Installed.Should().BeFalse();
        info.Wslc.PlatformSupported.Should().BeTrue();
        info.Wslc.Installed.Should().BeTrue();
        info.Wslc.Version.Should().Be("3.0.5.0");
        info.Wslc.WslInstalled.Should().BeTrue();
        info.Wslc.WslVersion.Should().Be("3.0.5.0");

        var option = info.InstallOptions.Should().ContainSingle().Subject;
        option.Runtime.Should().Be(ContainerRuntimeKinds.Docker);
        option.SourceUrl.Should().Be("https://desktop.docker.com/win/main/amd64/Docker%20Desktop%20Installer.exe");
        option.AutoInstallSupported.Should().BeTrue();
        option.RequiresAdmin.Should().BeFalse();
    }

    [Fact]
    public async Task Windows_未安装Docker和Wslc_应返回not_installed与Docker和WSL两个安装选项()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsWindows = true,
            WslExecutable = "wsl.exe",
            Architecture = "arm64",
        };
        host.Responses[FakeRuntimeProbeHost.Key("wsl.exe", ["--version"])] =
            new RuntimeCommandResult(0, "WSL 3.0.5.0", string.Empty);

        var service = CreateService(host);
        var info = await service.GetRuntimeInfoAsync();

        info.State.Should().Be(ContainerRuntimeStates.NotInstalled);
        info.ActiveRuntime.Should().Be("none");
        info.InstallOptions.Should().HaveCount(2);
        info.InstallOptions.Should().Contain(o =>
            o.Runtime == ContainerRuntimeKinds.Docker
            && o.SourceUrl == "https://desktop.docker.com/win/main/arm64/Docker%20Desktop%20Installer.exe");
        info.InstallOptions.Should().Contain(o =>
            o.Runtime == ContainerRuntimeKinds.Wslc
            && o.Command == "wsl --update"
            && o.RequiresAdmin);
    }

    [Fact]
    public async Task Windows_已安装DockerDesktop但守护进程未运行_应识别为docker_stopped()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsWindows = true,
            DockerExecutable = "docker.exe",
            DockerDesktopExecutable = @"C:\Program Files\Docker\Docker\Docker Desktop.exe",
            WslcExecutable = "wslc.exe",
        };
        host.Responses[FakeRuntimeProbeHost.Key("docker.exe", ["--version"])] =
            new RuntimeCommandResult(0, "Docker version 27.1.0, build abc", string.Empty);
        host.Responses[FakeRuntimeProbeHost.Key("wslc.exe", ["version"])] =
            new RuntimeCommandResult(0, "wslc 3.0.5.0", string.Empty);

        var service = CreateService(host, dockerDaemonAvailable: false);
        var info = await service.GetRuntimeInfoAsync();

        info.State.Should().Be(ContainerRuntimeStates.DockerStopped);
        info.ActiveRuntime.Should().Be(ContainerRuntimeKinds.Docker);
        info.Docker.Installed.Should().BeTrue();
        info.Docker.DaemonAvailable.Should().BeFalse();
        info.Docker.DesktopInstalled.Should().BeTrue();
        info.Docker.Version.Should().Be("Docker version 27.1.0, build abc");
        info.InstallOptions.Should().BeEmpty("Docker 已安装时由启动按钮处理，不重复提示安装");
    }

    [Fact]
    public async Task Windows_Docker守护进程可用_应识别为ready并带出服务端版本()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsWindows = true,
            DockerExecutable = "docker.exe",
        };
        host.Responses[FakeRuntimeProbeHost.Key("docker.exe", ["version", "--format", "{{.Server.Version}}"])] =
            new RuntimeCommandResult(0, "27.1.0", string.Empty);

        var service = CreateService(host, dockerDaemonAvailable: true);
        var info = await service.GetRuntimeInfoAsync();

        info.State.Should().Be(ContainerRuntimeStates.Ready);
        info.ActiveRuntime.Should().Be(ContainerRuntimeKinds.Docker);
        info.DockerManagerAvailable.Should().BeTrue();
        info.Docker.Version.Should().Be("27.1.0");
        info.InstallOptions.Should().BeEmpty();
    }

    [Fact]
    public async Task Linux_未安装Docker_应返回not_installed与get_docker_com官方脚本选项()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsLinux = true,
            Architecture = "x64",
        };

        var service = CreateService(host);
        var info = await service.GetRuntimeInfoAsync();

        info.Platform.Should().Be("linux");
        info.State.Should().Be(ContainerRuntimeStates.NotInstalled);
        info.Wslc.PlatformSupported.Should().BeFalse();
        info.Wslc.Installed.Should().BeFalse();

        var option = info.InstallOptions.Should().ContainSingle().Subject;
        option.Runtime.Should().Be(ContainerRuntimeKinds.Docker);
        option.SourceUrl.Should().Be("https://get.docker.com");
        option.Command.Should().Contain("curl -fsSL https://get.docker.com");
        option.AutoInstallSupported.Should().BeTrue();
        option.RequiresAdmin.Should().BeTrue();
    }

    [Fact]
    public async Task MacOS_未安装Docker_应仅给出手动安装指引()
    {
        var host = new FakeRuntimeProbeHost
        {
            IsMacOS = true,
            Architecture = "arm64",
        };

        var service = CreateService(host);
        var info = await service.GetRuntimeInfoAsync();

        info.Platform.Should().Be("macos");
        info.State.Should().Be(ContainerRuntimeStates.NotInstalled);

        var option = info.InstallOptions.Should().ContainSingle().Subject;
        option.Runtime.Should().Be(ContainerRuntimeKinds.Docker);
        option.AutoInstallSupported.Should().BeFalse();
        option.SourceUrl.Should().Be("https://docs.docker.com/desktop/setup/install/mac-install/");
    }

    [Fact]
    public async Task StartInstallAsync_不支持的运行时_应抛出ArgumentException()
    {
        var service = CreateService(new FakeRuntimeProbeHost { IsLinux = true });

        var act = async () => await service.StartInstallAsync("podman");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task StartInstallAsync_非Windows安装wslc_应抛出InvalidOperationException()
    {
        var service = CreateService(new FakeRuntimeProbeHost { IsLinux = true });

        var act = async () => await service.StartInstallAsync(ContainerRuntimeKinds.Wslc);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Windows*");
    }

    [Fact]
    public void GetInstallProgress_初始应为idle()
    {
        var service = CreateService(new FakeRuntimeProbeHost { IsWindows = true });

        var progress = service.GetInstallProgress();

        progress.State.Should().Be("idle");
        progress.Runtime.Should().BeEmpty();
        progress.Percent.Should().Be(0);
    }
}
