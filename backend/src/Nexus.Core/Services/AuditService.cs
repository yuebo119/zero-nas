using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 审计日志服务实现
/// 提供审计日志的记录、查询、导出和清理功能
/// </summary>
public class AuditService : IAuditService
{
    private readonly IAuditRepository _auditRepository;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<AuditService> _logger;

    // 操作类型映射表
    private static readonly Dictionary<string, (string DisplayName, string Category)> ActionTypeMap = new()
    {
        // 认证相关
        ["USER_LOGIN"] = ("用户登录", "认证"),
        ["USER_LOGIN_FAILED"] = ("登录失败", "认证"),
        ["USER_LOGOUT"] = ("用户登出", "认证"),
        ["USER_REGISTER"] = ("用户注册", "认证"),
        ["TOKEN_REFRESH"] = ("刷新令牌", "认证"),
        
        // 文件操作
        ["FILE_UPLOAD"] = ("上传文件", "文件"),
        ["FILE_DOWNLOAD"] = ("下载文件", "文件"),
        ["FILE_DELETE"] = ("删除文件", "文件"),
        ["FILE_RENAME"] = ("重命名文件", "文件"),
        ["FILE_MOVE"] = ("移动文件", "文件"),
        ["FILE_COPY"] = ("复制文件", "文件"),
        ["FILE_RESTORE"] = ("恢复文件", "文件"),
        ["FILE_PERMANENT_DELETE"] = ("永久删除", "文件"),
        ["FOLDER_CREATE"] = ("创建文件夹", "文件"),
        
        // 分享操作
        ["SHARE_CREATE"] = ("创建分享", "分享"),
        ["SHARE_ACCESS"] = ("访问分享", "分享"),
        ["SHARE_DELETE"] = ("删除分享", "分享"),
        
        // 用户管理
        ["USER_CREATE"] = ("创建用户", "用户管理"),
        ["USER_UPDATE"] = ("更新用户", "用户管理"),
        ["USER_DELETE"] = ("删除用户", "用户管理"),
        ["USER_DISABLE"] = ("禁用用户", "用户管理"),
        ["USER_ENABLE"] = ("启用用户", "用户管理"),
        ["USER_QUOTA_UPDATE"] = ("更新配额", "用户管理"),
        
        // 设置变更
        ["SETTING_UPDATE"] = ("更新设置", "设置"),
        ["SYSTEM_SETTING_UPDATE"] = ("更新系统设置", "设置"),
        ["USER_PREFERENCE_UPDATE"] = ("更新用户偏好", "设置"),
        
        // 系统操作
        ["AUDIT_CLEANUP"] = ("清理审计日志", "系统"),
        ["AUDIT_EXPORT"] = ("导出审计日志", "系统"),
        ["MAINTENANCE_MODE_ON"] = ("开启维护模式", "系统"),
        ["MAINTENANCE_MODE_OFF"] = ("关闭维护模式", "系统"),
    };

    // 设置键常量
    private const string CleanupEnabledKey = "audit.cleanup.enabled";
    private const string CleanupRetentionDaysKey = "audit.cleanup.retentionDays";
    private const string CleanupLastTimeKey = "audit.cleanup.lastTime";
    private const string CleanupLastCountKey = "audit.cleanup.lastCount";

    public AuditService(
        IAuditRepository auditRepository,
        ISettingsService settingsService,
        ILogger<AuditService> logger)
    {
        _auditRepository = auditRepository;
        _settingsService = settingsService;
        _logger = logger;
    }

    #region 日志记录

    /// <summary>
    /// 记录审计日志
    /// </summary>
    public async Task<string> LogAsync(CreateAuditLogRequest request)
    {
        var auditLog = new AuditLog
        {
            UserId = request.UserId,
            Action = request.Action,
            EntityType = request.EntityType,
            EntityId = request.EntityId,
            Details = request.Details != null ? JsonSerializer.Serialize(request.Details) : null,
            IpAddress = request.IpAddress,
            UserAgent = request.UserAgent,
            CreatedAt = DateTime.UtcNow
        };

        // 如果是失败操作，在详情中添加结果标记
        if (request.Result != "success" && request.Details != null)
        {
            var detailsDict = request.Details as Dictionary<string, object> ?? new Dictionary<string, object>();
            detailsDict["_result"] = request.Result;
            auditLog.Details = JsonSerializer.Serialize(detailsDict);
        }

        var id = await _auditRepository.AddAsync(auditLog);

        _logger.LogInformation(
            "审计日志: [{Action}] 用户 {UserId} 操作 {EntityType}/{EntityId} - {Result}",
            request.Action, request.UserId, request.EntityType, request.EntityId ?? "N/A", request.Result);

        return id;
    }

