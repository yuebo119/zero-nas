using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Updates;

/// <summary>
/// GitHub Release 更新检测与升级包下载服务。
/// <para>
/// 检测：GET {ApiBaseUrl}/repos/{Repository}/releases?per_page=30，过滤草稿与（默认排除）预发布，
/// 按 SemVer 选最高版本并与当前程序集版本比对；结果缓存在内存，由后台服务定期刷新，
/// 手动检查可随时触发（并发请求单飞，共享同一次请求）。
/// </para>
/// <para>
/// 下载：优先选择发布附件中的升级包（zero-nas-upgrade-{version}.zip 或 zero-nas-{version}.zip），
/// 否则回退 GitHub 源码归档（zipball_url）。手动跟随重定向并校验主机白名单，流式写入
/// {UpdateDirectory}/{version}/，完成后计算 SHA-256（若有发布附件 digest 则比对）并校验 zip 可读性。
/// </para>
/// </summary>
public sealed class UpdateService : IUpdateService
{
    private const string ClientName = "UpdateCheck";
    private const int MaxReleaseResponseBytes = 4 * 1024 * 1024;
    private const int ErrorResponseBytes = 2048;
    private const int DownloadBufferSize = 81920;
    private const int MaxRedirects = 5;

    private static readonly string[] TrustedDownloadHosts =
    [
        "api.github.com",
        "github.com",
        "codeload.github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
        "raw.githubusercontent.com"
    ];

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly UpdateCheckOptions _options;
    private readonly ILogger<UpdateService> _logger;
    private readonly string _dataDirectory;
    private readonly string? _deploymentModeOverride;
    private readonly string? _operatingSystemOverride;
    private readonly string? _architectureOverride;
    private readonly object _gate = new();

    private UpdateReleaseDto? _latestRelease;
    private DateTime? _checkedAt;
    private string? _checkError;
    private bool _checking;
    private Task? _inflightCheck;
    private UpdateDownloadProgressDto _download = new(
        "idle", null, null, 0, 0, 0, string.Empty, null, null, null, false, null, null, null);
    private CancellationTokenSource? _downloadCts;

