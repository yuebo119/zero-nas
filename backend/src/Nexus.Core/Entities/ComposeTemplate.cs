// Nexus.Core/Entities/ComposeTemplate.cs
// Docker Compose 模板实体

using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// Docker Compose 模板实体
/// </summary>
[SugarTable("ComposeTemplates")]
[Table("ComposeTemplates")]
[SugarIndex("IX_ComposeTemplates_Category", nameof(Category), OrderByType.Asc)]
[Index("IX_ComposeTemplates_Category", nameof(Category))]
public partial class ComposeTemplate
{
    /// <summary>
    /// 模板唯一标识（GUID）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 模板名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 模板描述
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 分类：database（数据库）、webserver（Web 服务器）、devtools（开发工具）、platform（应用平台）
    /// </summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// 图标标识
    /// </summary>
    public string Icon { get; set; } = string.Empty;

    /// <summary>
    /// 模板 Compose 文件内容（YAML，包含占位符）
    /// </summary>
    public string ComposeContent { get; set; } = string.Empty;

    /// <summary>
    /// 默认环境变量（JSON 格式）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? DefaultEnv { get; set; }

    /// <summary>
    /// 可配置参数定义（JSON 格式）
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Parameters { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
