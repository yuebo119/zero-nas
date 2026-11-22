/**
 * 系统设置相关类型定义
 */

/**
 * 站点设置
 */
export interface SiteSettings {
  /** 站点名称 */
  name: string;
  /** 站点描述 */
  description?: string;
  /** 站点 Logo URL */
  logo?: string;
}

/**
 * 注册设置
 */
export interface RegistrationSettings {
  /** 是否允许注册 */
  allowRegistration: boolean;
  /** 是否需要邮箱验证 */
  requireEmailVerification: boolean;
}

/**
 * 存储设置
 */
export interface StorageSettingsConfig {
  /** 默认存储配额（字节） */
  defaultQuota: number;
  /** 最大文件大小（字节） */
  maxFileSize: number;
  /** 允许的文件类型列表 */
  allowedFileTypes: string[];
}

/**
 * 安全设置
 */
export interface SecuritySettings {
  /** 最大登录尝试次数 */
  maxLoginAttempts: number;
  /** 锁定时长（分钟） */
  lockoutDurationMinutes: number;
  /** 会话超时时间（分钟） */
  sessionTimeoutMinutes: number;
}

/**
 * 维护设置
 */
export interface MaintenanceSettings {
  /** 是否处于维护模式 */
  isEnabled: boolean;
  /** 维护消息 */
  message?: string;
}

/**
 * 通知设置
 */
export interface NotificationSettingsConfig {
  /** 是否启用 SMTP */
  smtpEnabled: boolean;
  /** SMTP 主机 */
  smtpHost?: string;
  /** SMTP 端口 */
  smtpPort: number;
  /** 发件人邮箱 */
  fromEmail?: string;
  /** 发件人名称 */
  fromName?: string;
}

/**
 * 时区和时间设置
 */
export interface TimeZoneSettings {
  /** IANA 时区标识符（如 Asia/Shanghai） */
  timeZoneId: string;
  /** 时间格式：24h 或 12h */
  timeFormat: string;
  /** 是否启用 NTP 时间同步 */
  ntpEnabled: boolean;
  /** NTP 服务器地址 */
  ntpServer: string;
  /** 当前服务器时间（UTC） */
  serverTimeUtc: string;
  /** 当前服务器本地时间（按时区转换） */
  serverTimeLocal: string;
}

/**
 * 系统设置响应
 */
export interface SystemSettingsResponse {
  /** 站点设置 */
  site: SiteSettings;
  /** 注册设置 */
  registration: RegistrationSettings;
  /** 存储设置 */
  storage: StorageSettingsConfig;
  /** 安全设置 */
  security: SecuritySettings;
  /** 维护设置 */
  maintenance: MaintenanceSettings;
  /** 通知设置 */
  notification: NotificationSettingsConfig;
  /** 时区和时间设置 */
  timeZone: TimeZoneSettings;
}

/**
 * 更新站点设置请求
 */
export interface UpdateSiteSettingsRequest {
  name?: string;
  description?: string;
  logo?: string;
}

/**
 * 更新注册设置请求
 */
export interface UpdateRegistrationSettingsRequest {
  allowRegistration?: boolean;
  requireEmailVerification?: boolean;
}

/**
 * 更新存储设置请求
 */
export interface UpdateStorageSettingsRequest {
  defaultQuota?: number;
  maxFileSize?: number;
  allowedFileTypes?: string[];
}

/**
 * 更新安全设置请求
 */
export interface UpdateSecuritySettingsRequest {
  maxLoginAttempts?: number;
  lockoutDurationMinutes?: number;
  sessionTimeoutMinutes?: number;
}

/**
 * 更新维护设置请求
 */
export interface UpdateMaintenanceSettingsRequest {
  isEnabled?: boolean;
  message?: string;
}

/**
 * 更新通知设置请求
 */
