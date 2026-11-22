namespace Nexus.Core.DTOs;

/// <summary>
/// 系统设置响应 DTO
/// 包含所有系统级别的配置
/// </summary>
public record SystemSettingsResponse(
    /// <summary>
    /// 站点设置
    /// </summary>
    SiteSettings Site,
    
    /// <summary>
    /// 注册设置
    /// </summary>
    RegistrationSettings Registration,
    
    /// <summary>
    /// 存储设置
    /// </summary>
    StorageSettings Storage,
    
    /// <summary>
    /// 安全设置
    /// </summary>
    SecuritySettings Security,
    
    /// <summary>
    /// 维护设置
    /// </summary>
    MaintenanceSettings Maintenance,
    
    /// <summary>
    /// 通知设置
    /// </summary>
    NotificationSettings Notification,
    
    /// <summary>
    /// 时区和时间设置
    /// </summary>
    TimeZoneSettings TimeZone
);

/// <summary>
/// 站点设置
/// </summary>
public record SiteSettings(
    /// <summary>
    /// 站点名称
    /// </summary>
    string Name,
    
    /// <summary>
    /// 站点描述
    /// </summary>
    string? Description,
    
    /// <summary>
    /// 站点 Logo URL
    /// </summary>
    string? Logo
);

/// <summary>
/// 注册设置
/// </summary>
public record RegistrationSettings(
    /// <summary>
    /// 是否允许注册
    /// </summary>
    bool AllowRegistration,
    
    /// <summary>
    /// 是否需要邮箱验证
    /// </summary>
    bool RequireEmailVerification
);

/// <summary>
/// 存储设置
/// </summary>
public record StorageSettings(
    /// <summary>
    /// 默认存储配额（字节）
    /// </summary>
    long DefaultQuota,
    
    /// <summary>
    /// 最大文件大小（字节）
    /// </summary>
    long MaxFileSize,
    
    /// <summary>
    /// 允许的文件类型列表
    /// </summary>
    string[] AllowedFileTypes
);

/// <summary>
/// 安全设置
/// </summary>
public record SecuritySettings(
    /// <summary>
    /// 最大登录尝试次数
    /// </summary>
    int MaxLoginAttempts,
    
    /// <summary>
    /// 锁定时长（分钟）
    /// </summary>
    int LockoutDurationMinutes,
    
    /// <summary>
    /// 会话超时时间（分钟）
    /// </summary>
    int SessionTimeoutMinutes
);

/// <summary>
/// 维护设置
/// </summary>
public record MaintenanceSettings(
    /// <summary>
    /// 是否处于维护模式
    /// </summary>
    bool IsEnabled,
    
    /// <summary>
    /// 维护消息
    /// </summary>
    string? Message
);

/// <summary>
/// 通知设置
/// </summary>
public record NotificationSettings(
    /// <summary>
    /// 是否启用 SMTP
    /// </summary>
    bool SmtpEnabled,
    
    /// <summary>
    /// SMTP 主机
    /// </summary>
    string? SmtpHost,
    
    /// <summary>
    /// SMTP 端口
    /// </summary>
    int SmtpPort,
    
    /// <summary>
    /// 发件人邮箱
    /// </summary>
    string? FromEmail,
    
    /// <summary>
    /// 发件人名称
    /// </summary>
    string? FromName
);

/// <summary>
/// 时区和时间设置
/// </summary>
public record TimeZoneSettings(
    /// <summary>
    /// IANA 时区标识符（如 Asia/Shanghai）
    /// </summary>
    string TimeZoneId,
    
    /// <summary>
    /// 时间格式：24h 或 12h
    /// </summary>
    string TimeFormat,
    
    /// <summary>
    /// 是否启用 NTP 时间同步
    /// </summary>
    bool NtpEnabled,
    
    /// <summary>
    /// NTP 服务器地址
    /// </summary>
    string NtpServer,
    
    /// <summary>
    /// 当前服务器时间（UTC）
    /// </summary>
    string ServerTimeUtc,
    
    /// <summary>
    /// 当前服务器本地时间（按时区转换）
    /// </summary>
    string ServerTimeLocal
);

