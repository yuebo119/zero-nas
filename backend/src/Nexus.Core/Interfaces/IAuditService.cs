using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 审计日志服务接口
/// 提供审计日志的记录、查询、导出和清理功能
/// </summary>
public interface IAuditService
{
    // 取消令牌约定：查询、导出、清理这类「用户主动发起且可能耗时」的操作接受
    // CancellationToken（见下方查询/导出/清理区域）。Log* 写入方法刻意不接受：
    // 审计记录不能因为客户端断开就被丢弃，那是审计完整性的底线。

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

    /// <summary>
    /// 记录角色变更
    /// </summary>
    /// <param name="adminUserId">管理员用户 ID</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetUsername">目标用户名</param>
    /// <param name="oldRole">旧角色</param>
    /// <param name="newRole">新角色</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogRoleChangeAsync(string adminUserId, string targetUserId, string targetUsername, string oldRole, string newRole, string? ipAddress);

    /// <summary>
    /// 记录权限拒绝
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="attemptedAction">尝试的操作</param>
    /// <param name="resourceType">资源类型</param>
    /// <param name="resourceId">资源 ID</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogPermissionDeniedAsync(string userId, string attemptedAction, string? resourceType, string? resourceId, string? ipAddress);

    /// <summary>
    /// 记录配额变更
    /// </summary>
    /// <param name="adminUserId">管理员用户 ID</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetUsername">目标用户名</param>
    /// <param name="oldStorageLimit">旧存储限制</param>
    /// <param name="newStorageLimit">新存储限制</param>
    /// <param name="oldSingleFileLimit">旧单文件限制</param>
    /// <param name="newSingleFileLimit">新单文件限制</param>
    /// <param name="oldUnlimitedStorage">旧无限存储标志</param>
    /// <param name="newUnlimitedStorage">新无限存储标志</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogQuotaChangeAsync(string adminUserId, string targetUserId, string targetUsername, long? oldStorageLimit, long? newStorageLimit, long? oldSingleFileLimit, long? newSingleFileLimit, bool? oldUnlimitedStorage, bool? newUnlimitedStorage, string? ipAddress);

    /// <summary>
    /// 记录配额超限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="operationType">操作类型</param>
    /// <param name="requiredSpace">需要的空间</param>
    /// <param name="availableSpace">可用空间</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogQuotaExceededAsync(string userId, string operationType, long requiredSpace, long availableSpace, string? ipAddress);

    /// <summary>
    /// 记录配额警告
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="usagePercent">使用百分比</param>
    /// <param name="storageUsed">已用存储</param>
    /// <param name="storageLimit">存储限制</param>
    Task LogQuotaWarningAsync(string userId, double usagePercent, long storageUsed, long storageLimit);

    /// <summary>
    /// 记录文件夹权限授予
    /// </summary>
    /// <param name="grantorUserId">授权者用户 ID</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="folderName">文件夹名称</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetUsername">目标用户名</param>
    /// <param name="permission">权限</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogFolderPermissionGrantAsync(string grantorUserId, string folderId, string folderName, string targetUserId, string targetUsername, string permission, string? ipAddress);

    /// <summary>
    /// 记录文件夹权限撤销
    /// </summary>
    /// <param name="revokerUserId">撤销者用户 ID</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="folderName">文件夹名称</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetUsername">目标用户名</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogFolderPermissionRevokeAsync(string revokerUserId, string folderId, string folderName, string targetUserId, string targetUsername, string? ipAddress);

    /// <summary>
    /// 记录文件夹权限更新
    /// </summary>
    /// <param name="updaterUserId">更新者用户 ID</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="folderName">文件夹名称</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetUsername">目标用户名</param>
    /// <param name="oldPermission">旧权限</param>
    /// <param name="newPermission">新权限</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogFolderPermissionUpdateAsync(string updaterUserId, string folderId, string folderName, string targetUserId, string targetUsername, string oldPermission, string newPermission, string? ipAddress);

    /// <summary>
    /// 记录批量文件夹权限设置
    /// </summary>
    /// <param name="operatorUserId">操作者用户 ID</param>
    /// <param name="totalCount">总数</param>
    /// <param name="successCount">成功数</param>
    /// <param name="failedCount">失败数</param>
    /// <param name="ipAddress">IP 地址</param>
    Task LogFolderPermissionBatchAsync(string operatorUserId, int totalCount, int successCount, int failedCount, string? ipAddress);

    #endregion

    #region 日志查询

    /// <summary>
    /// 获取审计日志列表
    /// </summary>
    /// <param name="request">查询请求</param>
    /// <returns>日志列表响应</returns>
    Task<AuditLogListResponse> GetLogsAsync(GetAuditLogsRequest request, CancellationToken ct = default);

    /// <summary>
    /// 获取单条审计日志
    /// </summary>
    /// <param name="id">日志 ID</param>
    /// <returns>日志详情</returns>
    Task<AuditLogResponse?> GetLogByIdAsync(string id, CancellationToken ct = default);

    /// <summary>
    /// 获取审计日志统计信息
    /// </summary>
    /// <returns>统计信息</returns>
    Task<AuditLogStats> GetStatsAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取可用的操作类型列表
    /// </summary>
    /// <returns>操作类型列表</returns>
    Task<IEnumerable<ActionTypeInfo>> GetActionTypesAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取可用的实体类型列表
    /// </summary>
    /// <returns>实体类型列表</returns>
    Task<IEnumerable<string>> GetEntityTypesAsync(CancellationToken ct = default);

    #endregion

    #region 日志导出

    /// <summary>
    /// 导出审计日志为 CSV
    /// </summary>
    /// <param name="request">导出请求</param>
    /// <returns>CSV 内容流</returns>
    Task<Stream> ExportToCsvAsync(ExportAuditLogsRequest request, CancellationToken ct = default);

    #endregion

    #region 日志清理

    /// <summary>
    /// 获取清理设置
    /// </summary>
    /// <returns>清理设置</returns>
    Task<AuditLogCleanupSettings> GetCleanupSettingsAsync(CancellationToken ct = default);

    /// <summary>
    /// 更新清理设置
    /// </summary>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的设置</returns>
    Task<AuditLogCleanupSettings> UpdateCleanupSettingsAsync(UpdateAuditCleanupSettingsRequest request, CancellationToken ct = default);

    /// <summary>
    /// 执行日志清理
    /// </summary>
    /// <param name="retentionDays">保留天数（可选，不传则使用配置值）</param>
    /// <returns>清理的日志数量</returns>
    Task<long> CleanupLogsAsync(int? retentionDays = null, CancellationToken ct = default);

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