    public UpdateService(
        IHttpClientFactory httpClientFactory,
        IOptions<UpdateCheckOptions> options,
        ILogger<UpdateService> logger,
        string? dataDirectory = null,
        string? deploymentMode = null,
        string? operatingSystem = null,
        string? architecture = null)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
        _dataDirectory = dataDirectory ?? ResolveDataDirectory();
        _deploymentModeOverride = deploymentMode;
        _operatingSystemOverride = operatingSystem;
        _architectureOverride = architecture;
    }

    public Task<UpdateStatusDto> GetStatusAsync(CancellationToken ct = default)
        => Task.FromResult(BuildStatus());

    public async Task<UpdateStatusDto> CheckNowAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException("更新检查已禁用");
        }

        ct.ThrowIfCancellationRequested();
        Task inflight;
        lock (_gate)
        {
            if (_inflightCheck is null)
            {
                _checking = true;
                // Task.Run 确保赋值先于任务结束时的 finally 清空（同步完成的 await 路径曾在
                // 赋值前就把 _inflightCheck 清理掉，留下已完成的旧任务导致后续检查永远复用它）
                _inflightCheck = Task.Run(RunCheckCoreAsync);
            }
            inflight = _inflightCheck;
        }

        // 共享的检查任务不随单个调用方取消而中断（其余等待者仍可拿到结果）
        await inflight.WaitAsync(ct).ConfigureAwait(false);
        return BuildStatus();
    }

    public Task<UpdateDownloadProgressDto> StartDownloadAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException("更新检查已禁用");
        }

        ct.ThrowIfCancellationRequested();
        UpdateReleaseDto? release;
        lock (_gate)
        {
            if (IsActiveDownloadState(_download.State))
            {
                return Task.FromResult(_download);
            }
            release = _latestRelease;
        }

        if (release is null || !IsNewerVersion(release.Version, AppVersion.Current))
        {
            throw new InvalidOperationException("当前没有可下载的新版本");
        }

        if (string.IsNullOrWhiteSpace(release.PackageUrl)
            || !Uri.TryCreate(release.PackageUrl, UriKind.Absolute, out var packageUri)
            || !IsTrustedDownloadUri(packageUri))
        {
            throw new InvalidOperationException("当前发布未提供可用的升级包下载地址");
        }

        var env = GetEnvironment();
        var targetDir = Path.Combine(env.UpdateDirectory, release.Version);
        var fileName = SanitizeFileName(release.PackageName, $"zero-nas-{release.Version}.zip");

        lock (_gate)
        {
            if (IsActiveDownloadState(_download.State))
            {
                return Task.FromResult(_download);
            }

            _downloadCts?.Dispose();
            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;
            var initial = new UpdateDownloadProgressDto(
                "downloading",
                release.Version,
                fileName,
                0,
                release.PackageSize ?? 0,
                0,
                $"准备下载升级包 v{release.Version}...",
                null,
                null,
                null,
                false,
                null,
                DateTime.UtcNow,
                null);
            _download = initial;
            _ = Task.Run(
                () => RunDownloadAsync(release, packageUri, targetDir, fileName, token),
                CancellationToken.None);
            return Task.FromResult(initial);
        }
    }

    public UpdateDownloadProgressDto GetDownloadProgress()
    {
        lock (_gate)
        {
            return _download;
        }
    }

    public Task<UpdateDownloadProgressDto> CancelDownloadAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (IsActiveDownloadState(_download.State))
            {
                try
                {
                    _downloadCts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // 下载任务已结束
                }
            }
            return Task.FromResult(_download);
        }
    }

    public Task<UpdateUpgradeScriptDto> GetUpgradeScriptAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        UpdateReleaseDto? release;
        UpdateDownloadProgressDto download;
        lock (_gate)
        {
            release = _latestRelease;
            download = _download;
        }

        if (release is null || !IsNewerVersion(release.Version, AppVersion.Current))
        {
            throw new InvalidOperationException("当前没有可用的新版本");
        }

        var env = GetEnvironment();
        var (fileName, content) = UpdatePlanBuilder.BuildScript(env, release, download);
        return Task.FromResult(new UpdateUpgradeScriptDto(fileName, content, env.DeploymentMode, release.Version));
    }

    private UpdateStatusDto BuildStatus()
    {
        UpdateReleaseDto? latest;
        DateTime? checkedAt;
        string? error;
        bool checking;
        UpdateDownloadProgressDto download;
        lock (_gate)
        {
            latest = _latestRelease;
            checkedAt = _checkedAt;
            error = _checkError;
            checking = _checking;
            download = _download;
        }

        var current = AppVersion.Current;
        var updateAvailable = IsNewerVersion(latest?.Version, current);
        var env = GetEnvironment();
        IReadOnlyList<UpdateUpgradeStepDto> steps = latest is not null && updateAvailable
            ? UpdatePlanBuilder.BuildSteps(env, latest, download)
            : [];

        return new UpdateStatusDto(
            CurrentVersion: current,
            Enabled: _options.Enabled,
            UpdateAvailable: updateAvailable,
            Checking: checking,
            CheckedAt: checkedAt,
            Repository: _options.Repository,
            IncludePrereleases: _options.IncludePrereleases,
            CheckIntervalMinutes: Math.Max(1, _options.CheckIntervalMinutes),
            LatestRelease: latest,
            Error: error,
            Environment: env,
            UpgradeSteps: steps,
            Download: download);
    }

    private UpdateEnvironmentDto GetEnvironment()
        => UpdateEnvironmentDetector.Detect(
            _dataDirectory,
            _options.DownloadDirectory,
            _deploymentModeOverride,
            _operatingSystemOverride,
            _architectureOverride);

    private static string ResolveDataDirectory()
    {
        var configured = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH");
        return string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData")
            : configured;
    }

    private async Task RunCheckCoreAsync()
    {
        try
        {
            if (!IsValidRepository(_options.Repository))
            {
                SetError($"配置的 GitHub 仓库格式无效: {_options.Repository}");
                _logger.LogWarning("更新检查配置的仓库无效: {Repository}", _options.Repository);
                return;
            }

            var apiBase = _options.ApiBaseUrl.Trim().TrimEnd('/');
            if (!Uri.TryCreate(apiBase + "/", UriKind.Absolute, out var baseUri)
                || baseUri.Scheme is not ("https" or "http"))
            {
                SetError("配置的 GitHub API 地址无效");
                _logger.LogWarning("更新检查配置的 API 地址无效: {ApiBaseUrl}", _options.ApiBaseUrl);
                return;
            }

            var url = $"{apiBase}/repos/{_options.Repository}/releases?per_page=30";
            using var client = _httpClientFactory.CreateClient(ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
            var token = _options.GitHubToken;
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
            }

            var timeoutSeconds = Math.Clamp(_options.RequestTimeoutSeconds, 1, 300);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            using var response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var body = await ReadLimitedStringAsync(response.Content, ErrorResponseBytes, timeout.Token)
                    .ConfigureAwait(false);
                var detail = TryExtractGitHubMessage(body);
                var message = $"GitHub API 返回 HTTP {(int)response.StatusCode}"
                    + (detail is null ? string.Empty : $": {detail}");
                SetError(message);
                _logger.LogWarning("检查 GitHub 发布版本失败: Status={Status}, Detail={Detail}",
                    (int)response.StatusCode, detail);
                return;
            }

            var payload = await ReadLimitedStringAsync(response.Content, MaxReleaseResponseBytes, timeout.Token)
                .ConfigureAwait(false);
            var release = ParseLatestRelease(payload);
            lock (_gate)
            {
                _latestRelease = release;
                _checkError = null;
                _checkedAt = DateTime.UtcNow;
            }

            _logger.LogInformation(
                "更新检查完成: Current={CurrentVersion}, Latest={LatestVersion}, UpdateAvailable={UpdateAvailable}",
                AppVersion.Current, release?.Version, IsNewerVersion(release?.Version, AppVersion.Current));
        }
        catch (OperationCanceledException)
        {
            SetError("请求 GitHub 超时或被取消");
            _logger.LogWarning("检查 GitHub 发布版本超时");
        }
        catch (HttpRequestException ex)
        {
            SetError($"无法连接 GitHub: {ex.Message}");
            _logger.LogWarning(ex, "检查 GitHub 发布版本失败（网络错误）");
        }
        catch (InvalidDataException ex)
        {
            SetError("GitHub 响应体超过大小限制");
            _logger.LogWarning(ex, "GitHub 发布响应超过大小限制");
        }
        catch (JsonException ex)
        {
            SetError("GitHub 响应解析失败");
            _logger.LogWarning(ex, "解析 GitHub 发布响应失败");
        }
        catch (Exception ex)
        {
            SetError($"检查更新失败: {ex.Message}");
            _logger.LogError(ex, "检查更新发生未预期错误");
        }
        finally
        {
            lock (_gate)
            {
                _checking = false;
                _inflightCheck = null;
            }
        }
    }

    private void SetError(string message)
    {
        lock (_gate)
        {
            _checkError = message;
            _checkedAt = DateTime.UtcNow;
        }
    }

    private UpdateReleaseDto? ParseLatestRelease(string payload)
    {
        using var doc = JsonDocument.Parse(payload);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("GitHub releases 响应不是数组");
        }

        UpdateReleaseDto? best = null;
        SemanticVersion? bestVersion = null;

        foreach (var element in doc.RootElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object) continue;
            if (GetBool(element, "draft")) continue;

            var tagName = GetString(element, "tag_name");
            if (string.IsNullOrWhiteSpace(tagName)) continue;
            if (!SemanticVersion.TryParse(tagName, out var version)) continue;

            var prerelease = GetBool(element, "prerelease") || version.Prerelease is not null;
            if (!_options.IncludePrereleases && prerelease) continue;

            if (bestVersion is null || version.CompareTo(bestVersion.Value) > 0)
            {
                best = BuildReleaseDto(element, tagName, version, prerelease);
                bestVersion = version;
            }
        }

        return best;
    }

    private UpdateReleaseDto BuildReleaseDto(
        JsonElement element, string tagName, SemanticVersion version, bool prerelease)
    {
        var assets = new List<UpdateReleaseAssetDto>();
        if (element.TryGetProperty("assets", out var assetsElement)
            && assetsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsElement.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object) continue;
                var name = GetString(asset, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                assets.Add(new UpdateReleaseAssetDto(
                    name,
                    GetLong(asset, "size"),
                    GetString(asset, "browser_download_url"),
                    GetString(asset, "digest")));
            }
        }

        var versionText = version.ToString();
        var preferred = assets.FirstOrDefault(asset =>
            !string.IsNullOrWhiteSpace(asset.DownloadUrl)
            && (string.Equals(asset.Name, $"zero-nas-upgrade-{versionText}.zip", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset.Name, $"zero-nas-upgrade-{versionText}.tar.gz", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset.Name, $"zero-nas-{versionText}.zip", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset.Name, $"zero-nas-{versionText}.tar.gz", StringComparison.OrdinalIgnoreCase)));

        string? packageName;
        string? packageUrl;
        long? packageSize;
        string? packageDigest;
        string? packageSource;
        if (preferred is not null)
        {
            packageName = preferred.Name;
            packageUrl = preferred.DownloadUrl;
            packageSize = preferred.Size > 0 ? preferred.Size : null;
            packageDigest = preferred.Digest;
            packageSource = "asset";
        }
        else
        {
            var zipball = GetString(element, "zipball_url");
            var tarball = GetString(element, "tarball_url");
            var useZip = !string.IsNullOrWhiteSpace(zipball);
            packageName = useZip ? $"zero-nas-{versionText}.zip" : $"zero-nas-{versionText}.tar.gz";
            packageUrl = useZip ? zipball : tarball;
            packageSize = null;
            packageDigest = null;
            packageSource = "source-archive";
        }

        var htmlUrl = GetString(element, "html_url");
        if (string.IsNullOrWhiteSpace(htmlUrl))
        {
            htmlUrl = $"https://github.com/{_options.Repository}/releases/tag/{tagName}";
        }

        return new UpdateReleaseDto(
            Version: versionText,
            TagName: tagName,
            Name: GetString(element, "name") ?? tagName,
            Notes: GetString(element, "body"),
            PublishedAt: GetDateTime(element, "published_at") ?? GetDateTime(element, "created_at"),
            HtmlUrl: htmlUrl,
            Prerelease: prerelease,
            PackageName: packageName,
            PackageUrl: packageUrl,
            PackageSize: packageSize,
            PackageDigest: packageDigest,
            PackageSource: packageSource,
            Assets: assets);
    }

    private async Task RunDownloadAsync(
        UpdateReleaseDto release,
        Uri packageUri,
        string targetDir,
        string fileName,
        CancellationToken token)
    {
        var finalPath = Path.Combine(targetDir, fileName);
        var tempPath = finalPath + ".part";

        try
        {
            Directory.CreateDirectory(targetDir);
            var downloaded = await DownloadPackageAsync(packageUri, tempPath, release.Version, token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();

            var total = downloaded;
            UpdateDownload(p => p with
            {
                State = "verifying",
                DownloadedBytes = total,
                TotalBytes = total,
                Percent = 99,
                Message = "下载完成，正在校验升级包...",
                Error = null
            });

            var sha256 = await ComputeSha256Async(tempPath, token).ConfigureAwait(false);
            var verified = false;
            if (TryParseSha256Digest(release.PackageDigest, out var expected)
                && !string.Equals(sha256, expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("升级包 SHA-256 校验失败：下载内容与发布摘要不一致");
            }
            if (TryParseSha256Digest(release.PackageDigest, out _))
            {
                verified = true;
            }

            ValidateArchive(tempPath, fileName);
            token.ThrowIfCancellationRequested();

            if (File.Exists(finalPath))
            {
                File.Delete(finalPath);
            }
            File.Move(tempPath, finalPath);
            // 文件已落地后不再响应取消，避免“文件已生成但状态记为 cancelled”的中间态
            await WriteChecksumFileAsync(finalPath, sha256, CancellationToken.None).ConfigureAwait(false);

            var finalLength = new FileInfo(finalPath).Length;
            var message = verified
                ? "升级包下载完成并通过发布摘要校验"
                : "升级包下载完成，已计算 SHA-256（发布未提供可比对摘要）";
            UpdateDownload(p => p with
            {
                State = "completed",
                DownloadedBytes = finalLength,
                TotalBytes = finalLength,
                Percent = 100,
                Message = message,
                Error = null,
                SavedPath = finalPath,
                Sha256 = sha256,
                Verified = verified,
                ChecksumSource = verified ? "release-digest" : "computed",
                CompletedAt = DateTime.UtcNow
            });
            _logger.LogInformation(
                "升级包下载完成: Version={Version}, Path={Path}, Verified={Verified}",
                release.Version, finalPath, verified);
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempPath);
            UpdateDownload(p => p with
            {
                State = "cancelled",
                Message = "已取消升级包下载",
                CompletedAt = DateTime.UtcNow
            });
            _logger.LogInformation("升级包下载已取消: Version={Version}", release.Version);
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempPath);
            UpdateDownload(p => p with
            {
                State = "failed",
                Message = "升级包下载失败",
                Error = ex.Message,
                CompletedAt = DateTime.UtcNow
            });
            _logger.LogError(ex, "升级包下载失败: Version={Version}", release.Version);
        }
    }

    private async Task<long> DownloadPackageAsync(
        Uri packageUri,
        string destinationPath,
        string version,
        CancellationToken token)
    {
        using var client = _httpClientFactory.CreateClient(ClientName);
        var current = packageUri;
        HttpResponseMessage? response = null;
        try
        {
            for (var hop = 0; ; hop++)
            {
                if (!IsTrustedDownloadUri(current))
                {
                    throw new InvalidOperationException($"升级包下载地址不被信任: {current.Host}");
                }
                if (hop > MaxRedirects)
                {
                    throw new InvalidOperationException("升级包下载重定向次数过多");
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, current);
                request.Headers.Accept.ParseAdd("application/octet-stream");
                var tokenValue = _options.GitHubToken;
                if (!string.IsNullOrWhiteSpace(tokenValue) && IsApiHost(current))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenValue.Trim());
                }

                var candidate = await client
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                    .ConfigureAwait(false);
                if ((int)candidate.StatusCode is >= 300 and < 400
                    && candidate.Headers.Location is { } location)
                {
                    candidate.Dispose();
                    current = location.IsAbsoluteUri ? location : new Uri(current, location);
                    continue;
                }

                response = candidate;
                break;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"下载升级包失败: HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
            }

            var total = response.Content.Headers.ContentLength ?? 0;
            var maxBytes = Math.Max(0, _options.MaxDownloadBytes);
            if (maxBytes > 0 && total > maxBytes)
            {
                throw new InvalidOperationException($"升级包大小 {total} 字节超过上限 {maxBytes} 字节");
            }

            await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await using var destination = new FileStream(
                destinationPath, FileMode.Create, FileAccess.Write, FileShare.None,
                DownloadBufferSize, useAsync: true);

            var buffer = new byte[DownloadBufferSize];
            long downloaded = 0;
            long lastReportedBytes = -1;
            var lastReportTicks = 0L;
            var startTicks = Stopwatch.GetTimestamp();

            while (true)
            {
                var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
                if (read == 0) break;
                await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                downloaded += read;

                if (maxBytes > 0 && downloaded > maxBytes)
                {
                    throw new InvalidOperationException($"升级包大小超过上限 {maxBytes} 字节");
                }

                var nowTicks = Stopwatch.GetTimestamp();
                if (lastReportedBytes < 0
                    || downloaded - lastReportedBytes >= 1024 * 1024
                    || Stopwatch.GetElapsedTime(lastReportTicks, nowTicks).TotalMilliseconds >= 100)
                {
                    lastReportedBytes = downloaded;
                    lastReportTicks = nowTicks;
                    var percent = total > 0 ? Math.Min(98, downloaded * 100.0 / total) : 0;
                    var elapsed = Stopwatch.GetElapsedTime(startTicks).TotalSeconds;
                    var speed = elapsed > 0.2 ? downloaded / elapsed : 0;
                    UpdateDownload(p => p with
                    {
                        DownloadedBytes = downloaded,
                        TotalBytes = total,
                        Percent = percent,
                        Message = speed > 0
                            ? $"正在下载升级包 v{version}... {speed / 1024 / 1024:F1} MB/s"
                            : $"正在下载升级包 v{version}..."
                    });
                }
            }

            UpdateDownload(p => p with
            {
                DownloadedBytes = downloaded,
                TotalBytes = total > 0 ? total : downloaded
            });
            return downloaded;
        }
        finally
        {
            response?.Dispose();
        }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, DownloadBufferSize, useAsync: true);
        var buffer = new byte[DownloadBufferSize];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read == 0) break;
            hash.AppendData(buffer, 0, read);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static void ValidateArchive(string path, string fileName)
    {
        if (!fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            using var archive = ZipFile.OpenRead(path);
            if (archive.Entries.Count == 0)
            {
                throw new InvalidOperationException("升级包压缩文件为空");
            }
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidOperationException("升级包压缩文件损坏或格式无效", ex);
        }
    }

    private async Task WriteChecksumFileAsync(string packagePath, string sha256, CancellationToken token)
    {
        try
        {
            var checksumPath = packagePath + ".sha256";
            await File.WriteAllTextAsync(
                checksumPath,
                $"{sha256}  {Path.GetFileName(packagePath)}\n",
                token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug(ex, "写入升级包校验文件失败: {Path}", packagePath);
        }
    }

    private void UpdateDownload(Func<UpdateDownloadProgressDto, UpdateDownloadProgressDto> mutate)
    {
        lock (_gate)
        {
            _download = mutate(_download);
        }
    }

    private static bool IsActiveDownloadState(string state)
        => state is "downloading" or "verifying";

    private static bool IsNewerVersion(string? latest, string current)
        => SemanticVersion.TryParse(latest, out var latestVersion)
           && SemanticVersion.TryParse(current, out var currentVersion)
           && latestVersion.CompareTo(currentVersion) > 0;

    private static bool IsValidRepository(string repository)
    {
        if (string.IsNullOrWhiteSpace(repository)) return false;
        var parts = repository.Trim().Split('/');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return false;
        foreach (var part in parts)
        {
            foreach (var c in part)
            {
                if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')) return false;
            }
        }
        return parts[0] is not ("." or "..") && parts[1] is not ("." or "..");
    }

    private bool IsTrustedDownloadUri(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            var baseUriAllowed = Uri.TryCreate(_options.ApiBaseUrl.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var configuredBase)
                && string.Equals(configuredBase.Host, uri.Host, StringComparison.OrdinalIgnoreCase)
                && configuredBase.Scheme == Uri.UriSchemeHttp;
            if (uri.Scheme != Uri.UriSchemeHttp || (!baseUriAllowed && !uri.IsLoopback))
            {
                return false;
            }
        }
        return IsTrustedDownloadHost(uri.Host);
    }

    private bool IsTrustedDownloadHost(string host)
    {
        foreach (var trusted in TrustedDownloadHosts)
        {
            if (string.Equals(host, trusted, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return Uri.TryCreate(_options.ApiBaseUrl.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
               && string.Equals(host, baseUri.Host, StringComparison.OrdinalIgnoreCase);
    }

    private bool IsApiHost(Uri uri)
        => Uri.TryCreate(_options.ApiBaseUrl.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
           && string.Equals(uri.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase);

    private static string SanitizeFileName(string? candidate, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return fallback;
        }

        var name = Path.GetFileName(candidate.Trim());
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }
        return string.IsNullOrWhiteSpace(name) || name is "." or ".." ? fallback : name;
    }

    private static bool TryParseSha256Digest(string? digest, out string hex)
    {
        hex = string.Empty;
        if (string.IsNullOrWhiteSpace(digest))
        {
            return false;
        }

        var value = digest.Trim();
        const string prefix = "sha256:";
        if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            value = value[prefix.Length..];
        }
        if (value.Length != 64)
        {
            return false;
        }
        foreach (var c in value)
        {
            if (!Uri.IsHexDigit(c)) return false;
        }
        hex = value.ToLowerInvariant();
        return true;
    }

    private static string? TryExtractGitHubMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
            {
                var text = message.GetString();
                if (string.IsNullOrWhiteSpace(text)) return null;
                return text.Length > 200 ? text[..200] : text;
            }
        }
        catch (JsonException)
        {
            // 非 JSON 响应体忽略
        }
        return null;
    }

    private static async Task<string> ReadLimitedStringAsync(
        HttpContent content, int maxBytes, CancellationToken token)
    {
        await using var stream = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[Math.Min(maxBytes, DownloadBufferSize)];
        using var memory = new MemoryStream();
        while (true)
        {
            var read = await stream.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read == 0) break;
            if (memory.Length + read > maxBytes)
            {
                throw new InvalidDataException("响应体超过大小限制");
            }
            memory.Write(buffer, 0, read);
        }
        return Encoding.UTF8.GetString(memory.GetBuffer(), 0, (int)memory.Length);
    }

    private static string? GetString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long GetLong(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value)
           && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt64(out var parsed)
            ? parsed
            : 0;

    private static bool GetBool(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.True;

    private static DateTime? GetDateTime(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value)
           && value.ValueKind == JsonValueKind.String
           && DateTimeOffset.TryParse(
               value.GetString(),
               CultureInfo.InvariantCulture,
               DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
               out var parsed)
            ? parsed.UtcDateTime
            : null;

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
            catch (Exception)
            {
                return;
            }
        }
    }
}
