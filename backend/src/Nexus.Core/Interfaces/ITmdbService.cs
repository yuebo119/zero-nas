using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 影视刮削服务接口（TMDB）
/// API Key 存系统设置（tmdb.apiKey），可用环境变量 TMDB_API_KEY 覆盖
/// </summary>
public interface ITmdbService
{
    /// <summary>是否已配置 API Key</summary>
    Task<bool> IsConfiguredAsync(CancellationToken ct = default);

    /// <summary>保存 API Key（管理员）</summary>
    Task SetApiKeyAsync(string apiKey, CancellationToken ct = default);

    /// <summary>按关键词搜索影片/剧集</summary>
    Task<List<TmdbSearchResult>> SearchAsync(string query, CancellationToken ct = default);

    /// <summary>从文件名解析出候选标题与年份（纯解析，不联网）</summary>
    (string Title, int? Year) ParseFileName(string fileName);

    /// <summary>
    /// 把刮削结果写入媒体元数据（返回是否命中）。
    /// ownerId 非空时校验文件归属；null 表示管理员的全库操作。
    /// </summary>
    Task<bool> ApplyToFileAsync(
        string fileId, int tmdbId, string mediaKind, string? ownerId = null, CancellationToken ct = default);

    /// <summary>批量刮削缺失元数据的视频（返回成功刮削数）。ownerId 为 null 表示全库。</summary>
    Task<int> ScrapeMissingVideosAsync(int limit, string? ownerId = null, CancellationToken ct = default);
}

/// <summary>
/// TMDB 搜索结果
/// </summary>
public record TmdbSearchResult(
    int TmdbId,
    string Title,
    string? ReleaseDate,
    string? PosterPath,
    double VoteAverage,
    string MediaKind);
