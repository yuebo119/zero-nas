namespace Nexus.Infrastructure.Data;

/// <summary>
/// 原始 SQL 的显式列清单片段。
/// </summary>
/// <remarks>
/// PalORM 按结果集序号映射实体，并由 ColumnOrderValidator 校验结果列序与实体
/// 属性声明序一致（不一致直接抛错，防止数据静默错位）。SELECT * 取的是表的
/// 物理列序，而存量库经 <see cref="DbInitializerPalorm.FillMissingColumnsAsync"/>
/// 的 ALTER TABLE 补列会把新列追加到表尾（如 FileItems.Hash 就在表尾而非实体
/// 声明序的第 8 位），序号映射随即失配。凡以 QueryAsync&lt;FileItem&gt; 映射的
/// 原始 SQL，必须用这里的显式列清单，顺序与 Nexus.Core.Entities.FileItem 的
/// 属性声明序严格一致；给实体增删属性时同步更新。
/// </remarks>
internal static class SqlFragments
{
    /// <summary>
    /// FileItem 属性声明序（与 Nexus.Core.Entities.FileItem 一一对应，改实体先改这里）
    /// </summary>
    private static readonly string[] FileItemColumnNames =
    [
        "Id", "Name", "Path", "PhysicalPath", "Size", "MimeType", "Extension", "Hash",
        "IsDirectory", "ParentId", "OwnerId", "ThumbnailPath", "IsDeleted", "DeletedAt",
        "CreatedAt", "UpdatedAt", "LastAccessAt"
    ];

    /// <summary>
    /// 按实体声明序生成带表别名的 FileItem 列清单。
    /// 别名必须显式传入：与 MediaMetadata 等表 JOIN 时 Id/FileId 等列名会歧义。
    /// </summary>
    internal static string FileItemColumns(string alias)
    {
        var columns = new string[FileItemColumnNames.Length];
        for (var i = 0; i < FileItemColumnNames.Length; i++)
        {
            columns[i] = $"{alias}.{FileItemColumnNames[i]}";
        }
        return string.Join(", ", columns);
    }

    /// <summary>
    /// FileItem 裸列名清单（同实体声明序），用于 WITH RECURSIVE 的 CTE 列名声明：
    /// CTE 列名若由 SELECT f.Id 推导，在不同 PRAGMA 下可能带限定前缀，
    /// 递归项引用 d.Id 会报 no such column；显式声明列名可消歧。
    /// </summary>
    internal static string FileItemCteColumnNames() => string.Join(", ", FileItemColumnNames);

    /// <summary>
    /// MediaMetadata 列清单（同实体声明序）。
    /// 存量库的 TMDB 字段经 ALTER 追加在表尾，SELECT m.* 的结果集序号与实体声明序不符，
    /// PalORM 会拒绝映射（result column 11 is 'CreatedAt' but entity expects 'TmdbId'）
    /// </summary>
    private static readonly string[] MediaMetadataColumnNames =
    [
        "Id", "FileId", "Type", "Width", "Height", "Duration", "TakenAt", "Location",
        "Tags", "Faces", "IsProcessed",
        "TmdbId", "TmdbMediaType", "TmdbTitle", "TmdbOverview", "TmdbPosterPath",
        "TmdbBackdropPath", "TmdbReleaseDate", "TmdbVoteAverage",
        "CreatedAt", "OcrText"
    ];

    /// <summary>
    /// 按实体声明序生成带表别名的 MediaMetadata 列清单
    /// </summary>
    internal static string MediaMetadataColumns(string alias)
    {
        var columns = new string[MediaMetadataColumnNames.Length];
        for (var i = 0; i < MediaMetadataColumnNames.Length; i++)
        {
            columns[i] = $"{alias}.{MediaMetadataColumnNames[i]}";
        }
        return string.Join(", ", columns);
    }

    /// <summary>
    /// Face 属性声明序（与 Nexus.Core.Entities.Face 一一对应，改实体先改这里）
    /// </summary>
    private static readonly string[] FaceColumnNames =
    [
        "Id", "PhotoId", "PersonId", "X", "Y", "Width", "Height", "Confidence",
        "Embedding", "CreatedAt"
    ];

    /// <summary>
    /// 按实体声明序生成带表别名的 Face 列清单
    /// </summary>
    internal static string FaceColumns(string alias)
    {
        var columns = new string[FaceColumnNames.Length];
        for (var i = 0; i < FaceColumnNames.Length; i++)
        {
            columns[i] = $"{alias}.{FaceColumnNames[i]}";
        }
        return string.Join(", ", columns);
    }

    /// <summary>
    /// Person 属性声明序（与 Nexus.Core.Entities.Person 一一对应，改实体先改这里）
    /// </summary>
    private static readonly string[] PersonColumnNames =
    [
        "Id", "Name", "OwnerId", "CoverPhotoId", "RepresentativeEmbedding",
        "CreatedAt", "UpdatedAt"
    ];

    /// <summary>
    /// 按实体声明序生成带表别名的 Person 列清单
    /// </summary>
    internal static string PersonColumns(string alias)
    {
        var columns = new string[PersonColumnNames.Length];
        for (var i = 0; i < PersonColumnNames.Length; i++)
        {
            columns[i] = $"{alias}.{PersonColumnNames[i]}";
        }
        return string.Join(", ", columns);
    }
}


