using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// 容器运行时探测与一键安装服务。
///
/// 按操作系统探测 Docker（CLI / 守护进程 / Docker Desktop）与 Windows 上的 WSL + wslc：
/// - 探测结果给出当前状态（ready / docker-stopped / wslc-only / not-installed）、
///   已安装运行时版本与权威来源安装选项；
/// - 管理员触发安装时后台从权威源下载并安装（Windows Docker Desktop per-user、
///   Linux Docker 官方 get.docker.com 脚本、Windows wsl --update 启用 wslc），
///   进度在内存快照中维护。
/// </summary>
public partial class ContainerRuntimeService : IContainerRuntimeService
{
    private const string DockerWindowsInstallerAmd64 =
        "https://desktop.docker.com/win/main/amd64/Docker%20Desktop%20Installer.exe";
    private const string DockerWindowsInstallerArm64 =
        "https://desktop.docker.com/win/main/arm64/Docker%20Desktop%20Installer.exe";
    private const string DockerLinuxInstallScriptUrl = "https://get.docker.com";
    private const string DockerMacInstallDocsUrl = "https://docs.docker.com/desktop/setup/install/mac-install/";
    private const string WslInstallDocsUrl = "https://learn.microsoft.com/windows/wsl/install";
    private const long MaxInstallDownloadBytes = 2L * 1024 * 1024 * 1024;
    private const int DownloadBufferSize = 81920;

    private static readonly TimeSpan VersionProbeTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DockerDaemonWaitTimeout = TimeSpan.FromSeconds(60);

    private readonly IRuntimeProbeHost _host;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDockerService _dockerService;
    private readonly ILogger<ContainerRuntimeService> _logger;

    private readonly object _progressLock = new();
    private RuntimeInstallProgressDto _progress = new(
        "idle", string.Empty, 0, 0, 0, string.Empty, null, null, null, null, null);
    private CancellationTokenSource? _installCts;

    public ContainerRuntimeService(
        IHttpClientFactory httpClientFactory,
        IDockerService dockerService,
        ILogger<ContainerRuntimeService> logger)
        : this(new SystemRuntimeProbeHost(), httpClientFactory, dockerService, logger)
    {
    }

