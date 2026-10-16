using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 人物实体 - 存储 AI 识别的人物信息
/// </summary>
[SugarTable("Persons")]
[Table("Persons")]
[SugarIndex("IX_Persons_OwnerId", nameof(OwnerId), OrderByType.Asc)]
[Index("IX_Persons_OwnerId", nameof(OwnerId))]
public partial class Person
{
    /// <summary>
    /// 人物唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 人物名称（用户命名）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Name { get; set; }

    /// <summary>
    /// 所属用户 ID
    /// </summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>
    /// 封面照片 ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? CoverPhotoId { get; set; }

    /// <summary>
    /// 代表性人脸特征向量（JSON 数组）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? RepresentativeEmbedding { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User Owner { get; set; } = null!;
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<Face> Faces { get; set; } = new List<Face>();
}

/// <summary>
/// 人脸实体 - 存储检测到的人脸信息
/// </summary>
[SugarTable("Faces")]
[Table("Faces")]
[SugarIndex("IX_Faces_PersonId", nameof(PersonId), OrderByType.Asc)]
[SugarIndex("IX_Faces_PhotoId", nameof(PhotoId), OrderByType.Asc)]
[Index("IX_Faces_PersonId", nameof(PersonId))]
[Index("IX_Faces_PhotoId", nameof(PhotoId))]
public partial class Face
{
    /// <summary>
    /// 人脸唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的照片 ID
    /// </summary>
    public string PhotoId { get; set; } = string.Empty;

    /// <summary>
    /// 关联的人物 ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? PersonId { get; set; }

    /// <summary>
    /// 边界框 X 坐标
    /// </summary>
    public int X { get; set; }

    /// <summary>
    /// 边界框 Y 坐标
    /// </summary>
    public int Y { get; set; }

    /// <summary>
    /// 边界框宽度
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// 边界框高度
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// 检测置信度
    /// </summary>
    public float Confidence { get; set; }

    /// <summary>
    /// 人脸特征向量（JSON 数组）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Embedding { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem Photo { get; set; } = null!;
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public Person? Person { get; set; }
}

/// <summary>
/// 图像嵌入实体 - 存储图像的语义嵌入向量
/// </summary>
[SugarTable("ImageEmbeddings")]
[Table("ImageEmbeddings")]
[SugarIndex("UK_ImageEmbeddings_FileId", nameof(FileId), OrderByType.Asc, true)]
[Index("UK_ImageEmbeddings_FileId", nameof(FileId), Unique = true)]
public partial class ImageEmbedding
{
    /// <summary>
    /// 唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的文件 ID
    /// </summary>
    public string FileId { get; set; } = string.Empty;

    /// <summary>
    /// 嵌入向量（JSON 数组）
    /// </summary>
    public string Embedding { get; set; } = string.Empty;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public FileItem File { get; set; } = null!;
}
