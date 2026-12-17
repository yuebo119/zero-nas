using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Tools;

/// <summary>
/// ffmpeg 检测与一键安装服务。
/// 后台流式下载官方推荐构建（Windows gyan.dev 最新 essentials / Linux BtbN 最新版），
/// 解压到暂存目录 → 运行 `ffmpeg -version` 校验 → 原子替换到选定安装目录。
/// 进度通过内存快照暴露，安装完成后 FfmpegLocator 自动解析到新二进制。
/// </summary>
public class FfmpegService : IFfmpegService
{
    private const long MaxSingleBinaryBytes = 350L * 1024 * 1024;
    private const int DownloadBufferSize = 81920;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<FfmpegService> _logger;
    private readonly string _projectDirectory;
    private readonly string _systemDirectory;
    private readonly Func<string, CancellationToken, Task<string?>> _versionProbe;
    private readonly object _gate = new();

    private FfmpegInstallProgressDto _progress = new(
        "idle", FfmpegInstallTargets.Project, 0, 0, 0, string.Empty, null, null, null, null, null);
    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private (string Path, long WriteTicks, string Version)? _versionCache;

    public FfmpegService(
        IHttpClientFactory httpClientFactory,
        ILogger<FfmpegService> logger,
        string? projectDirectory = null,
        string? systemDirectory = null,
        Func<string, CancellationToken, Task<string?>>? versionProbe = null)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _projectDirectory = projectDirectory ?? FfmpegLocator.ProjectFfmpegDirectory;
        _systemDirectory = systemDirectory ?? FfmpegLocator.SystemFfmpegDirectory;
        _versionProbe = versionProbe ?? ProbeVersionAsync;
    }

    private static bool IsWindows => OperatingSystem.IsWindows();
    private static bool IsLinux => OperatingSystem.IsLinux();

    public async Task<FfmpegStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        var resolved = FfmpegLocator.ResolveExecutable(_projectDirectory, _systemDirectory);
        string? version = null;
        if (resolved != null)
        {
            version = await GetCachedVersionAsync(resolved.Value.Path, ct);
        }

        var canAutoInstall = IsWindows || IsLinux;
        var platformNote = IsWindows
            ? "将从 gyan.dev（ffmpeg.org 官方推荐构建源）下载最新版 essentials 构建"
            : IsLinux
                ? "将从 BtbN FFmpeg-Builds 官方推荐构建源下载最新版"
                : "macOS 暂不支持自动安装，请使用 brew install ffmpeg 或手动配置 NEXUS_FFMPEG_PATH";

        return new FfmpegStatusDto(
            Available: resolved != null && !string.IsNullOrEmpty(version),
            ExecutablePath: resolved?.Path,
            Source: resolved?.Source,
            Version: version,
            ProjectInstallDirectory: _projectDirectory,
            SystemInstallDirectory: _systemDirectory,
            RecommendedTarget: FfmpegInstallTargets.Project,
            CanAutoInstall: canAutoInstall,
            PlatformNote: platformNote,
            Progress: GetProgress());
    }

    public Task<FfmpegInstallProgressDto> StartDownloadAsync(string? target, CancellationToken ct = default)
    {
        if (!IsWindows && !IsLinux)
        {
            throw new InvalidOperationException("当前操作系统不支持自动安装 ffmpeg，请手动安装并配置 NEXUS_FFMPEG_PATH");
        }

        var normalizedTarget = NormalizeTarget(target);
        var targetDirectory = normalizedTarget == FfmpegInstallTargets.System
            ? _systemDirectory
            : _projectDirectory;

        // 目标目录预检：尽早给出不可写/路径错误，而不是下载 100MB 后才失败
        try
        {
            Directory.CreateDirectory(targetDirectory);
            var probeFile = Path.Combine(targetDirectory, $".write-test-{Guid.NewGuid():N}");
            File.WriteAllBytes(probeFile, []);
            File.Delete(probeFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException($"安装目录不可写: {targetDirectory} ({ex.Message})", ex);
        }

        lock (_gate)
        {
            if (IsActive(_progress.State))
            {
                return Task.FromResult(_progress);
            }

            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _progress = new FfmpegInstallProgressDto(
                "downloading", normalizedTarget, 0, 0, 0, "准备下载 ffmpeg 最新版...", null, null, null,
                DateTime.UtcNow, null);

            var progressSnapshot = _progress;
            _runTask = Task.Run(() => RunInstallAsync(normalizedTarget, targetDirectory, token), CancellationToken.None);
            return Task.FromResult(progressSnapshot);
        }
    }

    public FfmpegInstallProgressDto GetProgress()
    {
        lock (_gate)
        {
            return _progress;
        }
    }

    public Task<FfmpegInstallProgressDto> CancelDownloadAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (IsActive(_progress.State))
            {
                try { _cts?.Cancel(); } catch (ObjectDisposedException) { /* 已结束 */ }
            }
            return Task.FromResult(_progress);
        }
    }

    private static bool IsActive(string state) => state is "downloading" or "extracting" or "verifying";

    private static string NormalizeTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target)) return FfmpegInstallTargets.Project;
        var normalized = target.Trim().ToLowerInvariant();
        if (normalized is not (FfmpegInstallTargets.Project or FfmpegInstallTargets.System))
        {
            throw new ArgumentException("安装位置只能是 project（项目默认目录）或 system（系统用户目录）");
        }
        return normalized;
    }

    private List<string> GetDownloadUrls()
    {
        var configured = Environment.GetEnvironmentVariable("NEXUS_FFMPEG_DOWNLOAD_URL");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return [configured.Trim()];
        }

        if (IsWindows)
        {
            return
            [
                // ffmpeg.org 官方下载页推荐的 Windows 最新版构建（gyan.dev release essentials）
                "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
                // 备用：BtbN FFmpeg-Builds（ffmpeg.org 同时列出）
                "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"
            ];
        }

        return
        [
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-linux64-gpl.tar.xz",
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-linuxarm64-gpl.tar.xz"
        ];
    }

    private async Task RunInstallAsync(string target, string targetDirectory, CancellationToken token)
    {
        var archiveExtension = IsWindows ? ".zip" : ".tar.xz";
        var archivePath = Path.Combine(Path.GetTempPath(), $"nexus-ffmpeg-{Guid.NewGuid():N}{archiveExtension}");
        string? stagingDirectory = null;

        try
        {
            var urls = GetDownloadUrls();
            string? lastError = null;
            var downloaded = false;

            foreach (var url in urls)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    Update(p => p with
                    {
                        State = "downloading",
                        DownloadedBytes = 0,
                        TotalBytes = 0,
                        Percent = 0,
                        Message = $"正在下载 ffmpeg 最新版... ({new Uri(url).Host})",
                        Error = null
                    });
                    await DownloadArchiveAsync(url, archivePath, token);
                    downloaded = true;
                    break;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    _logger.LogWarning(ex, "下载 ffmpeg 失败，尝试下一个源: {Url}", url);
                    TryDeleteFile(archivePath);
                }
            }

            if (!downloaded)
            {
                throw new InvalidOperationException($"所有下载源都失败: {lastError ?? "未知错误"}");
            }

            Update(p => p with
            {
                State = "extracting",
                Percent = 95,
                Message = "下载完成，正在解压...",
                Error = null
            });

            stagingDirectory = Path.Combine(targetDirectory, $".staging-{Guid.NewGuid():N}");
            Directory.CreateDirectory(stagingDirectory);

            var (stagedFfmpeg, stagedFfprobe) = await ExtractArchiveAsync(archivePath, stagingDirectory, token);
            EnsureExecutableMode(stagedFfmpeg);
            if (stagedFfprobe != null) EnsureExecutableMode(stagedFfprobe);

            Update(p => p with
            {
                State = "verifying",
                Percent = 98,
                Message = "正在安装并校验 ffmpeg 可执行文件...",
                Error = null
            });

            Directory.CreateDirectory(targetDirectory);
            var finalFfmpeg = Path.Combine(targetDirectory, FfmpegLocator.ExecutableFileName);
            var finalFfprobe = Path.Combine(targetDirectory, FfmpegLocator.ProbeFileName);
            var backupFfmpeg = finalFfmpeg + $".bak-{Guid.NewGuid():N}";
            var hadExisting = File.Exists(finalFfmpeg);
            string? version = null;

            // 不在暂存目录执行 exe：Windows 杀软/索引器对刚执行过的二进制扫描占用可达十几秒，
            // 会阻塞随后的 File.Move。先移入最终目录（旧文件先备份），再对最终路径执行 -version 校验；
            // 校验失败则回滚到旧版本。
            if (hadExisting)
            {
                await MoveFileWithRetryAsync(finalFfmpeg, backupFfmpeg, token);
            }

            try
            {
                await MoveFileWithRetryAsync(stagedFfmpeg, finalFfmpeg, token);
                EnsureExecutableMode(finalFfmpeg);
                if (stagedFfprobe != null)
                {
                    await MoveFileWithRetryAsync(stagedFfprobe, finalFfprobe, token);
                    EnsureExecutableMode(finalFfprobe);
                }

                version = await _versionProbe(finalFfmpeg, token);
                if (string.IsNullOrWhiteSpace(version))
                {
                    throw new InvalidOperationException("ffmpeg 可执行文件校验失败（无法运行 ffmpeg -version）");
                }
            }
            catch
            {
                // 回滚：移除校验失败的新文件，恢复旧版本（若原先已安装）
                TryDeleteFile(finalFfmpeg);
                if (hadExisting && File.Exists(backupFfmpeg))
                {
                    try
                    {
                        File.Move(backupFfmpeg, finalFfmpeg, overwrite: true);
                    }
                    catch (Exception rollbackEx)
                    {
                        _logger.LogWarning(rollbackEx, "回滚旧版 ffmpeg 失败: {BackupPath}", backupFfmpeg);
                    }
                }
                throw;
            }

            if (hadExisting)
            {
                TryDeleteFile(backupFfmpeg);
            }

            _logger.LogInformation("ffmpeg 安装完成: Target={Target}, Path={Path}, Version={Version}",
                target, finalFfmpeg, version);

            Update(p => p with
            {
                State = "completed",
                DownloadedBytes = p.TotalBytes > 0 ? p.TotalBytes : p.DownloadedBytes,
                Percent = 100,
                Message = "ffmpeg 安装完成并已校验可用",
                Error = null,
                InstalledPath = finalFfmpeg,
                Version = version,
                CompletedAt = DateTime.UtcNow
            });
        }
        catch (OperationCanceledException)
        {
            Update(p => p with
            {
                State = "cancelled",
                Message = "已取消 ffmpeg 下载",
                CompletedAt = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ffmpeg 下载安装失败");
            Update(p => p with
            {
                State = "failed",
                Message = "ffmpeg 安装失败",
                Error = ex.Message,
                CompletedAt = DateTime.UtcNow
            });
        }
        finally
        {
            TryDeleteFile(archivePath);
            if (stagingDirectory != null)
            {
                TryDeleteDirectory(stagingDirectory);
            }
        }
    }

    private async Task DownloadArchiveAsync(string url, string destinationPath, CancellationToken token)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("ffmpeg 下载地址必须是有效的 HTTPS 地址");
        }

        using var client = _httpClientFactory.CreateClient("FfmpegDownloader");
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"下载源返回 {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        var total = response.Content.Headers.ContentLength ?? 0;
        await using var source = await response.Content.ReadAsStreamAsync(token);
        await using var destination = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None,
            DownloadBufferSize, useAsync: true);

        var buffer = new byte[DownloadBufferSize];
        long downloaded = 0;
        long lastReportedBytes = -1;
        var lastReportTicks = 0L;
        var startTicks = Stopwatch.GetTimestamp();

        while (true)
        {
            var read = await source.ReadAsync(buffer, token);
            if (read == 0) break;
            await destination.WriteAsync(buffer.AsMemory(0, read), token);
            downloaded += read;

            // 约每 100ms 或每 1MB 更新一次进度，避免高频刷新
            var nowTicks = Stopwatch.GetTimestamp();
            if (lastReportedBytes < 0 || downloaded - lastReportedBytes >= 1024 * 1024
                || Stopwatch.GetElapsedTime(lastReportTicks, nowTicks).TotalMilliseconds >= 100)
            {
                lastReportedBytes = downloaded;
                lastReportTicks = nowTicks;
                var percent = total > 0 ? Math.Min(99, downloaded * 100.0 / total) : 0;
                var elapsed = Stopwatch.GetElapsedTime(startTicks).TotalSeconds;
                var speed = elapsed > 0.2 ? downloaded / elapsed : 0;
                Update(p => p with
                {
                    DownloadedBytes = downloaded,
                    TotalBytes = total,
                    Percent = percent,
                    Message = speed > 0
                        ? $"正在下载 ffmpeg 最新版... {speed / 1024 / 1024:F1} MB/s"
                        : "正在下载 ffmpeg 最新版..."
                });
            }
        }

        Update(p => p with
        {
            DownloadedBytes = downloaded,
            TotalBytes = total > 0 ? total : downloaded,
            Percent = total > 0 ? Math.Min(100, downloaded * 100.0 / total) : 100,
            Message = "下载完成"
        });
    }

    private static async Task<(string Ffmpeg, string? Ffprobe)> ExtractArchiveAsync(
        string archivePath, string stagingDirectory, CancellationToken token)
    {
        if (IsWindows)
        {
            return ExtractZipExecutables(archivePath, stagingDirectory);
        }
        return await ExtractUnixTarAsync(archivePath, stagingDirectory, token);
    }

    private static (string Ffmpeg, string? Ffprobe) ExtractZipExecutables(string archivePath, string stagingDirectory)
    {
        var ffmpegTarget = Path.Combine(stagingDirectory, "ffmpeg.exe");
        var ffprobeTarget = Path.Combine(stagingDirectory, "ffprobe.exe");
        var foundFfmpeg = false;
        var foundFfprobe = false;

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;

            // 只按文件名白名单抽取，不把压缩包内路径拼进文件系统（防 Zip Slip）
            var fileName = entry.Name.ToLowerInvariant();
            var normalizedFullName = entry.FullName.Replace('\\', '/');
            var inBin = normalizedFullName.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || normalizedFullName.StartsWith("bin/", StringComparison.OrdinalIgnoreCase);
            if (!inBin) continue;

            if (fileName == "ffmpeg.exe" && !foundFfmpeg)
            {
                if (entry.Length <= 0 || entry.Length > MaxSingleBinaryBytes)
                {
                    throw new InvalidOperationException($"ffmpeg 压缩包大小异常: {entry.Length} 字节");
                }
                using var input = entry.Open();
                using var output = new FileStream(ffmpegTarget, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                input.CopyTo(output);
                foundFfmpeg = true;
            }
            else if (fileName == "ffprobe.exe" && !foundFfprobe)
            {
                if (entry.Length <= 0 || entry.Length > MaxSingleBinaryBytes)
                {
                    throw new InvalidOperationException($"ffprobe 压缩包大小异常: {entry.Length} 字节");
                }
                using var input = entry.Open();
                using var output = new FileStream(ffprobeTarget, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                input.CopyTo(output);
                foundFfprobe = true;
            }
        }

        if (!foundFfmpeg)
        {
            throw new InvalidOperationException("ffmpeg 压缩包中未找到 bin/ffmpeg.exe");
        }

        return (ffmpegTarget, foundFfprobe ? ffprobeTarget : null);
    }

    private static async Task<(string Ffmpeg, string? Ffprobe)> ExtractUnixTarAsync(
        string archivePath, string stagingDirectory, CancellationToken token)
    {
        var psi = new ProcessStartInfo("tar")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-xJf");
        psi.ArgumentList.Add(archivePath);
        psi.ArgumentList.Add("-C");
        psi.ArgumentList.Add(stagingDirectory);

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
        {
            throw new InvalidOperationException("无法启动 tar 解压 ffmpeg 归档");
        }
        var stderrTask = process.StandardError.ReadToEndAsync(token);
        var stdoutTask = process.StandardOutput.ReadToEndAsync(token);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { /* 进程可能已退出 */ }
            if (token.IsCancellationRequested) throw;
            throw new InvalidOperationException("解压 ffmpeg 归档超时");
        }

        var stderr = await stderrTask;
        await stdoutTask;
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"解压 ffmpeg 归档失败: {stderr.Trim()}");
        }

        string? ffmpegPath = null;
        string? ffprobePath = null;
        foreach (var file in Directory.EnumerateFiles(stagingDirectory, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (name == "ffmpeg" && ffmpegPath == null) ffmpegPath = file;
            else if (name == "ffprobe" && ffprobePath == null) ffprobePath = file;
        }

        if (ffmpegPath == null)
        {
            throw new InvalidOperationException("ffmpeg 压缩包中未找到 ffmpeg 可执行文件");
        }

        return (ffmpegPath, ffprobePath);
    }

    private static void EnsureExecutableMode(string path)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
            File.SetUnixFileMode(path, mode);
        }
        catch (Exception)
        {
            // 低版本/受限文件系统忽略，后续模拟校验会给出真实结果
        }
    }

    private async Task<string?> GetCachedVersionAsync(string executablePath, CancellationToken ct)
    {
        try
        {
            var info = new FileInfo(executablePath);
            var ticks = info.Exists ? info.LastWriteTimeUtc.Ticks : 0;
            lock (_gate)
            {
                if (_versionCache is { } cached
                    && cached.Path == executablePath
                    && cached.WriteTicks == ticks)
                {
                    return cached.Version;
                }
            }

            var version = await _versionProbe(executablePath, ct);
            if (!string.IsNullOrWhiteSpace(version))
            {
                lock (_gate)
                {
                    _versionCache = (executablePath, ticks, version);
                }
            }
            return version;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(ex, "读取 ffmpeg 版本失败: {Path}", executablePath);
            return null;
        }
    }

    private static async Task<string?> ProbeVersionAsync(string executablePath, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo(executablePath)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-version");

            using var process = new Process { StartInfo = psi };
            if (!process.Start()) return null;
            var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = process.StandardError.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* 进程可能已退出 */ }
                if (ct.IsCancellationRequested) throw;
                return null;
            }

            var stdout = await stdoutTask;
            await stderrTask;
            if (process.ExitCode != 0) return null;

            var firstLine = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .FirstOrDefault();
            if (string.IsNullOrEmpty(firstLine)) return null;
            return firstLine.Length <= 160 ? firstLine : firstLine[..160];
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void Update(Func<FfmpegInstallProgressDto, FfmpegInstallProgressDto> mutate)
    {
        lock (_gate)
        {
            _progress = mutate(_progress);
        }
    }

    private static async Task MoveFileWithRetryAsync(string source, string destination, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is (IOException or UnauthorizedAccessException) && attempt < 30)
            {
                // 杀软/搜索索引可能短暂持有刚解压的可执行文件句柄
                await Task.Delay(300 * (attempt + 1), ct);
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
            catch
            {
                return;
            }
        }
    }

    private void TryDeleteDirectory(string path)
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is (IOException or UnauthorizedAccessException) && attempt < 5)
            {
                Thread.Sleep(150 * (attempt + 1));
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "清理 ffmpeg 临时目录失败: {Path}", path);
                return;
            }
        }
    }
}
