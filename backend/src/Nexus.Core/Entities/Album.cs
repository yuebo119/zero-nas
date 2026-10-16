using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 相册实体
/// </summary>
[SugarTable("Albums")]
[Table("Albums")]
[SugarIndex("IX_Albums_OwnerId", nameof(OwnerId), OrderByType.Asc)]
[Index("IX_Albums_OwnerId", nameof(OwnerId))]
public class Album
{
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    [SugarColumn(IsNullable = true)]
    public string? CoverPhotoId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Owner { get; set; } = null!;
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem? CoverPhoto { get; set; }
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<AlbumPhoto> Photos { get; set; } = new List<AlbumPhoto>();
}

/// <summary>
/// 相册照片关联实体（多对多）
/// </summary>
[SugarTable("AlbumPhotos")]
// PalORM 不支持复合主键（PALORM019，探针五实证），本实体不做 PalORM 映射，
// MediaRepository 经原生 SQL + [Projection] DTO 访问
[SugarIndex("IX_AlbumPhotos_PhotoId", nameof(PhotoId), OrderByType.Asc)]
public class AlbumPhoto
{
    [SugarColumn(IsPrimaryKey = true)]
    public string AlbumId { get; set; } = string.Empty;
    [SugarColumn(IsPrimaryKey = true)]
    public string PhotoId { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public Album Album { get; set; } = null!;
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem Photo { get; set; } = null!;
}