    internal ContainerRuntimeService(
        IRuntimeProbeHost host,
        IHttpClientFactory httpClientFactory,
        IDockerService dockerService,
        ILogger<ContainerRuntimeService> logger)
    {
        _host = host;
        _httpClientFactory = httpClientFactory;
        _dockerService = dockerService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ContainerRuntimeInfoDto> GetRuntimeInfoAsync(CancellationToken ct = default)
    {
        var platform = _host.IsWindows ? "windows" : _host.IsLinux ? "linux" : _host.IsMacOS ? "macos" : "unknown";

        var dockerCliPath = _host.FindDockerExecutable();
        var dockerDesktopPath = _host.IsWindows ? _host.FindDockerDesktopExecutable() : null;
        var dockerInstalled = dockerCliPath != null || dockerDesktopPath != null;
        var dockerEndpoint = ResolveDockerEndpoint();

        var daemonAvailable = false;
        var dockerHostConfigured = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOCKER_HOST"));
        if (dockerInstalled || dockerHostConfigured || _host.HasUnixDockerSocket())
        {
            try
            {
                daemonAvailable = await _dockerService.IsDockerAvailableAsync();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Docker 守护进程探测失败");
                daemonAvailable = false;
            }
        }

        string? dockerVersion = null;
        if (dockerCliPath != null)
        {
            if (daemonAvailable)
            {
                var serverResult = await _host.RunAsync(
                    dockerCliPath, ["version", "--format", "{{.Server.Version}}"], VersionProbeTimeout, ct);
                if (serverResult.Success)
                {
                    dockerVersion = CleanOutput(serverResult.StandardOutput);
                }
            }

            if (string.IsNullOrWhiteSpace(dockerVersion))
            {
                var cliResult = await _host.RunAsync(dockerCliPath, ["--version"], VersionProbeTimeout, ct);
                if (cliResult.Success)
                {
                    dockerVersion = CleanOutput(cliResult.StandardOutput);
                }
            }
        }

        var wslcInfo = await ProbeWslcAsync(ct);
        if (daemonAvailable)
        {
            dockerInstalled = true;
        }

        var state = daemonAvailable
            ? ContainerRuntimeStates.Ready
            : dockerInstalled
                ? ContainerRuntimeStates.DockerStopped
                : wslcInfo.Installed
                    ? ContainerRuntimeStates.WslcOnly
                    : ContainerRuntimeStates.NotInstalled;

        var activeRuntime = daemonAvailable || dockerInstalled
            ? ContainerRuntimeKinds.Docker
            : wslcInfo.Installed
                ? ContainerRuntimeKinds.Wslc
                : "none";

        var dockerInfo = new DockerRuntimeStatusDto(
            Installed: dockerInstalled,
            DaemonAvailable: daemonAvailable,
            DesktopInstalled: dockerDesktopPath != null,
            ExecutablePath: dockerCliPath ?? dockerDesktopPath,
            Version: string.IsNullOrWhiteSpace(dockerVersion) ? null : dockerVersion,
            Endpoint: dockerEndpoint);

        var installOptions = BuildInstallOptions(
            platform, NormalizeDockerArch(_host.Architecture), dockerInstalled, wslcInfo);

        return new ContainerRuntimeInfoDto(
            Platform: platform,
            Architecture: _host.Architecture,
            State: state,
            ActiveRuntime: activeRuntime,
            DockerManagerAvailable: daemonAvailable,
            Docker: dockerInfo,
            Wslc: wslcInfo,
            InstallOptions: installOptions);
    }

    /// <inheritdoc />
    public Task<RuntimeInstallProgressDto> StartInstallAsync(string runtime, CancellationToken ct = default)
    {
        var normalized = (runtime ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is not (ContainerRuntimeKinds.Docker or ContainerRuntimeKinds.Wslc))
        {
            throw new ArgumentException("不支持的容器运行时类型，仅支持 docker 或 wslc", nameof(runtime));
        }

        if (normalized == ContainerRuntimeKinds.Wslc && !_host.IsWindows)
        {
            throw new InvalidOperationException("wslc 仅支持 Windows");
        }

        if (normalized == ContainerRuntimeKinds.Docker && _host.IsMacOS)
        {
            throw new InvalidOperationException("macOS 请从 Docker 官网下载安装 Docker Desktop");
        }

        if (normalized == ContainerRuntimeKinds.Docker && !_host.IsWindows && !_host.IsLinux)
        {
            throw new InvalidOperationException("当前操作系统不支持自动安装容器运行时");
        }

        var sourceUrl = normalized == ContainerRuntimeKinds.Docker
            ? ResolveDockerDownloadUrl()
            : WslInstallDocsUrl;

        lock (_progressLock)
        {
            if (IsActive(_progress.State))
            {
                return Task.FromResult(_progress);
            }

            _installCts?.Dispose();
            _installCts = new CancellationTokenSource();
            var token = _installCts.Token;
            _progress = new RuntimeInstallProgressDto(
                State: "downloading",
                Runtime: normalized,
                DownloadedBytes: 0,
                TotalBytes: 0,
                Percent: 0,
                Message: normalized == ContainerRuntimeKinds.Docker
                    ? "准备从官方源下载 Docker..."
                    : "准备更新 WSL/wslc...",
                Error: null,
                SourceUrl: sourceUrl,
                Version: null,
                StartedAt: DateTime.UtcNow,
                CompletedAt: null);
            var snapshot = _progress;
            _ = Task.Run(() => RunInstallAsync(normalized, token), CancellationToken.None);
            return Task.FromResult(snapshot);
        }
    }

    /// <inheritdoc />
    public RuntimeInstallProgressDto GetInstallProgress()
    {
        lock (_progressLock)
        {
            return _progress;
        }
    }

    /// <inheritdoc />
    public Task<RuntimeInstallProgressDto> CancelInstallAsync(CancellationToken ct = default)
    {
        RuntimeInstallProgressDto snapshot;
        lock (_progressLock)
        {
            if (IsActive(_progress.State))
            {
                try
                {
                    _installCts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // 任务刚好结束
                }
            }

            snapshot = _progress;
        }

        return Task.FromResult(snapshot);
    }

    private async Task<WslcRuntimeStatusDto> ProbeWslcAsync(CancellationToken ct)
    {
        if (!_host.IsWindows)
        {
            return new WslcRuntimeStatusDto(false, false, null, null, false, null, null);
        }

        var wslcPath = _host.FindWslcExecutable();
        var wslPath = _host.FindWslExecutable();
        string? wslcVersion = null;
        string? wslVersion = null;

        if (wslcPath != null)
        {
            var result = await _host.RunAsync(wslcPath, ["version"], VersionProbeTimeout, ct);
            if (result.Success)
            {
                wslcVersion = ExtractVersion(result.CombinedOutput) ?? "unknown";
            }
        }

        if (wslPath != null)
        {
            var result = await _host.RunAsync(wslPath, ["--version"], VersionProbeTimeout, ct);
            if (result.Success)
            {
                wslVersion = ExtractVersion(CleanOutput(result.CombinedOutput)) ?? "unknown";
            }
        }

        return new WslcRuntimeStatusDto(
            PlatformSupported: true,
            Installed: wslcPath != null,
            Version: wslcVersion,
            ExecutablePath: wslcPath,
            WslInstalled: wslPath != null,
            WslVersion: wslVersion,
            WslExecutablePath: wslPath);
    }

    private static List<ContainerRuntimeInstallOptionDto> BuildInstallOptions(
        string platform, string archiveArchitecture, bool dockerInstalled, WslcRuntimeStatusDto wslc)
    {
        var options = new List<ContainerRuntimeInstallOptionDto>();

        // 仅当 Docker 未安装时列出 Docker 安装选项：已安装但未运行由“启动 Docker”处理
        if (!dockerInstalled)
        {
            options.AddRange(BuildDockerOptions(platform, archiveArchitecture));
        }

        if (platform == "windows" && !dockerInstalled && !wslc.Installed)
        {
            options.Add(new ContainerRuntimeInstallOptionDto(
                Runtime: ContainerRuntimeKinds.Wslc,
                DisplayName: "WSL + wslc",
                SourceName: "learn.microsoft.com",
                SourceUrl: WslInstallDocsUrl,
                Command: wslc.WslInstalled ? "wsl --update" : "wsl --install --no-distribution",
                AutoInstallSupported: true,
                RequiresAdmin: true));
        }

        return options;
    }

    private static IEnumerable<ContainerRuntimeInstallOptionDto> BuildDockerOptions(string platform, string archiveArchitecture)
    {
        if (platform == "windows")
        {
            yield return new ContainerRuntimeInstallOptionDto(
                Runtime: ContainerRuntimeKinds.Docker,
                DisplayName: "Docker Desktop",
                SourceName: "desktop.docker.com",
                SourceUrl: archiveArchitecture == "arm64"
                    ? DockerWindowsInstallerArm64
                    : DockerWindowsInstallerAmd64,
                Command: "Docker Desktop Installer.exe install --user --quiet --accept-license --backend=wsl-2",
                AutoInstallSupported: true,
                RequiresAdmin: false);
        }
        else if (platform == "linux")
        {
            yield return new ContainerRuntimeInstallOptionDto(
                Runtime: ContainerRuntimeKinds.Docker,
                DisplayName: "Docker Engine",
                SourceName: "get.docker.com",
                SourceUrl: DockerLinuxInstallScriptUrl,
                Command: "curl -fsSL https://get.docker.com | sudo sh",
                AutoInstallSupported: true,
                RequiresAdmin: true);
        }
        else if (platform == "macos")
        {
            yield return new ContainerRuntimeInstallOptionDto(
                Runtime: ContainerRuntimeKinds.Docker,
                DisplayName: "Docker Desktop",
                SourceName: "docs.docker.com",
                SourceUrl: DockerMacInstallDocsUrl,
                Command: "从 Docker 官网下载 Docker Desktop for Mac 并安装",
                AutoInstallSupported: false,
                RequiresAdmin: false);
        }
    }

    private async Task RunInstallAsync(string runtime, CancellationToken ct)
    {
        try
        {
            if (runtime == ContainerRuntimeKinds.Docker)
            {
                if (_host.IsWindows)
                {
                    await InstallDockerDesktopAsync(ct);
                }
                else
                {
                    await InstallDockerEngineLinuxAsync(ct);
                }
            }
            else
            {
                await InstallWslAsync(ct);
            }

            SetActiveProgress("configuring", runtime, "正在校验运行时状态...");

            if (runtime == ContainerRuntimeKinds.Docker)
            {
                _dockerService.InvalidateAvailabilityCache();
                var ready = await WaitForDockerDaemonAsync(ct);
                var info = await GetRuntimeInfoAsync(ct);
                if (!info.Docker.Installed && !info.Docker.DaemonAvailable)
                {
                    SetFailedProgress(runtime, "安装流程已结束，但未检测到 Docker 安装或运行", info.Docker.Version);
                    return;
                }

                var message = ready
                    ? "Docker 已安装并已就绪"
                    : info.Docker.DaemonAvailable
                        ? "Docker 已安装并已就绪"
                        : "Docker 已安装，首次启动 Docker Desktop 并接受许可后生效";
                SetCompletedProgress(runtime, info.Docker.Version, message);
            }
            else
            {
                var info = await GetRuntimeInfoAsync(ct);
                if (!info.Wslc.Installed)
                {
                    SetFailedProgress(runtime, "WSL 已更新但未检测到 wslc，可能需要重启系统或在管理员终端手动运行 wsl --update", info.Wslc.Version);
                    return;
                }

                SetCompletedProgress(runtime, info.Wslc.Version, $"WSL/wslc 已就绪（版本 {info.Wslc.Version ?? "unknown"}）");
            }
        }
        catch (OperationCanceledException)
        {
            SetProgress("cancelled", runtime, message: "已取消安装");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "容器运行时安装失败: {Runtime}", runtime);
            SetFailedProgress(runtime, ex.Message, null);
        }
    }

