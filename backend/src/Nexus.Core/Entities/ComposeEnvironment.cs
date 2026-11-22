// Nexus.Core/Entities/ComposeEnvironment.cs
// Docker Compose 环境变量实体

using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// Docker Compose 环境变量实体
/// </summary>
[Table("ComposeEnvironments")]
[Index("IX_ComposeEnvironments_ProjectId", nameof(ProjectId))]
public partial class ComposeEnvironment
{
    /// <summary>
    /// 环境变量记录唯一标识（GUID）
    /// </summary>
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
    /// 变量值。当前按明文存储：值必须原样交给 docker compose 使用，
    /// 数据库文件权限是唯一保护边界（原注释写“加密存储”，与实现不符，已更正）。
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
    [NotMapped]
    public ComposeProject Project { get; set; } = null!;

    #endregion
}