    /// <summary>
    /// 记录用户登录
    /// </summary>
    public async Task LogLoginAsync(string userId, string username, bool success, string? ipAddress, string? userAgent, string? failureReason = null)
    {
        var details = new Dictionary<string, object>
        {
            ["username"] = username,
            ["success"] = success
        };

        if (!success && !string.IsNullOrEmpty(failureReason))
        {
            details["failureReason"] = failureReason;
        }

        await LogAsync(new CreateAuditLogRequest(
            UserId: userId,
            Action: success ? "USER_LOGIN" : "USER_LOGIN_FAILED",
            EntityType: "User",
            EntityId: userId,
            Details: details,
            IpAddress: ipAddress,
            UserAgent: userAgent,
            Result: success ? "success" : "failure"
        ));
    }

    /// <summary>
    /// 记录用户登出
    /// </summary>
    public async Task LogLogoutAsync(string userId, string? ipAddress)
    {
        await LogAsync(new CreateAuditLogRequest(
            UserId: userId,
            Action: "USER_LOGOUT",
            EntityType: "User",
            EntityId: userId,
            IpAddress: ipAddress
        ));
    }

    /// <summary>
    /// 记录文件操作
    /// </summary>
    public async Task LogFileOperationAsync(string userId, string action, string fileId, string fileName, object? details, string? ipAddress)
    {
        var logDetails = new Dictionary<string, object>
        {
            ["fileName"] = fileName
        };

        if (details != null)
        {
            if (details is Dictionary<string, object> dict)
            {
                foreach (var kvp in dict)
                {
                    logDetails[kvp.Key] = kvp.Value;
                }
            }
            else
            {
                logDetails["extra"] = details;
            }
        }

        await LogAsync(new CreateAuditLogRequest(
            UserId: userId,
            Action: action,
            EntityType: "File",
            EntityId: fileId,
            Details: logDetails,
            IpAddress: ipAddress
        ));
    }

    /// <summary>
    /// 记录设置变更
    /// </summary>
    public async Task LogSettingChangeAsync(string userId, string settingKey, object? oldValue, object? newValue, string? ipAddress)
    {
        var details = new Dictionary<string, object>
        {
            ["settingKey"] = settingKey
        };

        if (oldValue != null)
        {
            details["oldValue"] = oldValue;
        }

        if (newValue != null)
        {
            details["newValue"] = newValue;
        }

        await LogAsync(new CreateAuditLogRequest(
            UserId: userId,
            Action: "SETTING_UPDATE",
            EntityType: "Setting",
            EntityId: settingKey,
            Details: details,
            IpAddress: ipAddress
        ));
    }

    /// <summary>
    /// 记录用户管理操作
    /// </summary>
    public async Task LogUserManagementAsync(string adminUserId, string action, string targetUserId, object? details, string? ipAddress)
    {
        var logDetails = new Dictionary<string, object>
        {
            ["targetUserId"] = targetUserId
        };

        if (details != null)
        {
            if (details is Dictionary<string, object> dict)
            {
                foreach (var kvp in dict)
                {
                    logDetails[kvp.Key] = kvp.Value;
                }
            }
            else
            {
                logDetails["extra"] = details;
            }
        }

        await LogAsync(new CreateAuditLogRequest(
            UserId: adminUserId,
            Action: action,
            EntityType: "User",
            EntityId: targetUserId,
            Details: logDetails,
            IpAddress: ipAddress
        ));
    }

    #endregion

    #region 日志查询

    /// <summary>
    /// 获取审计日志列表
    /// </summary>
    public async Task<AuditLogListResponse> GetLogsAsync(GetAuditLogsRequest request)
    {
        var (items, totalCount) = await _auditRepository.QueryAsync(request);

        var responses = items.Select(MapToResponse).ToList();

        var pagination = PaginationDto.Create(
            request.Page,
            request.PageSize,
            (int)totalCount
        );

        return new AuditLogListResponse(responses, pagination);
    }

