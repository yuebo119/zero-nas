using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 系统设置服务实现
/// 提供系统配置和用户偏好设置的管理功能
/// </summary>
public class SettingsService(
    ISettingsRepository settingsRepository,
    IMemoryCache cache,
    ILogger<SettingsService> logger) : ISettingsService
{
    private readonly ISettingsRepository _settingsRepository = settingsRepository;
    private readonly IMemoryCache _cache = cache;
    private readonly ILogger<SettingsService> _logger = logger;

    // 缓存键前缀
    private const string CacheKeyPrefix = "settings:";
    private const string SystemSettingsCacheKey = "settings:system:all";
    private const string UserPreferencesCacheKeyPrefix = "settings:user:";

    // 缓存过期时间
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    // 默认值常量
    private const string DefaultSiteName = "Nexus NAS";
    private const long DefaultStorageQuota = 10L * 1024 * 1024 * 1024; // 10GB
    private const long DefaultMaxFileSize = 2L * 1024 * 1024 * 1024; // 2GB
    private const int DefaultMaxLoginAttempts = 5;
    private const int DefaultLockoutDurationMinutes = 15;
    private const int DefaultSessionTimeoutMinutes = 60;

    // 默认允许的文件类型
    private static readonly string[] DefaultAllowedFileTypes =
    [
        // 图片
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".svg", ".ico", ".heic", ".heif",
        // 视频
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v",
        // 音频
        ".mp3", ".wav", ".flac", ".aac", ".ogg", ".wma", ".m4a",
        // 文档
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".rtf",
        // 压缩包
        ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2",
        // 其他
        ".json", ".xml", ".csv", ".html", ".css", ".js", ".ts"
    ];

    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    public async Task<SystemSettingsResponse> GetSystemSettingsAsync()
    {
        _logger.LogDebug("获取系统设置");

        // 尝试从缓存获取
        if (_cache.TryGetValue(SystemSettingsCacheKey, out SystemSettingsResponse? cached) && cached != null)
        {
            return cached;
        }

        // 从数据库获取所有设置
        var settings = await _settingsRepository.GetAllSettingsAsync();
        var settingsDict = settings.ToDictionary(s => s.Key, s => s.Value);

        // 构建响应
        var response = new SystemSettingsResponse(
            Site: new SiteSettings(
                Name: GetSettingValue(settingsDict, SystemSettingKeys.SiteName, DefaultSiteName),
                Description: GetSettingValue<string?>(settingsDict, SystemSettingKeys.SiteDescription, null),
                Logo: GetSettingValue<string?>(settingsDict, SystemSettingKeys.SiteLogo, null)
            ),
            Registration: new RegistrationSettings(
                AllowRegistration: GetSettingValue(settingsDict, SystemSettingKeys.AllowRegistration, true),
                RequireEmailVerification: GetSettingValue(settingsDict, SystemSettingKeys.RequireEmailVerification, false)
            ),
            Storage: new StorageSettings(
                DefaultQuota: GetSettingValue(settingsDict, SystemSettingKeys.DefaultStorageQuota, DefaultStorageQuota),
                MaxFileSize: GetSettingValue(settingsDict, SystemSettingKeys.MaxFileSize, DefaultMaxFileSize),
                AllowedFileTypes: GetSettingValue(settingsDict, SystemSettingKeys.AllowedFileTypes, DefaultAllowedFileTypes)
            ),
            Security: new SecuritySettings(
                MaxLoginAttempts: GetSettingValue(settingsDict, SystemSettingKeys.MaxLoginAttempts, DefaultMaxLoginAttempts),
                LockoutDurationMinutes: GetSettingValue(settingsDict, SystemSettingKeys.LockoutDuration, DefaultLockoutDurationMinutes),
                SessionTimeoutMinutes: GetSettingValue(settingsDict, SystemSettingKeys.SessionTimeout, DefaultSessionTimeoutMinutes)
            ),
            Maintenance: new MaintenanceSettings(
                IsEnabled: GetSettingValue(settingsDict, SystemSettingKeys.MaintenanceMode, false),
                Message: GetSettingValue<string?>(settingsDict, SystemSettingKeys.MaintenanceMessage, null)
            ),
            Notification: new NotificationSettings(
                SmtpEnabled: GetSettingValue(settingsDict, SystemSettingKeys.SmtpEnabled, false),
                SmtpHost: GetSettingValue<string?>(settingsDict, SystemSettingKeys.SmtpHost, null),
                SmtpPort: GetSettingValue(settingsDict, SystemSettingKeys.SmtpPort, 587),
                FromEmail: GetSettingValue<string?>(settingsDict, SystemSettingKeys.SmtpFromEmail, null),
                FromName: GetSettingValue<string?>(settingsDict, SystemSettingKeys.SmtpFromName, null)
            ),
            TimeZone: BuildTimeZoneSettings(settingsDict)
        );

        // 缓存结果
        _cache.Set(SystemSettingsCacheKey, response, CacheExpiration);

        return response;
    }

    /// <summary>
    /// 更新系统设置
    /// </summary>
    public async Task<SystemSettingsResponse> UpdateSystemSettingsAsync(UpdateSystemSettingsRequest request)
    {
        _logger.LogInformation("更新系统设置");

        var settingsToUpdate = new List<SystemSetting>();

        // 更新站点设置
        if (request.Site != null)
        {
            if (request.Site.Name != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SiteName, request.Site.Name, "site"));
            if (request.Site.Description != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SiteDescription, request.Site.Description, "site"));
            if (request.Site.Logo != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SiteLogo, request.Site.Logo, "site"));
        }

        // 更新注册设置
        if (request.Registration != null)
        {
            if (request.Registration.AllowRegistration.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.AllowRegistration, request.Registration.AllowRegistration.Value, "auth"));
            if (request.Registration.RequireEmailVerification.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.RequireEmailVerification, request.Registration.RequireEmailVerification.Value, "auth"));
        }

        // 更新存储设置
        if (request.Storage != null)
        {
            if (request.Storage.DefaultQuota.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.DefaultStorageQuota, request.Storage.DefaultQuota.Value, "storage"));
            if (request.Storage.MaxFileSize.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.MaxFileSize, request.Storage.MaxFileSize.Value, "storage"));
            if (request.Storage.AllowedFileTypes != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.AllowedFileTypes, request.Storage.AllowedFileTypes, "storage"));
        }

        // 更新安全设置
        if (request.Security != null)
        {
            if (request.Security.MaxLoginAttempts.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.MaxLoginAttempts, request.Security.MaxLoginAttempts.Value, "security"));
            if (request.Security.LockoutDurationMinutes.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.LockoutDuration, request.Security.LockoutDurationMinutes.Value, "security"));
            if (request.Security.SessionTimeoutMinutes.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SessionTimeout, request.Security.SessionTimeoutMinutes.Value, "security"));
        }

        // 更新维护设置
        if (request.Maintenance != null)
        {
            if (request.Maintenance.IsEnabled.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.MaintenanceMode, request.Maintenance.IsEnabled.Value, "system"));
            if (request.Maintenance.Message != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.MaintenanceMessage, request.Maintenance.Message, "system"));
        }

        // 更新通知设置
        if (request.Notification != null)
        {
            if (request.Notification.SmtpEnabled.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpEnabled, request.Notification.SmtpEnabled.Value, "notification"));
            if (request.Notification.SmtpHost != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpHost, request.Notification.SmtpHost, "notification"));
            if (request.Notification.SmtpPort.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpPort, request.Notification.SmtpPort.Value, "notification"));
            if (request.Notification.SmtpUsername != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpUsername, request.Notification.SmtpUsername, "notification", true));
            if (request.Notification.SmtpPassword != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpPassword, request.Notification.SmtpPassword, "notification", true));
            if (request.Notification.FromEmail != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpFromEmail, request.Notification.FromEmail, "notification"));
            if (request.Notification.FromName != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.SmtpFromName, request.Notification.FromName, "notification"));
        }

        // 更新时区设置
        if (request.TimeZone != null)
        {
            if (request.TimeZone.TimeZoneId != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.TimeZone, request.TimeZone.TimeZoneId, "system"));
            if (request.TimeZone.TimeFormat != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.TimeFormat, request.TimeZone.TimeFormat, "system"));
            if (request.TimeZone.NtpEnabled.HasValue)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.NtpEnabled, request.TimeZone.NtpEnabled.Value, "system"));
            if (request.TimeZone.NtpServer != null)
                settingsToUpdate.Add(CreateSetting(SystemSettingKeys.NtpServer, request.TimeZone.NtpServer, "system"));
        }

        // 批量保存设置
        if (settingsToUpdate.Count > 0)
        {
            await _settingsRepository.UpsertSettingsAsync(settingsToUpdate);
        }

        // 清除缓存
        InvalidateSystemSettingsCache();

        // 返回更新后的设置
        return await GetSystemSettingsAsync();
    }

    /// <summary>
    /// 获取单个系统设置值
    /// </summary>
    public async Task<T> GetSettingAsync<T>(string key, T defaultValue)
    {
        var cacheKey = $"{CacheKeyPrefix}{key}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out T? cached))
        {
            return cached!;
        }

        // 从数据库获取
        var setting = await _settingsRepository.GetSettingByKeyAsync(key);
        if (setting == null)
        {
            return defaultValue;
        }

        // 反序列化值
        var value = DeserializeValue<T>(setting.Value, defaultValue);

        // 缓存结果
        _cache.Set(cacheKey, value, CacheExpiration);

        return value;
    }

    /// <summary>
    /// 设置单个系统设置值
    /// </summary>
    public async Task SetSettingAsync<T>(string key, T value)
    {
        var setting = new SystemSetting
        {
            Key = key,
            Value = SerializeValue(value),
            ValueType = typeof(T).Name,
            Category = GetCategoryFromKey(key)
        };

        await _settingsRepository.UpsertSettingAsync(setting);

        // 清除相关缓存
        _cache.Remove($"{CacheKeyPrefix}{key}");
        InvalidateSystemSettingsCache();
    }

    /// <summary>
    /// 检查是否处于维护模式
    /// </summary>
    public async Task<bool> IsMaintenanceModeAsync()
    {
        return await GetSettingAsync(SystemSettingKeys.MaintenanceMode, false);
    }

    /// <summary>
    /// 获取维护模式消息
    /// </summary>
    public async Task<string?> GetMaintenanceMessageAsync()
    {
        return await GetSettingAsync<string?>(SystemSettingKeys.MaintenanceMessage, null);
    }

    /// <summary>
    /// 检查是否允许注册
    /// </summary>
    public async Task<bool> IsRegistrationAllowedAsync()
    {
        return await GetSettingAsync(SystemSettingKeys.AllowRegistration, true);
    }

    /// <summary>
    /// 获取默认存储配额
    /// </summary>
    public async Task<long> GetDefaultStorageQuotaAsync()
    {
        return await GetSettingAsync(SystemSettingKeys.DefaultStorageQuota, DefaultStorageQuota);
    }

    /// <summary>
    /// 获取最大文件大小限制
    /// </summary>
    public async Task<long> GetMaxFileSizeAsync()
    {
        return await GetSettingAsync(SystemSettingKeys.MaxFileSize, DefaultMaxFileSize);
    }

    /// <summary>
    /// 获取允许的文件类型
    /// </summary>
    public async Task<string[]> GetAllowedFileTypesAsync()
    {
        return await GetSettingAsync(SystemSettingKeys.AllowedFileTypes, DefaultAllowedFileTypes);
    }

    /// <summary>
    /// 检查文件类型是否允许
    /// </summary>
    public async Task<bool> IsFileTypeAllowedAsync(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return false;

        var allowedTypes = await GetAllowedFileTypesAsync();
        
        // 确保扩展名以点开头
        var normalizedExt = extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
        
        return allowedTypes.Contains(normalizedExt, StringComparer.OrdinalIgnoreCase);
    }

    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    public async Task<UserPreferencesResponse> GetUserPreferencesAsync(string userId)
    {
        _logger.LogDebug("获取用户偏好设置: UserId={UserId}", userId);

        var cacheKey = $"{UserPreferencesCacheKeyPrefix}{userId}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out UserPreferencesResponse? cached) && cached != null)
        {
            return cached;
        }

        // 从数据库获取
        var preference = await _settingsRepository.GetUserPreferenceAsync(userId);
        
        // 如果不存在，创建默认设置
        if (preference == null)
        {
            return await CreateDefaultUserPreferencesAsync(userId);
        }

        var response = MapToUserPreferencesResponse(preference);

        // 缓存结果
        _cache.Set(cacheKey, response, CacheExpiration);

        return response;
    }

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    public async Task<UserPreferencesResponse> UpdateUserPreferencesAsync(string userId, UpdateUserPreferencesRequest request)
    {
        _logger.LogInformation("更新用户偏好设置: UserId={UserId}", userId);

        // 获取现有设置或创建新设置
        var preference = await _settingsRepository.GetUserPreferenceAsync(userId) ?? new UserPreference { UserId = userId };

        // 更新字段
        if (request.Theme != null)
            preference.Theme = request.Theme;
        if (request.ColorMode != null)
            preference.ColorMode = request.ColorMode;
        if (request.Language != null)
            preference.Language = request.Language;
        if (request.NotificationsEnabled.HasValue)
            preference.NotificationsEnabled = request.NotificationsEnabled.Value;
        if (request.EmailNotificationsEnabled.HasValue)
            preference.EmailNotificationsEnabled = request.EmailNotificationsEnabled.Value;
        if (request.DesktopNotificationsEnabled.HasValue)
            preference.DesktopNotificationsEnabled = request.DesktopNotificationsEnabled.Value;
        if (request.DefaultFileView != null)
            preference.DefaultFileView = request.DefaultFileView;
        if (request.DefaultSortBy != null)
            preference.DefaultSortBy = request.DefaultSortBy;
        if (request.DefaultSortOrder != null)
            preference.DefaultSortOrder = request.DefaultSortOrder;

        // 保存设置
        if (string.IsNullOrEmpty(preference.Id) || preference.Id == Guid.Empty.ToString())
        {
            preference.Id = Guid.NewGuid().ToString();
            await _settingsRepository.CreateUserPreferenceAsync(preference);
        }
        else
        {
            await _settingsRepository.UpdateUserPreferenceAsync(preference);
        }

        // 清除缓存
        _cache.Remove($"{UserPreferencesCacheKeyPrefix}{userId}");

        return MapToUserPreferencesResponse(preference);
    }

    /// <summary>
    /// 创建默认用户偏好设置
    /// </summary>
    public async Task<UserPreferencesResponse> CreateDefaultUserPreferencesAsync(string userId)
    {
        _logger.LogDebug("创建默认用户偏好设置: UserId={UserId}", userId);

        var preference = new UserPreference
        {
            UserId = userId,
            Theme = "spaceos",
            ColorMode = "dark",
            Language = "zh-CN",
            NotificationsEnabled = true,
            EmailNotificationsEnabled = false,
            DesktopNotificationsEnabled = true,
            DefaultFileView = "list",
            DefaultSortBy = "name",
            DefaultSortOrder = "asc"
        };

        await _settingsRepository.CreateUserPreferenceAsync(preference);

        var response = MapToUserPreferencesResponse(preference);

        // 缓存结果
        _cache.Set($"{UserPreferencesCacheKeyPrefix}{userId}", response, CacheExpiration);

        return response;
    }

    #endregion

    #region 根目录配置

    /// <summary>
    /// 获取根目录配置
    /// </summary>
    public async Task<RootDirectoryResponse> GetRootDirectoryAsync()
    {
        _logger.LogDebug("获取根目录配置");

        var path = await GetSettingAsync<string?>(SystemSettingKeys.RootDirectory, null);
        var isConfigured = !string.IsNullOrEmpty(path) && Directory.Exists(path);

        return new RootDirectoryResponse(
            Path: path,
            IsConfigured: isConfigured
        );
    }

    /// <summary>
    /// 设置根目录
    /// </summary>
    public async Task<RootDirectoryResponse> SetRootDirectoryAsync(string path)
    {
        _logger.LogInformation("设置根目录: Path={Path}", path);

        // 验证路径
        var validation = await ValidatePathAsync(path);
        if (!validation.IsValid || !validation.IsAccessible)
        {
            throw new InvalidOperationException(validation.ErrorMessage ?? "路径无效或不可访问");
        }

        // 规范化路径
        var normalizedPath = Path.GetFullPath(path);

        // 保存设置
        await SetSettingAsync(SystemSettingKeys.RootDirectory, normalizedPath);

        return new RootDirectoryResponse(
            Path: normalizedPath,
            IsConfigured: true
        );
    }

    /// <summary>
    /// 获取各模块目录配置（存储/下载/备份/AI 模型）
    /// </summary>
    public async Task<DirectorySettingsResponse> GetDirectorySettingsAsync()
    {
        return new DirectorySettingsResponse(
            StorageRoot: await GetSettingAsync<string?>(SystemSettingKeys.StorageRootDirectory, null),
            DownloadDirectory: await GetSettingAsync<string?>(SystemSettingKeys.DownloadDirectory, null),
            BackupDirectory: await GetSettingAsync<string?>(SystemSettingKeys.BackupDirectory, null),
            AiModelsDirectory: await GetSettingAsync<string?>(SystemSettingKeys.AiModelsDirectory, null)
        );
    }

    /// <summary>
    /// 更新各模块目录配置（null 字段保持原值；空字符串清除该配置）
    /// </summary>
    public async Task<DirectorySettingsResponse> UpdateDirectorySettingsAsync(UpdateDirectorySettingsRequest request)
    {
        _logger.LogInformation("更新各模块目录配置");

        if (request.StorageRoot != null)
            await SetSettingAsync(SystemSettingKeys.StorageRootDirectory, request.StorageRoot);
        if (request.DownloadDirectory != null)
            await SetSettingAsync(SystemSettingKeys.DownloadDirectory, request.DownloadDirectory);
        if (request.BackupDirectory != null)
            await SetSettingAsync(SystemSettingKeys.BackupDirectory, request.BackupDirectory);
        if (request.AiModelsDirectory != null)
            await SetSettingAsync(SystemSettingKeys.AiModelsDirectory, request.AiModelsDirectory);

        return await GetDirectorySettingsAsync();
    }

    /// <summary>
    /// 验证路径有效性和可访问性
    /// </summary>
    public Task<ValidatePathResponse> ValidatePathAsync(string path)
    {
        _logger.LogDebug("验证路径: Path={Path}", path);

        // 检查路径是否为空
        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult(new ValidatePathResponse(
                IsValid: false,
                IsAccessible: false,
                ErrorMessage: "路径不能为空"
            ));
        }

        try
        {
            // 规范化路径
            var normalizedPath = Path.GetFullPath(path);

            // 检查路径是否存在
            if (!Directory.Exists(normalizedPath))
            {
                return Task.FromResult(new ValidatePathResponse(
                    IsValid: false,
                    IsAccessible: false,
                    ErrorMessage: "目录不存在"
                ));
            }

            // 检查读取权限
            try
            {
                Directory.GetFiles(normalizedPath);
            }
            catch (UnauthorizedAccessException)
            {
                return Task.FromResult(new ValidatePathResponse(
                    IsValid: true,
                    IsAccessible: false,
                    ErrorMessage: "没有读取权限"
                ));
            }

            // 检查写入权限（尝试创建临时文件）
            try
            {
                var testFile = Path.Combine(normalizedPath, $".nexus_test_{Guid.NewGuid():N}");
                File.WriteAllText(testFile, "test");
                File.Delete(testFile);
            }
            catch (UnauthorizedAccessException)
            {
                return Task.FromResult(new ValidatePathResponse(
                    IsValid: true,
                    IsAccessible: false,
                    ErrorMessage: "没有写入权限"
                ));
            }
            catch (IOException ex)
            {
                return Task.FromResult(new ValidatePathResponse(
                    IsValid: true,
                    IsAccessible: false,
                    ErrorMessage: $"IO 错误: {ex.Message}"
                ));
            }

            // 验证通过
            return Task.FromResult(new ValidatePathResponse(
                IsValid: true,
                IsAccessible: true,
                ErrorMessage: null
            ));
        }
        catch (ArgumentException ex)
        {
            return Task.FromResult(new ValidatePathResponse(
                IsValid: false,
                IsAccessible: false,
                ErrorMessage: $"路径格式无效: {ex.Message}"
            ));
        }
        catch (PathTooLongException)
        {
            return Task.FromResult(new ValidatePathResponse(
                IsValid: false,
                IsAccessible: false,
                ErrorMessage: "路径过长"
            ));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "验证路径时发生错误: Path={Path}", path);
            return Task.FromResult(new ValidatePathResponse(
                IsValid: false,
                IsAccessible: false,
                ErrorMessage: $"验证失败: {ex.Message}"
            ));
        }
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 从设置字典获取值
    /// </summary>
    private static T GetSettingValue<T>(Dictionary<string, string> settings, string key, T defaultValue)
    {
        if (!settings.TryGetValue(key, out var value) || string.IsNullOrEmpty(value))
        {
            return defaultValue;
        }

        return DeserializeValue(value, defaultValue);
    }

    /// <summary>
    /// 反序列化设置值
    /// </summary>
    private static T DeserializeValue<T>(string value, T defaultValue)
    {
        try
        {
            var type = typeof(T);

            // 处理基本类型
            if (type == typeof(string))
                return (T)(object)value;
            if (type == typeof(bool))
                return (T)(object)bool.Parse(value);
            if (type == typeof(int))
                return (T)(object)int.Parse(value);
            if (type == typeof(long))
                return (T)(object)long.Parse(value);
            if (type == typeof(double))
                return (T)(object)double.Parse(value);

            // 处理可空类型
            var underlyingType = Nullable.GetUnderlyingType(type);
            if (underlyingType != null)
            {
                if (string.IsNullOrEmpty(value))
                    return defaultValue;
                
                if (underlyingType == typeof(string))
                    return (T)(object)value;
            }

            // 处理复杂类型（JSON）
            return JsonSerializer.Deserialize<T>(value) ?? defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    /// <summary>
    /// 序列化设置值
    /// </summary>
    private static string SerializeValue<T>(T value)
    {
        if (value == null)
            return string.Empty;

        var type = typeof(T);

        // 处理基本类型
        if (type == typeof(string) || type == typeof(bool) || type == typeof(int) || 
            type == typeof(long) || type == typeof(double))
        {
            return value.ToString() ?? string.Empty;
        }

        // 处理复杂类型（JSON）
        return JsonSerializer.Serialize(value);
    }

    /// <summary>
    /// 创建系统设置实体
    /// </summary>
    private static SystemSetting CreateSetting<T>(string key, T value, string category, bool isSensitive = false)
    {
        return new SystemSetting
        {
            Key = key,
            Value = SerializeValue(value),
            ValueType = typeof(T).Name,
            Category = category,
            IsSensitive = isSensitive
        };
    }

    /// <summary>
    /// 从键名获取分类
    /// </summary>
    private static string GetCategoryFromKey(string key)
    {
        var parts = key.Split('.');
        return parts.Length > 0 ? parts[0] : "general";
    }

    /// <summary>
    /// 构建时区设置响应
    /// </summary>
    private static TimeZoneSettings BuildTimeZoneSettings(Dictionary<string, string> settingsDict)
    {
        var timeZoneId = GetSettingValue(settingsDict, SystemSettingKeys.TimeZone, "Asia/Shanghai");
        var timeFormat = GetSettingValue(settingsDict, SystemSettingKeys.TimeFormat, "24h");
        var ntpEnabled = GetSettingValue(settingsDict, SystemSettingKeys.NtpEnabled, false);
        var ntpServer = GetSettingValue(settingsDict, SystemSettingKeys.NtpServer, "ntp.aliyun.com");

        // 计算服务器本地时间
        var utcNow = DateTime.UtcNow;
        string serverTimeLocal;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            var localTime = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
            serverTimeLocal = localTime.ToString("yyyy-MM-ddTHH:mm:ssK");
        }
        catch
        {
            // 如果时区无效，回退到 UTC
            serverTimeLocal = utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
        }

        return new TimeZoneSettings(
            TimeZoneId: timeZoneId,
            TimeFormat: timeFormat,
            NtpEnabled: ntpEnabled,
            NtpServer: ntpServer,
            ServerTimeUtc: utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ServerTimeLocal: serverTimeLocal
        );
    }

    /// <summary>
    /// 清除系统设置缓存
    /// </summary>
    private void InvalidateSystemSettingsCache()
    {
        _cache.Remove(SystemSettingsCacheKey);
    }

    /// <summary>
    /// 将用户偏好实体映射为响应 DTO
    /// </summary>
    private static UserPreferencesResponse MapToUserPreferencesResponse(UserPreference preference)
    {
        return new UserPreferencesResponse(
            Theme: preference.Theme,
            ColorMode: preference.ColorMode,
            Language: preference.Language,
            Notifications: new UserNotificationPreferences(
                Enabled: preference.NotificationsEnabled,
                EmailEnabled: preference.EmailNotificationsEnabled,
                DesktopEnabled: preference.DesktopNotificationsEnabled
            ),
            FileView: new FileViewPreferences(
                DefaultView: preference.DefaultFileView,
                SortBy: preference.DefaultSortBy,
                SortOrder: preference.DefaultSortOrder
            )
        );
    }

    #endregion
}
