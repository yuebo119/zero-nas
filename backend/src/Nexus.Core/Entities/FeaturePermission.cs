using Nexus.Core.Converters;

namespace Nexus.Core.Entities;

/// <summary>
/// 功能权限枚举（位标志）
/// 使用位运算支持权限组合
/// </summary>
[Flags]
public enum FeaturePermission : long
{
    /// <summary>
    /// 无权限
    /// </summary>
    None = 0,

    #region 文件管理权限

    /// <summary>
    /// 文件读取权限
    /// </summary>
    FileRead = 1L << 0,

    /// <summary>
    /// 文件写入权限
    /// </summary>
    FileWrite = 1L << 1,

    /// <summary>
    /// 文件删除权限
    /// </summary>
    FileDelete = 1L << 2,

    /// <summary>
    /// 文件分享权限
    /// </summary>
    FileShare = 1L << 3,

    #endregion

    #region 分享管理权限

    /// <summary>
    /// 创建分享链接权限
    /// </summary>
    ShareCreate = 1L << 4,

    /// <summary>
    /// 管理分享链接权限
    /// </summary>
    ShareManage = 1L << 5,

    #endregion

    #region 下载中心权限

    /// <summary>
    /// 查看下载任务权限
    /// </summary>
    DownloadView = 1L << 6,

    /// <summary>
    /// 创建下载任务权限
    /// </summary>
    DownloadCreate = 1L << 7,

    /// <summary>
    /// 管理下载任务权限
    /// </summary>
    DownloadManage = 1L << 8,

    #endregion

    #region AI 相册权限

    /// <summary>
    /// 查看 AI 相册权限
    /// </summary>
    AIAlbumView = 1L << 9,

    /// <summary>
    /// 管理 AI 相册权限
    /// </summary>
    AIAlbumManage = 1L << 10,

    #endregion

    #region Docker 管理权限

    /// <summary>
    /// 查看 Docker 容器权限
    /// </summary>
    DockerView = 1L << 11,

    /// <summary>
    /// 管理 Docker 容器权限
    /// </summary>
    DockerManage = 1L << 12,

    #endregion

    #region 用户管理权限

    /// <summary>
    /// 查看用户列表权限
    /// </summary>
    UserView = 1L << 13,

    /// <summary>
    /// 创建用户权限
    /// </summary>
    UserCreate = 1L << 14,

    /// <summary>
    /// 编辑用户权限
    /// </summary>
    UserEdit = 1L << 15,

    /// <summary>
    /// 删除用户权限
    /// </summary>
    UserDelete = 1L << 16,

    #endregion

    #region 系统设置权限

    /// <summary>
    /// 查看系统设置权限
    /// </summary>
    SettingsView = 1L << 17,

    /// <summary>
    /// 编辑系统设置权限
    /// </summary>
    SettingsEdit = 1L << 18,

    #endregion

    #region 备份恢复权限

    /// <summary>
    /// 查看备份权限
    /// </summary>
    BackupView = 1L << 19,

    /// <summary>
    /// 创建备份权限
    /// </summary>
    BackupCreate = 1L << 20,

    /// <summary>
    /// 恢复备份权限
    /// </summary>
    BackupRestore = 1L << 21,

    #endregion

    #region 审计日志权限

    /// <summary>
    /// 查看审计日志权限
    /// </summary>
    AuditView = 1L << 22,

    /// <summary>
    /// 导出审计日志权限
    /// </summary>
    AuditExport = 1L << 23,

    #endregion

    #region 预定义角色权限组合

    /// <summary>
    /// 管理员权限 - 拥有所有权限
    /// </summary>
    AdminAll = ~None,

    /// <summary>
    /// 高级用户权限 - 文件管理、分享、下载中心、AI相册的完全访问权限
    /// </summary>
    PowerUser = FileRead | FileWrite | FileDelete | FileShare |
                ShareCreate | ShareManage |
                DownloadView | DownloadCreate | DownloadManage |
                AIAlbumView | AIAlbumManage,

    /// <summary>
    /// 普通用户权限 - 文件管理、分享、AI相册的基本访问权限
    /// </summary>
    StandardUser = FileRead | FileWrite | FileDelete | FileShare |
                   ShareCreate | AIAlbumView,

    /// <summary>
    /// 访客权限 - 文件只读和有限分享权限
    /// </summary>
    GuestUser = FileRead | ShareCreate

    #endregion
}

/// <summary>
/// FeaturePermission 的 PalORM 值转换器。
/// AdminAll = ~None 是 -1（未命名组合值），PalORM 生成的枚举解析走 Enum.Parse
/// 会拒绝未命名值；库中存量行（SqlSugar 写入）存的就是 -1，必须按整型强转。
/// 接口签名 IValueConverter{TModel, TProvider}：ToProvider 收模型值返库值。
/// </summary>
public class FeaturePermissionConverter : PalORM.IValueConverter<FeaturePermission, long>
{
    public long ToProvider(FeaturePermission value) => (long)value;

    public FeaturePermission FromProvider(long value) => (FeaturePermission)value;
}