export interface UpdateNotificationSettingsRequest {
  smtpEnabled?: boolean;
  smtpHost?: string;
  smtpPort?: number;
  smtpUsername?: string;
  smtpPassword?: string;
  fromEmail?: string;
  fromName?: string;
}

/**
 * 更新时区设置请求
 */
export interface UpdateTimeZoneSettingsRequest {
  timeZoneId?: string;
  timeFormat?: string;
  ntpEnabled?: boolean;
  ntpServer?: string;
}

/**
 * 更新系统设置请求
 */
export interface UpdateSystemSettingsRequest {
  site?: UpdateSiteSettingsRequest;
  registration?: UpdateRegistrationSettingsRequest;
  storage?: UpdateStorageSettingsRequest;
  security?: UpdateSecuritySettingsRequest;
  maintenance?: UpdateMaintenanceSettingsRequest;
  notification?: UpdateNotificationSettingsRequest;
  timeZone?: UpdateTimeZoneSettingsRequest;
}

/**
 * 用户通知偏好
 */
export interface UserNotificationPreferences {
  /** 是否启用通知 */
  enabled: boolean;
  /** 是否启用邮件通知 */
  emailEnabled: boolean;
  /** 是否启用桌面通知 */
  desktopEnabled: boolean;
}

/**
 * 文件浏览偏好
 */
export interface FileViewPreferences {
  /** 默认视图：list, grid */
  defaultView: "list" | "grid";
  /** 默认排序字段 */
  sortBy: string;
  /** 默认排序方向 */
  sortOrder: "asc" | "desc";
}

/**
 * 用户偏好设置响应
 */
export interface UserPreferencesResponse {
  /** 主题类型 */
  theme: "spaceos" | "apple" | "minimal";
  /** 颜色模式 */
  colorMode: "light" | "dark" | "system";
  /** 语言 */
  language: string;
  /** 通知设置 */
  notifications: UserNotificationPreferences;
  /** 文件浏览设置 */
  fileView: FileViewPreferences;
}

/**
 * 更新用户偏好设置请求
 */
export interface UpdateUserPreferencesRequest {
  theme?: "spaceos" | "apple" | "minimal";
  colorMode?: "light" | "dark" | "system";
  language?: string;
  notificationsEnabled?: boolean;
  emailNotificationsEnabled?: boolean;
  desktopNotificationsEnabled?: boolean;
  defaultFileView?: "list" | "grid";
  defaultSortBy?: string;
  defaultSortOrder?: "asc" | "desc";
}

/**
 * 公开站点设置响应
 */
export interface PublicSiteSettingsResponse {
  name: string;
  description?: string;
  logo?: string;
  allowRegistration: boolean;
}

/**
 * 维护状态响应
 */
export interface MaintenanceStatusResponse {
  isEnabled: boolean;
  message?: string;
}


/**
 * 根目录配置响应
 */
export interface RootDirectoryResponse {
  /** 根目录路径 */
  path: string | null;
  /** 是否已配置 */
  isConfigured: boolean;
}

/**
 * 设置根目录请求
 */
export interface SetRootDirectoryRequest {
  /** 根目录路径 */
  path: string;
}

/**
 * 各模块目录配置响应
 */
export interface DirectorySettingsResponse {
  /** 存储管理根目录 */
  storageRoot: string | null;
  /** 下载中心目录 */
  downloadDirectory: string | null;
  /** 备份还原目录 */
  backupDirectory: string | null;
  /** AI 模型目录 */
  aiModelsDirectory: string | null;
}

/**
 * 更新各模块目录配置请求（null 字段保持原值）
 */
export interface UpdateDirectorySettingsRequest {
  storageRoot?: string | null;
  downloadDirectory?: string | null;
  backupDirectory?: string | null;
  aiModelsDirectory?: string | null;
}

/**
 * 验证路径请求
 */
export interface ValidatePathRequest {
  /** 要验证的路径 */
  path: string;
}

/**
 * 验证路径响应
 */
