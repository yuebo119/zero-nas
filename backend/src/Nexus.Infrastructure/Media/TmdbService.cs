using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Media;

/// <summary>
/// 影视刮削服务（TMDB API v3）
/// 海报/背景图返回 TMDB 相对路径，前端拼 https://image.tmdb.org/t/p/w500 前缀
/// </summary>
public partial class TmdbService : ITmdbService
{
    private const string ApiKeySettingKey = "tmdb.apiKey";
    private const string BaseAddress = "https://api.themoviedb.org/3/";

    // 文件名中需要剔除的介质/编码/发布组标记（含 S01E01 剧集标记）
    private static readonly Regex NoiseTokens = new(
        @"\b(1080p|720p|480p|2160p|4k|web-?dl|web-?rip|blu-?ray|bluray|bd-?rip|dvd-?rip|hdtv|x264|x265|h\.?264|h\.?265|hevc|10bit|hdr|hdr10\+?|dts|ac3|aac|atmos|remux|proper|repack|internal|multi|dual[\s-]?audio|s\d{1,2}e\d{1,2})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex YearPattern = new(@"\b(19|20)\d{2}\b", RegexOptions.Compiled);

    private readonly ISettingsService _settingsService;
    private readonly IMediaRepository _mediaRepository;
    private readonly ILogger<TmdbService> _logger;
    private readonly HttpClient _httpClient;

    public TmdbService(
        ISettingsService settingsService,
        IMediaRepository mediaRepository,
        ILogger<TmdbService> logger,
        HttpClient? httpClient = null)
    {
        _settingsService = settingsService;
        _mediaRepository = mediaRepository;
        _logger = logger;
        _httpClient = httpClient ?? new HttpClient();
        _httpClient.BaseAddress ??= new Uri(BaseAddress);
        if (_httpClient.Timeout == System.Threading.Timeout.InfiniteTimeSpan)
        {
            _httpClient.Timeout = TimeSpan.FromSeconds(15);
        }
    }

    public async Task<bool> IsConfiguredAsync(CancellationToken ct = default)
        => !string.IsNullOrWhiteSpace(await GetApiKeyAsync(ct));

    public async Task SetApiKeyAsync(string apiKey, CancellationToken ct = default)
    {
        await _settingsService.SetSettingAsync(ApiKeySettingKey, apiKey.Trim());
        _logger.LogInformation("TMDB API Key 已更新");
    }

    private async Task<string?> GetApiKeyAsync(CancellationToken ct = default)
    {
        var fromSettings = await _settingsService.GetSettingAsync(ApiKeySettingKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(fromSettings)) return fromSettings;

        var fromEnv = Environment.GetEnvironmentVariable("TMDB_API_KEY");
        return string.IsNullOrWhiteSpace(fromEnv) ? null : fromEnv;
    }

    public (string Title, int? Year) ParseFileName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName) ?? fileName;

        // 点分隔发布名先转空格（My.Movie.2020.1080p → My Movie 2020 1080p）
        name = name.Replace('.', ' ').Replace('_', ' ');

        int? year = null;
        var yearMatch = YearPattern.Match(name);
        if (yearMatch.Success && int.TryParse(yearMatch.Value, out var parsedYear))
        {
            year = parsedYear;
        }

        name = NoiseTokens.Replace(name, " ");
        // 去掉发布组括号与残留符号
        name = Regex.Replace(name, @"[\[\]\(\)\{\}]", " ");
        name = Regex.Replace(name, @"\s+", " ").Trim();

        // 年份及其后的内容视为噪音：在清洗后的字符串里重新定位年份并截断
        // （不能直接用原字符串的下标，清洗会改变位置）
        if (year.HasValue)
        {
            var yearInCleaned = YearPattern.Match(name);
            if (yearInCleaned.Success)
            {
                var titlePart = name[..yearInCleaned.Index].Trim();
                if (!string.IsNullOrWhiteSpace(titlePart))
                {
                    name = titlePart;
                }
            }
        }

