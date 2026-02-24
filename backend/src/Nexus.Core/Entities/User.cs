using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 用户实体
/// </summary>
[SugarTable("Users")]
[SugarIndex("UK_Users_Username", nameof(Username), OrderByType.Asc, true)]
[SugarIndex("UK_Users_Email", nameof(Email), OrderByType.Asc, true)]
[SugarIndex("IX_Users_RefreshToken", nameof(RefreshToken), OrderByType.Asc)]
public class User
{
    /// <summary>
    /// 用户唯一标识
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 用户名
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// 邮箱地址
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// 密码哈希值
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// 头像路径
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Avatar { get; set; }

    /// <summary>
    /// 用户角色
    /// </summary>
    public UserRole Role { get; set; } = UserRole.User;

    /// <summary>
    /// 存储配额（字节）
    /// </summary>
    public long StorageQuota { get; set; } = 10L * 1024 * 1024 * 1024; // 10GB

    /// <summary>
    /// 已使用存储空间（字节）
    /// </summary>
    public long StorageUsed { get; set; } = 0;

    /// <summary>
    /// 账号是否激活
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// 登录失败次数
    /// </summary>
    public int FailedLoginAttempts { get; set; } = 0;

    /// <summary>
    /// 账号锁定截止时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LockoutEnd { get; set; }

    /// <summary>
    /// 最后登录时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// 当前 Refresh Token
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? RefreshToken { get; set; }

    /// <summary>
    /// Refresh Token 过期时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? RefreshTokenExpiresAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 用户语言偏好，默认 zh-CN
    /// 支持的值：zh-CN（简体中文）、en（英文）
    /// </summary>
    public string PreferredLocale { get; set; } = "zh-CN";

    #region 导航属性

    /// <summary>
    /// 用户拥有的文件集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public ICollection<FileItem> Files { get; set; } = new List<FileItem>();

    /// <summary>
    /// 用户的审计日志集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    /// <summary>
    /// 用户的配额信息
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public UserQuota? Quota { get; set; }

    /// <summary>
    /// 用户被授予的文件夹权限集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public ICollection<FolderPermission> FolderPermissions { get; set; } = new List<FolderPermission>();

    /// <summary>
    /// 用户授予他人的文件夹权限集合
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public ICollection<FolderPermission> GrantedPermissions { get; set; } = new List<FolderPermission>();

    /// <summary>
    /// 用户的存储使用历史记录
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public ICollection<StorageUsageHistory> StorageUsageHistories { get; set; } = new List<StorageUsageHistory>();

    #endregion

    /// <summary>
    /// 检查账号是否被锁定
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public bool IsLockedOut => LockoutEnd.HasValue && LockoutEnd.Value > DateTime.UtcNow;

    /// <summary>
    /// 获取锁定剩余时间（分钟）
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    public int? LockoutRemainingMinutes => IsLockedOut 
        ? (int)Math.Ceiling((LockoutEnd!.Value - DateTime.UtcNow).TotalMinutes) 
        : null;
}

/// <summary>
/// 用户角色枚举
/// 定义系统中的四级角色层级
/// </summary>
public enum UserRole
{
    /// <summary>
    /// 管理员 - 拥有所有权限，无存储限制
    /// </summary>
    Admin = 0,

    /// <summary>
    /// 高级用户 - 拥有大部分功能权限，500GB 存储
    /// </summary>
    Power = 1,

    /// <summary>
    /// 普通用户 - 基本功能权限，100GB 存储
    /// </summary>
    User = 2,

    /// <summary>
    /// 访客 - 只读权限，1GB 存储
    /// </summary>
    Guest = 3
}
