using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 分享链接实体
/// </summary>
[Table("ShareLinks")]
[Index("UK_ShareLinks_Token", nameof(Token), Unique = true)]
[Index("IX_ShareLinks_FileId", nameof(FileId))]
[Index("IX_ShareLinks_CreatedAt", nameof(CreatedAt))]
[Index("IX_ShareLinks_CreatedBy", nameof(CreatedBy))]
public partial class ShareLink
{
    /// <summary>
    /// 分享链接唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的文件 ID（批量分享时存储多个 ID，用逗号分隔）
    /// </summary>
    public string FileId { get; set; } = string.Empty;

    /// <summary>
    /// 分享 Token（用于 URL）
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// 访问密码（可选）
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// 过期时间（可选）
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// 最大下载次数（可选）
    /// </summary>
    public int? MaxDownloads { get; set; }

    /// <summary>
    /// 当前访问次数
    /// </summary>
    public int AccessCount { get; set; }

    /// <summary>
    /// 是否为批量分享（多文件打包为 ZIP）
    /// </summary>
    public bool IsBatch { get; set; }

    /// <summary>
    /// 创建者用户 ID
    /// </summary>
    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public FileItem? File { get; set; }

    /// <summary>
    /// 批量分享关联文件集合（第一范式关联表）
    /// </summary>
    [NotMapped]
    public ICollection<ShareLinkFile> ShareFiles { get; set; } = [];

    /// <summary>
    /// 获取所有关联文件 ID 列表（统一封装逗号分隔逻辑）
    /// </summary>
    [NotMapped]
    public string[] FileIds => IsBatch
        ? [.. FileId.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim())]
        : string.IsNullOrEmpty(FileId) ? [] : [FileId];
}

/// <summary>
/// 分享链接文件关联实体（第一范式，预留未启用）。
/// 本意是替代 ShareLink.FileId 的逗号分隔存储，但批量分享链路（创建/读取/打包下载）
/// 目前仍走逗号分隔且工作正常——FileId 均为 GUID，不存在分隔符碰撞，
/// 接线需改动约 5 处在线链路，收益仅规范化，按 YAGNI 暂不迁移。
/// 表由 DbInitializerPalorm 创建、删用户/删分享时随主子表清理，非死数据。
/// </summary>
[Table("ShareLinkFiles")]
public partial class ShareLinkFile
{
    /// <summary>
    /// 关联记录唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 分享链接 ID
    /// </summary>
    public string ShareLinkId { get; set; } = string.Empty;

    /// <summary>
    /// 文件 ID
    /// </summary>
    public string FileId { get; set; } = string.Empty;

    /// <summary>
    /// 排序序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 添加时间
    /// </summary>
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public ShareLink ShareLink { get; set; } = null!;

    [NotMapped]
    public FileItem File { get; set; } = null!;
}
