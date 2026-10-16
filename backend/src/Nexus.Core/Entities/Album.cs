using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 相册实体
/// </summary>
[Table("Albums")]
[Index("IX_Albums_OwnerId", nameof(OwnerId))]
public class Album
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string? CoverPhotoId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public User Owner { get; set; } = null!;
    [NotMapped]
    public FileItem? CoverPhoto { get; set; }
    [NotMapped]
    public ICollection<AlbumPhoto> Photos { get; set; } = new List<AlbumPhoto>();
}

/// <summary>
/// 相册照片关联实体（多对多）
/// </summary>
// PalORM 不支持复合主键（PALORM019，探针五实证），本实体不做 PalORM 映射，
// MediaRepository 经原生 SQL + [Projection] DTO 访问
public class AlbumPhoto
{
    public string AlbumId { get; set; } = string.Empty;
    public string PhotoId { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public Album Album { get; set; } = null!;
    [NotMapped]
    public FileItem Photo { get; set; } = null!;
}
