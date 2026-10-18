using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 文件/文件夹实体
/// </summary>
[Table("FileItems")]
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
    public string? MimeType { get; set; }

    /// <summary>
    /// 文件扩展名
    /// </summary>
    public string? Extension { get; set; }

    /// <summary>
    /// 文件内容哈希值（SHA-256），用于重复文件检测
    /// </summary>
    public string? Hash { get; set; }

    /// <summary>
    /// 是否为目录
    /// </summary>
    public bool IsDirectory { get; set; }

    /// <summary>
    /// 父文件夹 ID
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>
    /// 所有者用户 ID
    /// </summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>
    /// 缩略图路径
    /// </summary>
    public string? ThumbnailPath { get; set; }

    /// <summary>
    /// 是否已删除（在回收站中）
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// 删除时间
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 最后访问时间（下载/预览时更新；null 表示从未访问，冷热统计退化为创建时间）
    /// </summary>
    public DateTime? LastAccessAt { get; set; }

    #region 导航属性

    /// <summary>
    /// 文件/文件夹所有者
    /// </summary>
    [NotMapped]
    public User Owner { get; set; } = null!;

    /// <summary>
    /// 父文件夹
    /// </summary>
    [NotMapped]
    public FileItem? Parent { get; set; }

    /// <summary>
    /// 子文件/文件夹集合
    /// </summary>
    [NotMapped]
    public ICollection<FileItem> Children { get; set; } = [];

    /// <summary>
    /// 媒体元数据（仅媒体文件有）
    /// </summary>
    [NotMapped]
    public MediaMetadata? MediaMetadata { get; set; }

    /// <summary>
    /// 文件夹的权限设置集合（仅文件夹有）
    /// </summary>
    [NotMapped]
    public ICollection<FolderPermission> FolderPermissions { get; set; } = [];

    #endregion
}
