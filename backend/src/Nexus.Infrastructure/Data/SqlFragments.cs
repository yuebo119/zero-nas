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
}


