using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 文件夹权限实体
/// 存储用户对特定文件夹的访问权限
/// </summary>
[SugarTable("FolderPermissions")]
[Table("FolderPermissions")]
[SugarIndex("UK_FolderPermissions_FolderId_UserId", nameof(FolderId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
[SugarIndex("IX_FolderPermissions_UserId", nameof(UserId), OrderByType.Asc)]
[Index("UK_FolderPermissions_FolderId_UserId", nameof(FolderId), nameof(UserId), Unique = true)]
[Index("IX_FolderPermissions_UserId", nameof(UserId))]
public partial class FolderPermission
{
    /// <summary>
    /// 权限记录唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 文件夹 ID
    /// </summary>
    public string FolderId { get; set; } = string.Empty;

    /// <summary>
    /// 被授权用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 授予的权限（位标志）
    /// </summary>
    [Converter(typeof(ResourcePermissionConverter))]
    public ResourcePermission Permission { get; set; }

    /// <summary>
    /// 授权者用户 ID
    /// </summary>
    public string GrantedBy { get; set; } = string.Empty;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #region 导航属性

    /// <summary>
    /// 关联的文件夹
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem Folder { get; set; } = null!;

    /// <summary>
    /// 被授权的用户
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User User { get; set; } = null!;

    /// <summary>
    /// 授权者
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Grantor { get; set; } = null!;

    #endregion
}