/// <summary>
/// 更新系统设置请求
/// </summary>
public record UpdateSystemSettingsRequest(
    /// <summary>
    /// 站点设置
    /// </summary>
    UpdateSiteSettingsRequest? Site = null,
    
    /// <summary>
    /// 注册设置
    /// </summary>
    UpdateRegistrationSettingsRequest? Registration = null,
    
    /// <summary>
    /// 存储设置
    /// </summary>
    UpdateStorageSettingsRequest? Storage = null,
    
    /// <summary>
    /// 安全设置
    /// </summary>
    UpdateSecuritySettingsRequest? Security = null,
    
    /// <summary>
    /// 维护设置
    /// </summary>
    UpdateMaintenanceSettingsRequest? Maintenance = null,
    
    /// <summary>
    /// 通知设置
    /// </summary>
    UpdateNotificationSettingsRequest? Notification = null,
    
    /// <summary>
    /// 时区设置
    /// </summary>
    UpdateTimeZoneSettingsRequest? TimeZone = null
);

/// <summary>
/// 更新站点设置请求
/// </summary>
public record UpdateSiteSettingsRequest(
    string? Name = null,
    string? Description = null,
    string? Logo = null
);

/// <summary>
/// 更新注册设置请求
/// </summary>
public record UpdateRegistrationSettingsRequest(
    bool? AllowRegistration = null,
    bool? RequireEmailVerification = null
);

/// <summary>
/// 更新存储设置请求
/// </summary>
public record UpdateStorageSettingsRequest(
    long? DefaultQuota = null,
    long? MaxFileSize = null,
    string[]? AllowedFileTypes = null
);

/// <summary>
/// 更新安全设置请求
/// </summary>
public record UpdateSecuritySettingsRequest(
    int? MaxLoginAttempts = null,
    int? LockoutDurationMinutes = null,
    int? SessionTimeoutMinutes = null
);

/// <summary>
/// 更新维护设置请求
/// </summary>
public record UpdateMaintenanceSettingsRequest(
    bool? IsEnabled = null,
    string? Message = null
);

/// <summary>
/// 更新通知设置请求
/// </summary>
public record UpdateNotificationSettingsRequest(
    bool? SmtpEnabled = null,
    string? SmtpHost = null,
    int? SmtpPort = null,
    string? SmtpUsername = null,
    string? SmtpPassword = null,
    string? FromEmail = null,
    string? FromName = null
);

/// <summary>
/// 更新时区设置请求
/// </summary>
public record UpdateTimeZoneSettingsRequest(
    /// <summary>
    /// IANA 时区标识符
    /// </summary>
    string? TimeZoneId = null,
    
    /// <summary>
    /// 时间格式：24h 或 12h
    /// </summary>
    string? TimeFormat = null,
    
    /// <summary>
    /// 是否启用 NTP 时间同步
    /// </summary>
    bool? NtpEnabled = null,
    
    /// <summary>
    /// NTP 服务器地址
    /// </summary>
    string? NtpServer = null
);

/// <summary>
/// 用户偏好设置响应
/// </summary>
public record UserPreferencesResponse(
    /// <summary>
    /// 主题类型
    /// </summary>
    string Theme,
    
    /// <summary>
    /// 颜色模式
    /// </summary>
    string ColorMode,
    
    /// <summary>
    /// 语言
    /// </summary>
    string Language,
    
    /// <summary>
    /// 通知设置
    /// </summary>
    UserNotificationPreferences Notifications,
    
    /// <summary>
    /// 文件浏览设置
    /// </summary>
    FileViewPreferences FileView
);

/// <summary>
/// 用户通知偏好
/// </summary>
public record UserNotificationPreferences(
    /// <summary>
    /// 是否启用通知
    /// </summary>
    bool Enabled,
    
    /// <summary>
    /// 是否启用邮件通知
    /// </summary>
    bool EmailEnabled,
    
    /// <summary>
    /// 是否启用桌面通知
    /// </summary>
    bool DesktopEnabled
);

/// <summary>
/// 文件浏览偏好
/// </summary>
public record FileViewPreferences(
    /// <summary>
    /// 默认视图：list, grid
    /// </summary>
    string DefaultView,
    
    /// <summary>
    /// 默认排序字段
    /// </summary>
    string SortBy,
    
    /// <summary>
    /// 默认排序方向
    /// </summary>
    string SortOrder
);

