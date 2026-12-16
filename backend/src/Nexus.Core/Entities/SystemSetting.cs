using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 系统设置实体
/// 存储系统级别的配置项
/// </summary>
[Table("SystemSettings")]
[Index("UK_SystemSettings_Key", nameof(Key), Unique = true)]
[Index("IX_SystemSettings_Category", nameof(Category))]
public partial class SystemSetting
{
    /// <summary>
    /// 设置项唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 设置键名
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// 设置值（JSON 格式存储复杂类型）
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// 设置类型（用于反序列化）
    /// </summary>
    public string ValueType { get; set; } = "string";

    /// <summary>
    /// 设置描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 设置分组
    /// </summary>
    public string Category { get; set; } = "general";

    /// <summary>
    /// 是否为敏感数据
    /// </summary>
    public bool IsSensitive { get; set; } = false;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 用户偏好设置实体
/// 存储用户个人偏好配置
/// </summary>
[Table("UserPreferences")]
[Index("UK_UserPreferences_UserId", nameof(UserId), Unique = true)]
public partial class UserPreference
{
    /// <summary>
    /// 偏好设置唯一标识
    /// </summary>
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// 主题类型：spaceos, apple, minimal
    /// </summary>
    public string Theme { get; set; } = "spaceos";

    /// <summary>
    /// 颜色模式：light, dark, system
    /// </summary>
    public string ColorMode { get; set; } = "dark";

    /// <summary>
    /// 语言设置
    /// </summary>
    public string Language { get; set; } = "zh-CN";

    /// <summary>
    /// 是否启用通知
    /// </summary>
    public bool NotificationsEnabled { get; set; } = true;

    /// <summary>
    /// 是否启用邮件通知
    /// </summary>
    public bool EmailNotificationsEnabled { get; set; } = false;

    /// <summary>
    /// 是否启用桌面通知
    /// </summary>
    public bool DesktopNotificationsEnabled { get; set; } = true;

    /// <summary>
    /// 文件列表默认视图：list, grid
    /// </summary>
    public string DefaultFileView { get; set; } = "list";

    /// <summary>
    /// 文件列表默认排序字段
    /// </summary>
    public string DefaultSortBy { get; set; } = "name";

    /// <summary>
    /// 文件列表默认排序方向：asc, desc
    /// </summary>
    public string DefaultSortOrder { get; set; } = "asc";

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 导航属性
    [NotMapped]
    public User User { get; set; } = null!;
}

/// <summary>
/// 系统设置键名常量
/// </summary>
public static class SystemSettingKeys
{
    // 站点设置
    public const string SiteName = "site.name";
    public const string SiteDescription = "site.description";
    public const string SiteLogo = "site.logo";
    
    // 注册设置
    public const string AllowRegistration = "auth.allow_registration";
    public const string RequireEmailVerification = "auth.require_email_verification";
    
    // 存储设置
    public const string DefaultStorageQuota = "storage.default_quota";
    public const string MaxFileSize = "storage.max_file_size";
    public const string AllowedFileTypes = "storage.allowed_file_types";
    
    // 安全设置
    public const string MaxLoginAttempts = "security.max_login_attempts";
    public const string LockoutDuration = "security.lockout_duration";
    public const string SessionTimeout = "security.session_timeout";
    public const string LoginProtectionEnabled = "security.login_protection_enabled";
    public const string IpWhitelistEnabled = "security.ip_whitelist_enabled";
    public const string IpWhitelist = "security.ip_whitelist";
    public const string CaptchaEnabled = "security.captcha_enabled";
    public const string CaptchaThreshold = "security.captcha_threshold";
    
    // 维护设置
    public const string MaintenanceMode = "system.maintenance_mode";
    public const string MaintenanceMessage = "system.maintenance_message";
    
    // 通知设置
    public const string SmtpEnabled = "notification.smtp_enabled";
    public const string SmtpHost = "notification.smtp_host";
    public const string SmtpPort = "notification.smtp_port";
    public const string SmtpUsername = "notification.smtp_username";
    public const string SmtpPassword = "notification.smtp_password";
    public const string SmtpFromEmail = "notification.smtp_from_email";
    public const string SmtpFromName = "notification.smtp_from_name";
    
    // 时区和时间设置
    public const string TimeZone = "system.timezone";
    public const string TimeFormat = "system.time_format";
    public const string NtpEnabled = "system.ntp_enabled";
    public const string NtpServer = "system.ntp_server";
    
    // 文件管理设置
    public const string RootDirectory = "files.root_directory";

    // 各模块目录配置（设置页「目录配置」面板，原为前端 localStorage -only）
    public const string StorageRootDirectory = "storage.root_directory";
    public const string DownloadDirectory = "download.directory";
    public const string BackupDirectory = "backup.directory";
    public const string AiModelsDirectory = "ai.models_directory";

    // 计划任务（调度器页暂停/恢复与 cron 覆盖，重启后保持）
    public const string SchedulerDisabledJobs = "scheduler.disabled_jobs";
    public const string SchedulerCronOverrides = "scheduler.cron_overrides";

    // 回收站保留天数：0 或负数表示不自动清理（由用户手动清空）
    public const string RecycleBinRetentionDays = "recycle.retention_days";

    // AI 助手（OpenAI Chat Completions 兼容端点，BYOM：本地 Ollama/llama.cpp/vLLM 或远端服务）
    public const string AiAssistantEnabled = "ai.assistant.enabled";
    public const string AiAssistantBaseUrl = "ai.assistant.base_url";
    public const string AiAssistantModel = "ai.assistant.model";
    public const string AiAssistantApiKey = "ai.assistant.api_key";
}
