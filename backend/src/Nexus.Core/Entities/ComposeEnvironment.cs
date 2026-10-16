// Nexus.Core/Entities/ComposeEnvironment.cs
// Docker Compose 环境变量实体

using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// Docker Compose 环境变量实体
/// </summary>
[SugarTable("ComposeEnvironments")]
[Table("ComposeEnvironments")]
[SugarIndex("IX_ComposeEnvironments_ProjectId", nameof(ProjectId), OrderByType.Asc)]
[Index("IX_ComposeEnvironments_ProjectId", nameof(ProjectId))]
public partial class ComposeEnvironment
{
    /// <summary>
    /// 环境变量记录唯一标识（GUID）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 关联的项目 ID
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// 变量名（Key）
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// 变量值（敏感值加密存储）
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// 是否为敏感变量
    /// </summary>
    public bool IsSensitive { get; set; }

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
    /// 关联的 Compose 项目
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ComposeProject Project { get; set; } = null!;

    #endregion
}
