namespace Nexus.Core.Entities;

/// <summary>
/// 资源权限枚举（位标志）
/// 用于文件/文件夹级别的权限控制
/// </summary>
[Flags]
public enum ResourcePermission
{
    /// <summary>
    /// 无权限
    /// </summary>
    None = 0,

    /// <summary>
    /// 读取权限 - 可以查看文件/文件夹内容
    /// </summary>
    Read = 1 << 0,

    /// <summary>
    /// 写入权限 - 可以修改文件/文件夹内容
    /// </summary>
    Write = 1 << 1,

    /// <summary>
    /// 删除权限 - 可以删除文件/文件夹
    /// </summary>
    Delete = 1 << 2,

    /// <summary>
    /// 分享权限 - 可以分享文件/文件夹给他人
    /// </summary>
    Share = 1 << 3,

    /// <summary>
    /// 管理权限 - 可以授予他人权限
    /// </summary>
    Admin = 1 << 4,

    #region 预定义权限组合

    /// <summary>
    /// 只读权限
    /// </summary>
    ReadOnly = Read,

    /// <summary>
    /// 读写权限
    /// </summary>
    ReadWrite = Read | Write,

    /// <summary>
    /// 完全权限（不含管理权限）
    /// </summary>
    Full = Read | Write | Delete | Share,

    /// <summary>
    /// 所有者权限 - 拥有所有权限，包括管理权限
    /// </summary>
    Owner = Read | Write | Delete | Share | Admin

    #endregion
}