        return (name, year);
    }

    public async Task<List<TmdbSearchResult>> SearchAsync(string query, CancellationToken ct = default)
    {
        var apiKey = await GetApiKeyAsync(ct);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("TMDB API Key 未配置");
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var results = new List<TmdbSearchResult>();

        foreach (var kind in new[] { "movie", "tv" })
        {
            TmdbSearchResponse? response;
            try
            {
                response = await _httpClient.GetFromJsonAsync<TmdbSearchResponse>(
                    $"search/{kind}?api_key={Uri.EscapeDataString(apiKey)}&query={Uri.EscapeDataString(query)}&language=zh-CN",
                    ct);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "TMDB 搜索请求失败: Kind={Kind}, Query={Query}", kind, query);
                continue;
            }

            if (response?.Results == null) continue;

            results.AddRange(response.Results
                .Where(r => r.Id > 0)
                .Select(r => new TmdbSearchResult(
                    r.Id,
                    r.Title ?? r.Name ?? string.Empty,
                    r.ReleaseDate ?? r.FirstAirDate,
                    r.PosterPath,
                    r.VoteAverage,
                    kind)));
        }

        return results
            .OrderByDescending(r => r.VoteAverage)
            .Take(20)
            .ToList();
    }

    public async Task<bool> ApplyToFileAsync(
        string fileId, int tmdbId, string mediaKind, string? ownerId = null, CancellationToken ct = default)
    {
        // mediaKind 会被拼进请求 URI：不白名单化就能指向任意主机（绝对 URI 覆盖
        // HttpClient.BaseAddress），把 api_key 一起发给攻击者服务器。
        if (mediaKind is not ("movie" or "tv"))
        {
            throw new ArgumentException("无效的媒体类型（仅支持 movie/tv）", nameof(mediaKind));
        }

        var apiKey = await GetApiKeyAsync(ct);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("TMDB API Key 未配置");
        }

        TmdbDetailResponse? detail;
        try
        {
            detail = await _httpClient.GetFromJsonAsync<TmdbDetailResponse>(
                $"{mediaKind}/{tmdbId}?api_key={Uri.EscapeDataString(apiKey)}&language=zh-CN",
                ct);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "TMDB 详情请求失败: {Kind}/{Id}", mediaKind, tmdbId);
            return false;
        }

        if (detail == null) return false;

        // 归属校验：非管理员只能写自己的文件元数据。查不到与“不是自己的”都返回 null，
        // 端点据此返回统一的失败，避免用 fileId 探测他人文件是否存在。
        var metadata = ownerId == null
            ? await _mediaRepository.GetByFileIdAsync(fileId, ct)
            : await _mediaRepository.GetByFileIdAndOwnerAsync(fileId, ownerId, ct);
        if (metadata == null)
        {
            _logger.LogWarning("媒体元数据不存在: {FileId}", fileId);
            return false;
        }

        metadata.TmdbId = detail.Id;
        metadata.TmdbMediaType = mediaKind;
        metadata.TmdbTitle = detail.Title ?? detail.Name;
        metadata.TmdbOverview = detail.Overview;
        metadata.TmdbPosterPath = detail.PosterPath;
        metadata.TmdbBackdropPath = detail.BackdropPath;
        metadata.TmdbReleaseDate = detail.ReleaseDate ?? detail.FirstAirDate;
        metadata.TmdbVoteAverage = detail.VoteAverage;

        await _mediaRepository.UpdateAsync(metadata, ct);

        _logger.LogInformation("刮削完成: FileId={FileId}, TmdbId={TmdbId}", fileId, tmdbId);
        return true;
    }

    public async Task<int> ScrapeMissingVideosAsync(int limit, string? ownerId = null, CancellationToken ct = default)
    {
        var apiKey = await GetApiKeyAsync(ct);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("TMDB API Key 未配置");
        }

        // 视频且未刮削的元数据（分页扫描，命中即停）
        var scraped = 0;
        var page = 1;

        while (scraped < limit)
        {
            var (items, total) = await _mediaRepository.GetVideosAsync(ownerId, page, 100);
            var videoList = items.ToList();
            if (videoList.Count == 0) break;

            foreach (var metadata in videoList)
            {
                if (scraped >= limit) break;
                if (metadata.TmdbId != null || metadata.File == null) continue;

                var (title, _) = ParseFileName(metadata.File.Name);
                if (string.IsNullOrWhiteSpace(title)) continue;

                var candidates = await SearchAsync(title, ct);
                var best = candidates.FirstOrDefault();
                if (best == null) continue;

                if (await ApplyToFileAsync(metadata.FileId, best.TmdbId, best.MediaKind, ownerId, ct))
                {
                    scraped++;
                }
            }

            if (page * 100 >= total) break;
            page++;
        }

        _logger.LogInformation("批量刮削完成，共 {Count} 个", scraped);
        return scraped;
    }
}

/// <summary>
/// TMDB 搜索响应
/// </summary>
public partial class TmdbService
{
    private sealed class TmdbSearchResponse
    {
        [JsonPropertyName("results")]
        public List<TmdbSearchItem>? Results { get; set; }
    }

    private sealed class TmdbSearchItem
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }

        [JsonPropertyName("first_air_date")]
        public string? FirstAirDate { get; set; }

        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }

        [JsonPropertyName("vote_average")]
        public double VoteAverage { get; set; }
    }

    private sealed class TmdbDetailResponse
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("overview")]
        public string? Overview { get; set; }

        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }

        [JsonPropertyName("backdrop_path")]
        public string? BackdropPath { get; set; }

        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }

        [JsonPropertyName("first_air_date")]
        public string? FirstAirDate { get; set; }

        [JsonPropertyName("vote_average")]
        public double VoteAverage { get; set; }
    }
}
