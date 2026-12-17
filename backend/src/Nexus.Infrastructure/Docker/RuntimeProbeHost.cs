using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// 容器运行时探测/安装需要调用的外部命令结果。
/// </summary>
internal sealed record RuntimeCommandResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Success => ExitCode == 0;

    public string CombinedOutput => string.Join('\n',
        new[] { StandardOutput, StandardError }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

/// <summary>
/// 探测与安装所需的操作系统/进程抽象，便于跨平台探测与单元测试替身。
/// </summary>
internal interface IRuntimeProbeHost
{
    bool IsWindows { get; }
    bool IsLinux { get; }
    bool IsMacOS { get; }
    string Architecture { get; }

    string? FindDockerExecutable();
    string? FindDockerDesktopExecutable();
    string? FindWslcExecutable();
    string? FindWslExecutable();
    bool HasUnixDockerSocket();

    Task<RuntimeCommandResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct = default);

    void StartDetached(string executable, IReadOnlyList<string> arguments);

    /// <summary>校验 Windows Authenticode 签名有效且签名者主题包含指定发布者名称。</summary>
    Task<bool> VerifyAuthenticodeAsync(string filePath, string expectedPublisher, CancellationToken ct = default);
}

/// <summary>
/// 基于 System.Diagnostics.Process 与 PATH/常见目录查找的真实宿主实现。
/// 所有命令均通过 ProcessStartInfo.ArgumentList 传参，避免 shell 拼接注入。
/// </summary>
internal sealed class SystemRuntimeProbeHost : IRuntimeProbeHost
{
    public bool IsWindows => OperatingSystem.IsWindows();
    public bool IsLinux => OperatingSystem.IsLinux();
    public bool IsMacOS => OperatingSystem.IsMacOS();

    public string Architecture => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    public string? FindDockerExecutable()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindOnPath("docker",
            IsWindows
                ? Path.Combine(programFiles, "Docker", "Docker", "resources", "bin", "docker.exe")
                : null,
            IsWindows
                ? Path.Combine(localAppData, "Programs", "DockerDesktop", "resources", "bin", "docker.exe")
                : null,
            "/usr/bin/docker",
            "/usr/local/bin/docker",
            "/opt/homebrew/bin/docker",
            "/snap/bin/docker");
    }

    public string? FindDockerDesktopExecutable()
    {
        if (!IsWindows) return null;
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindExisting(
            Path.Combine(programFiles, "Docker", "Docker", "Docker Desktop.exe"),
            Path.Combine(programFilesX86, "Docker", "Docker", "Docker Desktop.exe"),
            Path.Combine(localAppData, "Docker", "Docker Desktop.exe"),
            Path.Combine(localAppData, "Programs", "DockerDesktop", "Docker Desktop.exe"));
    }

    public string? FindWslcExecutable()
    {
        if (!IsWindows) return null;
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindOnPath("wslc",
            Path.Combine(programFiles, "WSL", "wslc.exe"),
            Path.Combine(localAppData, "Microsoft", "WindowsApps", "wslc.exe"));
    }

    public string? FindWslExecutable()
    {
        if (!IsWindows) return null;
        var systemRoot = Environment.GetEnvironmentVariable("SystemRoot")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return FindOnPath("wsl", Path.Combine(systemRoot, "System32", "wsl.exe"));
    }

    public bool HasUnixDockerSocket()
    {
        if (IsWindows) return false;
        return File.Exists("/var/run/docker.sock");
    }

    public async Task<RuntimeCommandResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
            {
                return new RuntimeCommandResult(-1, string.Empty, "无法启动进程");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeout);
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                if (ct.IsCancellationRequested)
                {
                    throw;
                }

                await TryAwaitOutputsAsync(stdoutTask, stderrTask);
                return new RuntimeCommandResult(-2, string.Empty, "命令执行超时");
            }

            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            return new RuntimeCommandResult(process.ExitCode, stdout, stderr);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return new RuntimeCommandResult(-1, string.Empty, ex.Message);
        }
    }

    public void StartDetached(string executable, IReadOnlyList<string> arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = true,
        };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        using var process = Process.Start(psi);
    }

    public async Task<bool> VerifyAuthenticodeAsync(
        string filePath,
        string expectedPublisher,
        CancellationToken ct = default)
    {
        if (!IsWindows) return false;

        var powershell = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell))
        {
            powershell = "powershell.exe";
        }

        const string script =
            "$sig = Get-AuthenticodeSignature -LiteralPath $env:NEXUS_RUNTIME_INSTALLER; " +
            "if ($sig.Status -ne 'Valid') { Write-Output ('STATUS=' + $sig.Status); exit 2 }; " +
            "Write-Output ('SUBJECT=' + $sig.SignerCertificate.Subject)";

        var psi = new ProcessStartInfo
        {
            FileName = powershell,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add(script);
        psi.Environment["NEXUS_RUNTIME_INSTALLER"] = filePath;

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start()) return false;

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                if (ct.IsCancellationRequested) throw;
                return false;
            }

            var stdout = await stdoutTask;
            await stderrTask;
            return process.ExitCode == 0
                && stdout.Contains(expectedPublisher, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    private static string? FindOnPath(string name, params string?[] extraCandidates)
    {
        var pathNames = OperatingSystem.IsWindows() && !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? new[] { name + ".exe", name }
            : new[] { name };

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var pathName in pathNames)
            {
                try
                {
                    var candidate = Path.Combine(directory.Trim('"'), pathName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
                {
                    // 忽略非法 PATH 条目
                }
            }
        }

        return FindExisting(extraCandidates);
    }

    private static string? FindExisting(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            try
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
            {
                // 忽略非法候选路径
            }
        }

        return null;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // 进程可能已退出或无权限，忽略
        }
    }

    private static async Task TryAwaitOutputsAsync(params Task<string>[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(1));
        }
        catch
        {
            // 超时输出读取不影响主结果
        }
    }
}
