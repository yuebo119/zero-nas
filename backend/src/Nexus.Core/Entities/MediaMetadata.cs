using PalORM;
using Nexus.Core.Converters;

namespace Nexus.Core.Entities;

/// <summary>
/// 媒体元数据实体
/// </summary>
[Table("MediaMetadata")]
[Index("UK_MediaMetadata_FileId", nameof(FileId), Unique = true)]
[Index("IX_MediaMetadata_Type_IsProcessed", nameof(Type), nameof(IsProcessed))]
[Index("IX_MediaMetadata_Type_TakenAt", nameof(Type), nameof(TakenAt))]
public partial class MediaMetadata
{
    /// <summary>
    /// 元数据唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的文件 ID
    /// </summary>
    public string FileId { get; set; } = string.Empty;

    /// <summary>
    /// 媒体类型
    /// </summary>
    [Converter(typeof(MediaTypeConverter))]
    public MediaType Type { get; set; }

    /// <summary>
    /// 宽度（像素）
    /// </summary>
    public int? Width { get; set; }

    /// <summary>
    /// 高度（像素）
    /// </summary>
    public int? Height { get; set; }

    /// <summary>
    /// 时长（秒，仅视频/音频）
    /// </summary>
    public int? Duration { get; set; }

    /// <summary>
    /// 拍摄时间
    /// </summary>
    public DateTime? TakenAt { get; set; }

    /// <summary>
    /// 拍摄位置（JSON: { lat, lng, name }）
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// 标签（JSON 数组）
    /// </summary>
    public string? Tags { get; set; }

    /// <summary>
    /// 人脸特征向量（JSON 数组）
    /// </summary>
    public string? Faces { get; set; }

    /// <summary>
    /// 是否已处理
    /// </summary>
    public bool IsProcessed { get; set; }

    /// <summary>TMDB 影片 ID（刮削结果）</summary>
    public int? TmdbId { get; set; }

    /// <summary>TMDB 媒体类型（movie/tv）</summary>
    public string? TmdbMediaType { get; set; }

    /// <summary>刮削标题</summary>
    public string? TmdbTitle { get; set; }

    /// <summary>刮削简介</summary>
    public string? TmdbOverview { get; set; }

    /// <summary>海报路径（TMDB 相对路径，需拼 image.tmdb.org 前缀）</summary>
    public string? TmdbPosterPath { get; set; }

    /// <summary>背景图路径（TMDB 相对路径）</summary>
    public string? TmdbBackdropPath { get; set; }

    /// <summary>上映日期（yyyy-MM-dd）</summary>
    public string? TmdbReleaseDate { get; set; }

    /// <summary>TMDB 评分</summary>
    public double? TmdbVoteAverage { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// OCR 识别出的图片文字（PP-OCRv6，空表示未识别或无文字）
    /// </summary>
    public string? OcrText { get; set; }

    // 导航属性
    [NotMapped]
    public FileItem File { get; set; } = null!;
}

/// <summary>
/// 媒体类型枚举
/// </summary>
public enum MediaType
{
    /// <summary>
    /// 照片
    /// </summary>
    Photo = 0,

    /// <summary>
    /// 视频
    /// </summary>
    Video = 1,

    /// <summary>
    /// 音频
    /// </summary>
    Audio = 2
}
