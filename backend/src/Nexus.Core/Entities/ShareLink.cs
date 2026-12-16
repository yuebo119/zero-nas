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
    /// 获取所有关联文件 ID 列表（统一封装逗号分隔逻辑）
    /// </summary>
    [NotMapped]
    public string[] FileIds => IsBatch
        ? [.. FileId.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim())]
        : string.IsNullOrEmpty(FileId) ? [] : [FileId];
}
