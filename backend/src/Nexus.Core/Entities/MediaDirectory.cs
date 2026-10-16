using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 媒体目录实体
/// 用于配置媒体文件扫描目录
/// </summary>
[SugarTable("MediaDirectories")]
[Table("MediaDirectories")]
[SugarIndex("IX_MediaDirectories_OwnerId", nameof(OwnerId), OrderByType.Asc)]
[Index("IX_MediaDirectories_OwnerId", nameof(OwnerId))]
public partial class MediaDirectory
{
    /// <summary>
    /// 目录唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 所有者用户 ID
    /// </summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>
    /// 目录名称（可选，用于显示）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Name { get; set; }

    /// <summary>
    /// 目录路径
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// 目录类型：photos, videos, all
    /// </summary>
    [Converter(typeof(MediaDirectoryTypeConverter))]
    public MediaDirectoryType Type { get; set; } = MediaDirectoryType.All;

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 最后扫描时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LastScannedAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Owner { get; set; } = null!;
}

/// <summary>
/// 媒体目录类型枚举
/// </summary>
public enum MediaDirectoryType
{
    /// <summary>
    /// 所有媒体类型
    /// </summary>
    All = 0,
    
    /// <summary>
    /// 仅照片
    /// </summary>
    Photos = 1,
    
    /// <summary>
    /// 仅视频
    /// </summary>
    Videos = 2
}

/// <summary>
/// 媒体目录类型字符串常量（用于 API 交互）
/// </summary>
public static class MediaDirectoryTypeStrings
{
    public const string Photos = "photos";
    public const string Videos = "videos";
    public const string All = "all";
    
    /// <summary>
    /// 将字符串转换为枚举
    /// </summary>
    public static MediaDirectoryType Parse(string? type)
    {
        return type?.ToLowerInvariant() switch
        {
            Photos => MediaDirectoryType.Photos,
            Videos => MediaDirectoryType.Videos,
            _ => MediaDirectoryType.All
        };
    }
    
    /// <summary>
    /// 将枚举转换为字符串
    /// </summary>
    public static string ToString(MediaDirectoryType type)
    {
        return type switch
        {
            MediaDirectoryType.Photos => Photos,
            MediaDirectoryType.Videos => Videos,
            _ => All
        };
    }
}
