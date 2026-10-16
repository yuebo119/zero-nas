using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 文件/文件夹实体
/// </summary>
[SugarTable("FileItems")]
[Table("FileItems")]
[SugarIndex("IX_FileItems_OwnerId_ParentId_IsDeleted", nameof(OwnerId), OrderByType.Asc, nameof(ParentId), OrderByType.Asc, nameof(IsDeleted), OrderByType.Asc)]
[SugarIndex("IX_FileItems_OwnerId_IsDeleted_UpdatedAt", nameof(OwnerId), OrderByType.Asc, nameof(IsDeleted), OrderByType.Asc, nameof(UpdatedAt), OrderByType.Desc)]
[SugarIndex("IX_FileItems_Path_OwnerId", nameof(Path), OrderByType.Asc, nameof(OwnerId), OrderByType.Asc)]
[SugarIndex("IX_FileItems_Name_ParentId_OwnerId", nameof(Name), OrderByType.Asc, nameof(ParentId), OrderByType.Asc, nameof(OwnerId), OrderByType.Asc)]
[SugarIndex("IX_FileItems_OwnerId_IsDirectory_Size", nameof(OwnerId), OrderByType.Asc, nameof(IsDirectory), OrderByType.Asc, nameof(Size), OrderByType.Desc)]
[SugarIndex("IX_FileItems_Hash", nameof(Hash), OrderByType.Asc)]
[SugarIndex("IX_FileItems_PhysicalPath", nameof(PhysicalPath), OrderByType.Asc)]
[SugarIndex("IX_FileItems_OwnerId_IsDeleted_DeletedAt", nameof(OwnerId), OrderByType.Asc, nameof(IsDeleted), OrderByType.Asc, nameof(DeletedAt), OrderByType.Desc)]
[Index("IX_FileItems_OwnerId_ParentId_IsDeleted", nameof(OwnerId), nameof(ParentId), nameof(IsDeleted))]
[Index("IX_FileItems_OwnerId_IsDeleted_UpdatedAt", nameof(OwnerId), nameof(IsDeleted), nameof(UpdatedAt))]
[Index("IX_FileItems_Path_OwnerId", nameof(Path), nameof(OwnerId))]
[Index("IX_FileItems_Name_ParentId_OwnerId", nameof(Name), nameof(ParentId), nameof(OwnerId))]
[Index("IX_FileItems_OwnerId_IsDirectory_Size", nameof(OwnerId), nameof(IsDirectory), nameof(Size))]
[Index("IX_FileItems_Hash", nameof(Hash))]
[Index("IX_FileItems_PhysicalPath", nameof(PhysicalPath))]
[Index("IX_FileItems_OwnerId_IsDeleted_DeletedAt", nameof(OwnerId), nameof(IsDeleted), nameof(DeletedAt))]
public partial class FileItem
{
    /// <summary>
    /// 文件唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 文件/文件夹名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 虚拟路径
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// 物理路径
    /// </summary>
    public string PhysicalPath { get; set; } = string.Empty;

    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    /// MIME 类型
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? MimeType { get; set; }

    /// <summary>
    /// 文件扩展名
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Extension { get; set; }

    /// <summary>
    /// 文件内容哈希值（SHA-256），用于重复文件检测
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 64)]
    public string? Hash { get; set; }

    /// <summary>
    /// 是否为目录
    /// </summary>
    public bool IsDirectory { get; set; }

    /// <summary>
    /// 父文件夹 ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? ParentId { get; set; }

    /// <summary>
    /// 所有者用户 ID
    /// </summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>
    /// 缩略图路径
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? ThumbnailPath { get; set; }

    /// <summary>
    /// 是否已删除（在回收站中）
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// 删除时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? DeletedAt { get; set; }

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
    /// 文件/文件夹所有者
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Owner { get; set; } = null!;

    /// <summary>
    /// 父文件夹
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem? Parent { get; set; }

    /// <summary>
    /// 子文件/文件夹集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<FileItem> Children { get; set; } = new List<FileItem>();

    /// <summary>
    /// 媒体元数据（仅媒体文件有）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public MediaMetadata? MediaMetadata { get; set; }

    /// <summary>
    /// 文件夹的权限设置集合（仅文件夹有）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<FolderPermission> FolderPermissions { get; set; } = new List<FolderPermission>();

    #endregion
}