    private async Task InstallDockerDesktopAsync(CancellationToken ct)
    {
        var sourceUrl = ResolveDockerDownloadUrl();
        var tempDir = Path.Combine(Path.GetTempPath(), "nexus-runtime-install", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var installerPath = Path.Combine(tempDir, "Docker Desktop Installer.exe");
        try
        {
            await DownloadFileAsync(sourceUrl, installerPath, ContainerRuntimeKinds.Docker, ct);

            SetActiveProgress("installing", ContainerRuntimeKinds.Docker, "正在校验 Docker Desktop 安装包签名...");
            var signatureValid = await _host.VerifyAuthenticodeAsync(installerPath, "Docker Inc", ct);
            if (!signatureValid)
            {
                throw new InvalidOperationException("Docker Desktop 安装包 Authenticode 签名校验失败，已中止安装");
            }

            SetActiveProgress("installing", ContainerRuntimeKinds.Docker, "正在安装 Docker Desktop（per-user，可能需要数分钟）...");
            var installResult = await _host.RunAsync(
                installerPath,
                ["install", "--user", "--quiet", "--accept-license", "--backend=wsl-2"],
                TimeSpan.FromMinutes(20),
                ct);
            if (!installResult.Success)
            {
                throw new InvalidOperationException(
                    $"Docker Desktop 安装失败（退出码 {installResult.ExitCode}）: {Truncate(installResult.CombinedOutput, 500)}");
            }

            // 尝试启动刚安装的 Docker Desktop（per-user 安装目录已在探测候选中）
            var desktopPath = _host.FindDockerDesktopExecutable();
            if (desktopPath != null)
            {
                try
                {
                    _host.StartDetached(desktopPath, []);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "启动 Docker Desktop 失败，可能需要用户手动启动");
                }
            }
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private async Task InstallDockerEngineLinuxAsync(CancellationToken ct)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "nexus-runtime-install", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var scriptPath = Path.Combine(tempDir, "get-docker.sh");
        try
        {
            await DownloadFileAsync(DockerLinuxInstallScriptUrl, scriptPath, ContainerRuntimeKinds.Docker, ct);

            var head = await File.ReadAllTextAsync(scriptPath, ct);
            if (!head.TrimStart().StartsWith("#!", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("下载的 Docker 安装脚本格式异常，已中止");
            }

            SetActiveProgress("installing", ContainerRuntimeKinds.Docker, "正在执行 Docker 官方安装脚本（需要 root 或免密 sudo）...");

            RuntimeCommandResult installResult;
            var idResult = await _host.RunAsync("id", ["-u"], VersionProbeTimeout, ct);
            if (idResult.Success && idResult.StandardOutput.Trim() == "0")
            {
                installResult = await _host.RunAsync("/bin/sh", [scriptPath], TimeSpan.FromMinutes(15), ct);
            }
            else
            {
                var sudoCheck = await _host.RunAsync("sudo", ["-n", "true"], VersionProbeTimeout, ct);
                if (!sudoCheck.Success)
                {
                    throw new InvalidOperationException(
                        "安装 Docker Engine 需要 root 权限（当前进程非 root 且无免密 sudo），请在服务器终端执行: curl -fsSL https://get.docker.com | sudo sh");
                }

                installResult = await _host.RunAsync("sudo", ["-n", "/bin/sh", scriptPath], TimeSpan.FromMinutes(15), ct);
            }

            if (!installResult.Success)
            {
                throw new InvalidOperationException(
                    $"Docker Engine 安装失败（退出码 {installResult.ExitCode}）: {Truncate(installResult.CombinedOutput, 500)}");
            }

            SetActiveProgress("configuring", ContainerRuntimeKinds.Docker, "正在启用 Docker 服务...");
            var enableResult = await _host.RunAsync("systemctl", ["enable", "--now", "docker"], TimeSpan.FromSeconds(30), ct);
            if (!enableResult.Success)
            {
                _logger.LogWarning("systemctl enable --now docker 未成功: {Error}", Truncate(enableResult.CombinedOutput, 300));
            }
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private async Task InstallWslAsync(CancellationToken ct)
    {
        var wslPath = _host.FindWslExecutable();
        if (wslPath == null)
        {
            throw new InvalidOperationException(
                "未找到 wsl.exe，请先在 Windows 中启用 WSL 功能（参考 https://learn.microsoft.com/windows/wsl/install）");
        }

        SetActiveProgress("installing", ContainerRuntimeKinds.Wslc, "正在执行 wsl --update 更新 WSL/wslc（可能需要管理员权限）...");
        var updateResult = await _host.RunAsync(wslPath, ["--update"], TimeSpan.FromMinutes(15), ct);
        if (!updateResult.Success)
        {
            throw new InvalidOperationException(
                $"wsl --update 失败（退出码 {updateResult.ExitCode}）: {Truncate(updateResult.CombinedOutput, 500)}。请在管理员终端手动运行 wsl --update");
        }

        if (_host.FindWslcExecutable() == null)
        {
            SetActiveProgress("installing", ContainerRuntimeKinds.Wslc, "WSL 已更新，正在执行 wsl --install --no-distribution 启用 wslc...");
            var installResult = await _host.RunAsync(wslPath, ["--install", "--no-distribution"], TimeSpan.FromMinutes(15), ct);
            if (!installResult.Success)
            {
                throw new InvalidOperationException(
                    $"wsl --install --no-distribution 失败（退出码 {installResult.ExitCode}）: {Truncate(installResult.CombinedOutput, 500)}。请在管理员终端手动执行该命令");
            }
        }
    }

    private async Task<bool> WaitForDockerDaemonAsync(CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + DockerDaemonWaitTimeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            _dockerService.InvalidateAvailabilityCache();
            if (await _dockerService.IsDockerAvailableAsync())
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromSeconds(3), ct);
        }

        return false;
    }

    private async Task DownloadFileAsync(string url, string destinationPath, string runtime, CancellationToken ct)
    {
        SetActiveProgress("downloading", runtime, $"正在从官方源下载: {url}");
        var client = _httpClientFactory.CreateClient("ContainerRuntimeInstaller");
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? 0;
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        await using var output = new FileStream(
            destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, DownloadBufferSize, useAsync: true);

        var buffer = new byte[DownloadBufferSize];
        long downloadedBytes = 0;
        var lastReport = DateTime.UtcNow;
        while (true)
        {
            var read = await input.ReadAsync(buffer.AsMemory(), ct);
            if (read <= 0)
            {
                break;
            }

            downloadedBytes += read;
            if (downloadedBytes > MaxInstallDownloadBytes)
            {
                throw new InvalidOperationException($"安装包超过大小上限（{MaxInstallDownloadBytes / 1024 / 1024} MB），已中止下载");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), ct);

            if (DateTime.UtcNow - lastReport >= TimeSpan.FromMilliseconds(300))
            {
                lastReport = DateTime.UtcNow;
                var percent = totalBytes > 0 ? Math.Min(100, downloadedBytes * 100.0 / totalBytes) : 0;
                UpdateDownloadProgress(runtime, downloadedBytes, totalBytes, percent);
            }
        }

        var finalPercent = totalBytes > 0 ? 100 : 0;
        UpdateDownloadProgress(runtime, downloadedBytes, totalBytes, finalPercent);
    }

    private void UpdateDownloadProgress(string runtime, long downloadedBytes, long totalBytes, double percent)
    {
        var message = totalBytes > 0
            ? $"正在下载容器运行时: {downloadedBytes / 1048576.0:F1}/{totalBytes / 1048576.0:F1} MB"
            : $"正在下载容器运行时: {downloadedBytes / 1048576.0:F1} MB";
        lock (_progressLock)
        {
            _progress = _progress with
            {
                State = "downloading",
                Runtime = runtime,
                DownloadedBytes = downloadedBytes,
                TotalBytes = totalBytes,
                Percent = percent,
                Message = message,
            };
        }
    }

    private void SetActiveProgress(string state, string runtime, string message)
    {
        lock (_progressLock)
        {
            _progress = _progress with
            {
                State = state,
                Runtime = runtime,
                Message = message,
                Error = null,
            };
        }
    }

    private void SetCompletedProgress(string runtime, string? version, string message)
    {
        lock (_progressLock)
        {
            _progress = _progress with
            {
                State = "completed",
                Runtime = runtime,
                Percent = 100,
                Message = message,
                Error = null,
                Version = version ?? _progress.Version,
                CompletedAt = DateTime.UtcNow,
            };
        }
    }

    private void SetFailedProgress(string runtime, string error, string? version)
    {
        lock (_progressLock)
        {
            _progress = _progress with
            {
                State = "failed",
                Runtime = runtime,
                Message = "容器运行时安装失败",
                Error = error,
                Version = version ?? _progress.Version,
                CompletedAt = DateTime.UtcNow,
            };
        }
    }

    private void SetProgress(string state, string runtime, string message)
    {
        lock (_progressLock)
        {
            _progress = _progress with
            {
                State = state,
                Runtime = runtime,
                Message = message,
                Error = null,
                CompletedAt = DateTime.UtcNow,
            };
        }
    }

    private string ResolveDockerDownloadUrl()
    {
        if (_host.IsWindows)
        {
            return NormalizeDockerArch(_host.Architecture) == "arm64"
                ? DockerWindowsInstallerArm64
                : DockerWindowsInstallerAmd64;
        }

        return DockerLinuxInstallScriptUrl;
    }

    private static string NormalizeDockerArch(string architecture) =>
        architecture.StartsWith("arm64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "amd64";

    private string? ResolveDockerEndpoint()
    {
        var env = Environment.GetEnvironmentVariable("DOCKER_HOST");
        if (!string.IsNullOrWhiteSpace(env))
        {
            return env;
        }

        return _host.IsWindows ? "npipe://./pipe/docker_engine" : "unix:///var/run/docker.sock";
    }

    private static bool IsActive(string state) =>
        state is "downloading" or "installing" or "configuring";

    private static string CleanOutput(string output) =>
        output.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();

    private static string? ExtractVersion(string output)
    {
        var match = VersionRegex().Match(CleanOutput(output));
        return match.Success ? match.Value : null;
    }

    private static string Truncate(string value, int maxLength)
    {
        var text = value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch
        {
            // 临时目录清理失败不影响安装结果
        }
    }

    [GeneratedRegex(@"\d+(?:\.\d+)+")]
    private static partial Regex VersionRegex();
}
