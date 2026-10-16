// Nexus.Core/Entities/ComposeVersion.cs
// Docker Compose 版本历史实体

using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// Docker Compose 版本历史实体
/// </summary>
[SugarTable("ComposeVersions")]
[Table("ComposeVersions")]
[SugarIndex("IX_ComposeVersions_ProjectId_VersionNumber", nameof(ProjectId), OrderByType.Asc, nameof(VersionNumber), OrderByType.Desc)]
[Index("IX_ComposeVersions_ProjectId_VersionNumber", nameof(ProjectId), nameof(VersionNumber))]
public partial class ComposeVersion
{
    /// <summary>
    /// 版本记录唯一标识（GUID）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的项目 ID
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// 版本号
    /// </summary>
    public int VersionNumber { get; set; }

    /// <summary>
    /// 该版本的 Compose 文件内容（YAML）
    /// </summary>
    public string ComposeContent { get; set; } = string.Empty;

    /// <summary>
    /// 该版本的环境变量快照（JSON 格式）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? EnvSnapshot { get; set; }

    /// <summary>
    /// 修改摘要
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? ChangeSummary { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    #region 导航属性

    /// <summary>
    /// 关联的 Compose 项目
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ComposeProject Project { get; set; } = null!;

    #endregion
}
