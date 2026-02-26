using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 分享链接实体
/// </summary>
[SugarTable("ShareLinks")]
[SugarIndex("UK_ShareLinks_Token", nameof(Token), OrderByType.Asc, true)]
[SugarIndex("IX_ShareLinks_FileId", nameof(FileId), OrderByType.Asc)]
[SugarIndex("IX_ShareLinks_CreatedAt", nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("IX_ShareLinks_CreatedBy", nameof(CreatedBy), OrderByType.Asc)]
public class ShareLink
{
    /// <summary>
    /// 分享链接唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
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
    [SugarColumn(IsNullable = true)]
    public string? Password { get; set; }

    /// <summary>
    /// 过期时间（可选）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// 最大下载次数（可选）
    /// </summary>
    [SugarColumn(IsNullable = true)]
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

    // 导航属性（单文件分享时有效）
    [SugarColumn(IsIgnore = true)]
    public FileItem? File { get; set; }
}