/// <summary>
/// 更新用户偏好设置请求
/// </summary>
public record UpdateUserPreferencesRequest(
    /// <summary>
    /// 主题类型
    /// </summary>
    string? Theme = null,
    
    /// <summary>
    /// 颜色模式
    /// </summary>
    string? ColorMode = null,
    
    /// <summary>
    /// 语言
    /// </summary>
    string? Language = null,
    
    /// <summary>
    /// 是否启用通知
    /// </summary>
    bool? NotificationsEnabled = null,
    
    /// <summary>
    /// 是否启用邮件通知
    /// </summary>
    bool? EmailNotificationsEnabled = null,
    
    /// <summary>
    /// 是否启用桌面通知
    /// </summary>
    bool? DesktopNotificationsEnabled = null,
    
    /// <summary>
    /// 默认文件视图
    /// </summary>
    string? DefaultFileView = null,
    
    /// <summary>
    /// 默认排序字段
    /// </summary>
    string? DefaultSortBy = null,
    
    /// <summary>
    /// 默认排序方向
    /// </summary>
    string? DefaultSortOrder = null
);

#region 根目录配置 DTO

/// <summary>
/// 根目录配置响应
/// </summary>
public record RootDirectoryResponse(
    /// <summary>
    /// 根目录路径
    /// </summary>
    string? Path,
    
    /// <summary>
    /// 是否已配置
    /// </summary>
    bool IsConfigured
);

/// <summary>
/// 设置根目录请求
/// </summary>
public record SetRootDirectoryRequest(
    /// <summary>
    /// 根目录路径
    /// </summary>
    string Path
);

/// <summary>
/// 各模块目录配置响应（设置页「目录配置」面板）
/// </summary>
public record DirectorySettingsResponse(
    /// <summary>
    /// 存储管理根目录
    /// </summary>
    string? StorageRoot,
    /// <summary>
    /// 下载中心目录
    /// </summary>
    string? DownloadDirectory,
    /// <summary>
    /// 备份还原目录
    /// </summary>
    string? BackupDirectory,
    /// <summary>
    /// AI 模型目录
    /// </summary>
    string? AiModelsDirectory
);

/// <summary>
/// 更新各模块目录配置请求（null 字段保持原值）
/// </summary>
public record UpdateDirectorySettingsRequest(
    string? StorageRoot = null,
    string? DownloadDirectory = null,
    string? BackupDirectory = null,
    string? AiModelsDirectory = null
);

/// <summary>
/// 验证路径请求
/// </summary>
public record ValidatePathRequest(
    /// <summary>
    /// 要验证的路径
    /// </summary>
    string Path
);

/// <summary>
/// 验证路径响应
/// </summary>
public record ValidatePathResponse(
    /// <summary>
    /// 路径是否有效（存在）
    /// </summary>
    bool IsValid,
    
    /// <summary>
    /// 路径是否可访问（有读写权限）
    /// </summary>
    bool IsAccessible,
    
    /// <summary>
    /// 错误消息（如果验证失败）
    /// </summary>
    string? ErrorMessage
);

/// <summary>
/// 浏览目录请求
/// </summary>
public record BrowseDirectoryRequest(
    /// <summary>
    /// 要浏览的路径，为空则返回根目录列表（驱动器或根路径）
    /// </summary>
    string? Path = null
);

/// <summary>
/// 浏览目录响应
/// </summary>
public record BrowseDirectoryResponse(
    /// <summary>
    /// 当前路径
    /// </summary>
    string CurrentPath,
    
    /// <summary>
    /// 父目录路径（如果有）
    /// </summary>
    string? ParentPath,
    
    /// <summary>
    /// 子目录列表
    /// </summary>
    DirectoryItem[] Directories,
    
    /// <summary>
    /// 是否为根级别（驱动器列表或根目录）
    /// </summary>
    bool IsRoot
);

/// <summary>
/// 目录项
/// </summary>
public record DirectoryItem(
    /// <summary>
    /// 目录名称
    /// </summary>
    string Name,
    
    /// <summary>
    /// 完整路径
    /// </summary>
    string Path,
    
    /// <summary>
    /// 是否可访问
    /// </summary>
    bool IsAccessible
);

#endregion
