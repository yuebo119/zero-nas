namespace Nexus.Core.Entities;

/// <summary>
/// 用户实体
/// </summary>
public class User
{
    /// <summary>
    /// 用户唯一标识
    /// </summary>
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
    public DateTime? LockoutEnd { get; set; }

    /// <summary>
    /// 最后登录时间
    /// </summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// 当前 Refresh Token
    /// </summary>
    public string? RefreshToken { get; set; }

    /// <summary>
    /// Refresh Token 过期时间
    /// </summary>
    public DateTime? RefreshTokenExpiresAt { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    public ICollection<FileItem> Files { get; set; } = new List<FileItem>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    /// <summary>
    /// 检查账号是否被锁定
    /// </summary>
    public bool IsLockedOut => LockoutEnd.HasValue && LockoutEnd.Value > DateTime.UtcNow;

    /// <summary>
    /// 获取锁定剩余时间（分钟）
    /// </summary>
    public int? LockoutRemainingMinutes => IsLockedOut 
        ? (int)Math.Ceiling((LockoutEnd!.Value - DateTime.UtcNow).TotalMinutes) 
        : null;
}

/// <summary>
/// 用户角色枚举
/// </summary>
public enum UserRole
{
    /// <summary>
    /// 管理员
    /// </summary>
    Admin = 0,

    /// <summary>
    /// 普通用户
    /// </summary>
    User = 1
}