export interface ValidatePathResponse {
  /** 路径是否有效（存在） */
  isValid: boolean;
  /** 路径是否可访问（有读写权限） */
  isAccessible: boolean;
  /** 错误消息（如果验证失败） */
  errorMessage: string | null;
}

/**
 * 浏览目录请求
 */
export interface BrowseDirectoryRequest {
  /** 要浏览的路径，为空则返回根目录列表 */
  path?: string;
}

/**
 * 目录项
 */
export interface DirectoryItem {
  /** 目录名称 */
  name: string;
  /** 完整路径 */
  path: string;
  /** 是否可访问 */
  isAccessible: boolean;
}

/**
 * 浏览目录响应
 */
export interface BrowseDirectoryResponse {
  /** 当前路径 */
  currentPath: string;
  /** 父目录路径 */
  parentPath: string | null;
  /** 子目录列表 */
  directories: DirectoryItem[];
  /** 是否为根级别 */
  isRoot: boolean;
}

/**
 * SQLite PRAGMA 优化配置
 */
export interface PragmaSettings {
  /** busy_timeout（毫秒） */
  busyTimeoutMs: number;
  /** cache_size（KB，负值） */
  cacheSizeKb: number;
  /** mmap_size（字节） */
  mmapSizeBytes: number;
  /** synchronous：OFF / NORMAL / FULL / EXTRA */
  synchronous: string;
  /** temp_store：DEFAULT / FILE / MEMORY */
  tempStore: string;
  /** foreign_keys */
  foreignKeys: boolean;
}

/**
 * 单个数据库实例的生效状态
 */
export interface DatabaseInstanceInfo {
  /** 生效连接串 */
  connectionString: string;
  /** 配置来源：environment / file / appsettings */
  source: "environment" | "file" | "appsettings";
  /** 解析出的数据库文件路径 */
  databasePath: string;
  /** 数据库文件是否存在 */
  fileExists: boolean;
  /** 文件大小（字节） */
  fileSizeBytes: number;
  /** 实测日志模式（wal / delete 等） */
  journalMode: string | null;
  /** 是否正被环境变量覆盖 */
  overriddenByEnvironment: boolean;
}

/**
 * 数据库配置响应
 */
export interface DatabaseConfigResponse {
  /** nexus.db（应用主库）状态 */
  nexus: DatabaseInstanceInfo;
  /** hangfire.db（后台作业队列）状态 */
  hangfire: DatabaseInstanceInfo;
  /** 当前生效的 PRAGMA 优化配置 */
  pragmas: PragmaSettings;
  /** 配置文件路径（database.json），不存在为 null */
  configFilePath: string | null;
  /** 提示信息（如环境变量覆盖中） */
  message: string | null;
}

/**
 * 更新数据库配置请求（null 字段不修改）
 */
export interface UpdateDatabaseConfigRequest {
  /** nexus.db 连接串 */
  nexusConnectionString?: string | null;
  /** hangfire.db 连接串 */
  hangfireConnectionString?: string | null;
  /** PRAGMA 优化配置 */
  pragmas?: PragmaSettings | null;
}

/**
 * 更新数据库配置响应
 */
export interface UpdateDatabaseConfigResponse {
  /** 更新后的完整配置状态 */
  config: DatabaseConfigResponse;
  /** 是否需要重启服务端后生效 */
  requiresRestart: boolean;
  /** 补充说明 */
  message: string | null;
}

/**
 * 验证连接串请求
 */
export interface ValidateConnectionStringRequest {
  /** 待验证的连接串 */
  connectionString: string;
}

/**
 * 验证连接串响应
 */
export interface ValidateConnectionStringResponse {
  /** 连接串是否合法 */
  isValid: boolean;
  /** 解析出的数据库文件路径 */
  resolvedPath: string | null;
  /** 数据库文件是否已存在 */
  fileExists: boolean;
  /** 错误信息 */
  errorMessage: string | null;
  /** 警告信息 */
  warningMessage: string | null;
}
