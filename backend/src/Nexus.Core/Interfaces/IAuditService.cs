using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 审计日志服务接口
/// 提供审计日志的记录、查询、导出和清理功能
/// </summary>
public interface IAuditService
{
    #region 日志记录

    /// <summary>
    /// 记录审计日志
    /// </summary>
    /// <param name="request">创建日志请求</param>
    /// <returns>创建的日志 ID</returns>
    Task<string> LogAsync(CreateAuditLogRequest request);

    /// <summary>
    /// 记录用户登录
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="username">用户名</param>
    /// <param name="success">是否成功</param>
    /// <param name="ipAddress">IP 地址</param>
    /// <param name="userAgent">User-Agent</param>
    /// <param name="failureReason">失败原因</param>
    Task LogLoginAsync(string userId, string username, bool success, string? ipAddress, string? userAgent, string? failureReason = null);

    /// <summary>
    /// 记录用户登出
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogLogoutAsync(string userId, string? ipAddress);

    /// <summary>
    /// 记录文件操作
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="action">操作类型</param>
    /// <param name="fileId">文件 ID</param>
    /// <param name="fileName">文件名</param>
    /// <param name="details">详情</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogFileOperationAsync(string userId, string action, string fileId, string fileName, object? details, string? ipAddress);

    /// <summary>
    /// 记录设置变更
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="settingKey">设置键</param>
    /// <param name="oldValue">旧值</param>
    /// <param name="newValue">新值</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogSettingChangeAsync(string userId, string settingKey, object? oldValue, object? newValue, string? ipAddress);

    /// <summary>
    /// 记录用户管理操作
    /// </summary>
    /// <param name="adminUserId">管理员用户 ID</param>
    /// <param name="action">操作类型</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="details">详情</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogUserManagementAsync(string adminUserId, string action, string targetUserId, object? details, string? ipAddress);

    #endregion

    #region 日志查询

    /// <summary>
    /// 获取审计日志列表
    /// </summary>
    /// <param name="request">查询请求</param>
    /// <returns>日志列表响应</returns>
    Task<AuditLogListResponse> GetLogsAsync(GetAuditLogsRequest request);

    /// <summary>
    /// 获取单条审计日志
    /// </summary>
    /// <param name="id">日志 ID</param>
    /// <returns>日志详情</returns>
    Task<AuditLogResponse?> GetLogByIdAsync(string id);

    /// <summary>
    /// 获取审计日志统计信息
    /// </summary>
    /// <returns>统计信息</returns>
    Task<AuditLogStats> GetStatsAsync();

    /// <summary>
    /// 获取可用的操作类型列表
    /// </summary>
    /// <returns>操作类型列表</returns>
    Task<IEnumerable<ActionTypeInfo>> GetActionTypesAsync();

    /// <summary>
    /// 获取可用的实体类型列表
    /// </summary>
    /// <returns>实体类型列表</returns>
    Task<IEnumerable<string>> GetEntityTypesAsync();

    #endregion

    #region 日志导出

    /// <summary>
    /// 导出审计日志为 CSV
    /// </summary>
    /// <param name="request">导出请求</param>
    /// <returns>CSV 内容流</returns>
    Task<Stream> ExportToCsvAsync(ExportAuditLogsRequest request);

    #endregion

    #region 日志清理

    /// <summary>
    /// 获取清理设置
    /// </summary>
    /// <returns>清理设置</returns>
    Task<AuditLogCleanupSettings> GetCleanupSettingsAsync();

    /// <summary>
    /// 更新清理设置
    /// </summary>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的设置</returns>
    Task<AuditLogCleanupSettings> UpdateCleanupSettingsAsync(UpdateAuditCleanupSettingsRequest request);

    /// <summary>
    /// 执行日志清理
    /// </summary>
    /// <param name="retentionDays">保留天数（可选，不传则使用配置值）</param>
    /// <returns>清理的日志数量</returns>
    Task<long> CleanupLogsAsync(int? retentionDays = null);

    #endregion
}

/// <summary>
/// 操作类型信息
/// </summary>
public record ActionTypeInfo(
    /// <summary>
    /// 操作类型代码
    /// </summary>
    string Code,
    
    /// <summary>
    /// 显示名称
    /// </summary>
    string DisplayName,
    
    /// <summary>
    /// 分类
    /// </summary>
    string Category
);