    /// <summary>
    /// 获取单条审计日志
    /// </summary>
    public async Task<AuditLogResponse?> GetLogByIdAsync(string id)
    {
        var auditLog = await _auditRepository.GetByIdAsync(id);
        return auditLog != null ? MapToResponse(auditLog) : null;
    }

    /// <summary>
    /// 获取审计日志统计信息
    /// </summary>
    public async Task<AuditLogStats> GetStatsAsync()
    {
        var totalCount = await _auditRepository.GetTotalCountAsync();

        var today = DateTime.UtcNow.Date;
        var todayCount = await _auditRepository.GetCountByTimeRangeAsync(today, today.AddDays(1));

        var weekStart = today.AddDays(-(int)today.DayOfWeek);
        var weekCount = await _auditRepository.GetCountByTimeRangeAsync(weekStart, today.AddDays(1));

        var byAction = await _auditRepository.GetCountByActionAsync();
        var byEntityType = await _auditRepository.GetCountByEntityTypeAsync();

        return new AuditLogStats(
            TotalCount: totalCount,
            TodayCount: todayCount,
            WeekCount: weekCount,
            ByAction: byAction,
            ByEntityType: byEntityType
        );
    }

    /// <summary>
    /// 获取可用的操作类型列表
    /// </summary>
    public async Task<IEnumerable<ActionTypeInfo>> GetActionTypesAsync()
    {
        // 返回预定义的操作类型
        var predefinedTypes = ActionTypeMap.Select(kvp => new ActionTypeInfo(
            Code: kvp.Key,
            DisplayName: kvp.Value.DisplayName,
            Category: kvp.Value.Category
        )).ToList();

        // 获取数据库中实际使用的操作类型
        var usedActions = await _auditRepository.GetDistinctActionsAsync();

        // 合并未在预定义列表中的操作类型
        foreach (var action in usedActions)
        {
            if (!ActionTypeMap.ContainsKey(action))
            {
                predefinedTypes.Add(new ActionTypeInfo(
                    Code: action,
                    DisplayName: action,
                    Category: "其他"
                ));
            }
        }

        return predefinedTypes.OrderBy(t => t.Category).ThenBy(t => t.DisplayName);
    }

    /// <summary>
    /// 获取可用的实体类型列表
    /// </summary>
    public async Task<IEnumerable<string>> GetEntityTypesAsync()
    {
        return await _auditRepository.GetDistinctEntityTypesAsync();
    }

    #endregion

    #region 日志导出

    /// <summary>
    /// 导出审计日志为 CSV
    /// </summary>
    public async Task<Stream> ExportToCsvAsync(ExportAuditLogsRequest request)
    {
        var logs = await _auditRepository.GetAllForExportAsync(request);

        var memoryStream = new MemoryStream();
        var writer = new StreamWriter(memoryStream, Encoding.UTF8);

        // 写入 CSV 头部（带 BOM 以支持 Excel 中文显示）
        await writer.WriteLineAsync("ID,时间,用户ID,用户名,操作类型,操作名称,实体类型,实体ID,IP地址,详情");

        // 写入数据行
        foreach (var log in logs)
        {
            var username = log.User?.Username ?? "未知";
            var actionDisplayName = GetActionDisplayName(log.Action);
            var details = EscapeCsvField(log.Details ?? "");

            var line = string.Join(",",
                EscapeCsvField(log.Id),
                log.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                EscapeCsvField(log.UserId),
                EscapeCsvField(username),
                EscapeCsvField(log.Action),
                EscapeCsvField(actionDisplayName),
                EscapeCsvField(log.EntityType),
                EscapeCsvField(log.EntityId ?? ""),
                EscapeCsvField(log.IpAddress ?? ""),
                details
            );

            await writer.WriteLineAsync(line);
        }

        await writer.FlushAsync();
        memoryStream.Position = 0;

        _logger.LogInformation("导出审计日志: {Count} 条记录", logs.Count());

        return memoryStream;
    }

    #endregion

    #region 日志清理

