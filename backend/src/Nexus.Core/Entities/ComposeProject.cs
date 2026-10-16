// Nexus.Core/Entities/ComposeProject.cs
// Docker Compose 项目实体

using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// Docker Compose 项目实体
/// </summary>
[SugarTable("ComposeProjects")]
[Table("ComposeProjects")]
[SugarIndex("IX_ComposeProjects_Name", nameof(Name), OrderByType.Asc)]
[SugarIndex("IX_ComposeProjects_Status", nameof(Status), OrderByType.Asc)]
[Index("IX_ComposeProjects_Name", nameof(Name))]
[Index("IX_ComposeProjects_Status", nameof(Status))]
public partial class ComposeProject
{
    /// <summary>
    /// 项目唯一标识（GUID）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 项目名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 项目描述
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Description { get; set; }

    /// <summary>
    /// Compose 文件内容（YAML）
    /// </summary>
    public string ComposeContent { get; set; } = string.Empty;

    /// <summary>
    /// 项目状态：running（运行中）、stopped（已停止）、partial（部分运行）、error（错误）
    /// </summary>
    public string Status { get; set; } = "stopped";

    /// <summary>
    /// 当前版本号
    /// </summary>
    public int CurrentVersion { get; set; } = 1;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 最后部署时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LastDeployedAt { get; set; }

    #region 导航属性

    /// <summary>
    /// 版本历史记录集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<ComposeVersion> Versions { get; set; } = new List<ComposeVersion>();

    /// <summary>
    /// 环境变量集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public ICollection<ComposeEnvironment> Environments { get; set; } = new List<ComposeEnvironment>();

    #endregion
}

/// <summary>
/// Compose 项目状态常量
/// </summary>
public static class ComposeProjectStatuses
{
    public const string Running = "running";
    public const string Stopped = "stopped";
    public const string Partial = "partial";
    public const string Error = "error";
}
