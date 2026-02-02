namespace Nexus.Shared.Constants;

/// <summary>
/// 系统常量定义
/// </summary>
public static class SystemConstants
{
    /// <summary>
    /// 默认存储配额 (10GB)
    /// </summary>
    public const long DefaultStorageQuota = 10L * 1024 * 1024 * 1024;

    /// <summary>
    /// 最大文件大小 (2GB)
    /// </summary>
    public const long MaxFileSize = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// 分片上传阈值 (10MB)
    /// </summary>
    public const long ChunkUploadThreshold = 10L * 1024 * 1024;

    /// <summary>
    /// 默认分片大小 (5MB)
    /// </summary>
    public const int DefaultChunkSize = 5 * 1024 * 1024;

    /// <summary>
    /// 登录失败锁定次数
    /// </summary>
    public const int MaxLoginAttempts = 5;

    /// <summary>
    /// 账号锁定时间（分钟）
    /// </summary>
    public const int AccountLockoutMinutes = 15;

    /// <summary>
    /// Access Token 过期时间（分钟）
    /// </summary>
    public const int AccessTokenExpirationMinutes = 60;

    /// <summary>
    /// Refresh Token 过期时间（天）
    /// </summary>
    public const int RefreshTokenExpirationDays = 7;

    /// <summary>
    /// 搜索响应时间限制（毫秒）
    /// </summary>
    public const int SearchResponseTimeoutMs = 500;

    /// <summary>
    /// 实时通知推送时间限制（毫秒）
    /// </summary>
    public const int NotificationPushTimeoutMs = 1000;
}