    /// <summary>
    /// 获取清理设置
    /// </summary>
    public async Task<AuditLogCleanupSettings> GetCleanupSettingsAsync()
    {
        var enabled = await _settingsService.GetSettingAsync(CleanupEnabledKey, true);
        var retentionDays = await _settingsService.GetSettingAsync(CleanupRetentionDaysKey, 90);
        var lastTimeStr = await _settingsService.GetSettingAsync<string?>(CleanupLastTimeKey, null);
        var lastCount = await _settingsService.GetSettingAsync<long?>(CleanupLastCountKey, null);

        DateTime? lastTime = null;
        if (!string.IsNullOrEmpty(lastTimeStr) && DateTime.TryParse(lastTimeStr, out var parsedTime))
        {
            lastTime = parsedTime;
        }

        return new AuditLogCleanupSettings(
            Enabled: enabled,
            RetentionDays: retentionDays,
            LastCleanupTime: lastTime,
            LastCleanupCount: lastCount
        );
    }

    /// <summary>
    /// 更新清理设置
    /// </summary>
    public async Task<AuditLogCleanupSettings> UpdateCleanupSettingsAsync(UpdateAuditCleanupSettingsRequest request)
    {
        if (request.Enabled.HasValue)
        {
            await _settingsService.SetSettingAsync(CleanupEnabledKey, request.Enabled.Value);
        }

        if (request.RetentionDays.HasValue)
        {
            if (request.RetentionDays.Value < 1)
            {
                throw new ArgumentException("保留天数至少为 1 天");
            }
            await _settingsService.SetSettingAsync(CleanupRetentionDaysKey, request.RetentionDays.Value);
        }

        return await GetCleanupSettingsAsync();
    }

    /// <summary>
    /// 执行日志清理
    /// </summary>
    public async Task<long> CleanupLogsAsync(int? retentionDays = null)
    {
        var settings = await GetCleanupSettingsAsync();
        var days = retentionDays ?? settings.RetentionDays;

        var cutoffDate = DateTime.UtcNow.AddDays(-days);
        var deletedCount = await _auditRepository.DeleteBeforeDateAsync(cutoffDate);

        // 更新清理记录
        await _settingsService.SetSettingAsync(CleanupLastTimeKey, DateTime.UtcNow.ToString("O"));
        await _settingsService.SetSettingAsync(CleanupLastCountKey, deletedCount);

        _logger.LogInformation(
            "审计日志清理完成: 删除 {Count} 条 {Days} 天前的日志",
            deletedCount, days);

        return deletedCount;
    }

    #endregion

    #region 私有方法

    /// <summary>
    /// 将实体映射为响应 DTO
    /// </summary>
    private static AuditLogResponse MapToResponse(AuditLog auditLog)
    {
        object? details = null;
        var result = "success";

        if (!string.IsNullOrEmpty(auditLog.Details))
        {
            try
            {
                var detailsDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(auditLog.Details);
                if (detailsDict != null)
                {
                    // 提取结果标记
                    if (detailsDict.TryGetValue("_result", out var resultElement))
                    {
                        result = resultElement.GetString() ?? "success";
                        detailsDict.Remove("_result");
                    }
                    details = detailsDict;
                }
            }
            catch
            {
                details = auditLog.Details;
            }
        }

        // 检查是否是失败操作
        if (auditLog.Action.EndsWith("_FAILED"))
        {
            result = "failure";
        }

        return new AuditLogResponse(
            Id: auditLog.Id,
            UserId: auditLog.UserId,
            Username: auditLog.User?.Username,
            Action: auditLog.Action,
            ActionDisplayName: GetActionDisplayName(auditLog.Action),
            EntityType: auditLog.EntityType,
            EntityId: auditLog.EntityId,
            Details: details,
            IpAddress: auditLog.IpAddress,
            UserAgent: auditLog.UserAgent,
            Result: result,
            CreatedAt: auditLog.CreatedAt
        );
    }

    /// <summary>
    /// 获取操作类型的显示名称
    /// </summary>
    private static string GetActionDisplayName(string action)
    {
        return ActionTypeMap.TryGetValue(action, out var info) ? info.DisplayName : action;
    }

    /// <summary>
    /// 转义 CSV 字段
    /// </summary>
    private static string EscapeCsvField(string field)
    {
        if (string.IsNullOrEmpty(field))
        {
            return "";
        }

        // 如果包含逗号、引号或换行符，需要用引号包裹并转义内部引号
        if (field.Contains(',') || field.Contains('"') || field.Contains('\n') || field.Contains('\r'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }

    #endregion
}

