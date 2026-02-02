namespace Nexus.Core.Entities;

/// <summary>
/// 文件/文件夹实体
/// </summary>
public class FileItem
{
    /// <summary>
    /// 文件唯一标识
    /// </summary>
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

    // 导航属性
    public User Owner { get; set; } = null!;
    public FileItem? Parent { get; set; }
    public ICollection<FileItem> Children { get; set; } = new List<FileItem>();
    public MediaMetadata? MediaMetadata { get; set; }
}
