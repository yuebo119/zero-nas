using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 角色实体
/// 定义系统中的角色及其默认权限和配额设置
/// PalORM 迁移过渡期：Sugar 特性与 PalORM 特性并存
/// </summary>
[SugarTable("Roles")]
[Table("Roles")]
public partial class Role
{
    /// <summary>
    /// 角色唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 角色名称（英文标识，如 Admin、Power、User、Guest）
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 角色显示名称（用于界面展示，如 管理员、高级用户）
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// 角色描述
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Description { get; set; }

    /// <summary>
    /// 角色的功能权限（位标志）
    /// </summary>
    [Converter(typeof(FeaturePermissionConverter))]
    public FeaturePermission Permissions { get; set; }

    /// <summary>
    /// 默认存储配额（字节）
    /// -1 表示无限存储
    /// </summary>
    public long DefaultStorageLimit { get; set; }

    /// <summary>
    /// 默认单文件大小限制（字节）
    /// -1 表示无限制
    /// </summary>
    public long DefaultSingleFileLimit { get; set; }

    /// <summary>
    /// 是否为系统内置角色
    /// 系统内置角色不可删除
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
