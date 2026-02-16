namespace Nexus.Core.Entities;

/// <summary>
/// 相册实体
/// </summary>
public class Album
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string? CoverPhotoId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    public User Owner { get; set; } = null!;
    public FileItem? CoverPhoto { get; set; }
    public ICollection<AlbumPhoto> Photos { get; set; } = new List<AlbumPhoto>();
}

/// <summary>
/// 相册照片关联实体（多对多）
/// </summary>
public class AlbumPhoto
{
    public string AlbumId { get; set; } = string.Empty;
    public string PhotoId { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    public Album Album { get; set; } = null!;
    public FileItem Photo { get; set; } = null!;
}
