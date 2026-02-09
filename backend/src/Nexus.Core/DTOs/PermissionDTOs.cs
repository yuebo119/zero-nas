using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

#region 配额相关 DTO

/// <summary>
/// 用户配额信息 DTO
/// 包含用户的存储配额详细信息
/// </summary>
/// <param name="UserId">用户 ID</param>
/// <param name="StorageLimit">存储配额限制（字节），-1 表示无限</param>
/// <param name="StorageUsed">已使用存储空间（字节）</param>
/// <param name="StorageAvailable">可用存储空间（字节）</param>
/// <param name="UsagePercent">使用百分比（0-100）</param>
/// <param name="SingleFileLimit">单文件大小限制（字节），-1 表示无限</param>
/// <param name="FileCountLimit">文件数量限制，null 表示无限</param>
/// <param name="UnlimitedStorage">是否为无限存储</param>
/// <param name="LastCalculatedAt">最后计算时间</param>
public record UserQuotaDto(
    string UserId,
    long StorageLimit,
    long StorageUsed,
    long StorageAvailable,
    double UsagePercent,
    long SingleFileLimit,
    int? FileCountLimit,
    bool UnlimitedStorage,
    DateTime? LastCalculatedAt
);

/// <summary>
/// 配额检查结果
/// 用于上传预检查和配额验证
/// </summary>
/// <param name="IsAllowed">是否允许操作</param>
/// <param name="ErrorCode">错误码（如果不允许）</param>
/// <param name="ErrorMessage">错误消息（如果不允许）</param>
/// <param name="RequiredSpace">所需空间（字节）</param>
/// <param name="AvailableSpace">可用空间（字节）</param>
/// <param name="MaxAllowedSize">允许的最大文件大小（字节）</param>
public record QuotaCheckResult(
    bool IsAllowed,
    string? ErrorCode,
    string? ErrorMessage,
    long? RequiredSpace,
    long? AvailableSpace,
    long? MaxAllowedSize
)
{
    /// <summary>
    /// 创建允许操作的结果
    /// </summary>
    public static QuotaCheckResult Allowed(long? availableSpace = null, long? maxAllowedSize = null) => new(
        IsAllowed: true,
        ErrorCode: null,
        ErrorMessage: null,
        RequiredSpace: null,
        AvailableSpace: availableSpace,
        MaxAllowedSize: maxAllowedSize
    );

    /// <summary>
    /// 创建存储配额不足的结果
    /// </summary>
    public static QuotaCheckResult StorageQuotaExceeded(long requiredSpace, long availableSpace) => new(
        IsAllowed: false,
        ErrorCode: "QUOTA_001",
        ErrorMessage: "存储配额不足",
        RequiredSpace: requiredSpace,
        AvailableSpace: availableSpace,
        MaxAllowedSize: null
    );

    /// <summary>
    /// 创建单文件大小超限的结果
    /// </summary>
    public static QuotaCheckResult SingleFileLimitExceeded(long fileSize, long maxAllowedSize) => new(
        IsAllowed: false,
        ErrorCode: "QUOTA_002",
        ErrorMessage: "单文件大小超过限制",
        RequiredSpace: fileSize,
        AvailableSpace: null,
        MaxAllowedSize: maxAllowedSize
    );
}

/// <summary>
/// 更新用户配额请求（扩展版）
/// 用于管理员更新用户配额设置
/// </summary>
/// <param name="StorageLimit">存储配额限制（字节），-1 表示无限</param>
/// <param name="SingleFileLimit">单文件大小限制（字节），-1 表示无限</param>
/// <param name="FileCountLimit">文件数量限制，null 表示无限</param>
/// <param name="UnlimitedStorage">是否启用无限存储</param>
public record UpdateUserQuotaRequest(
    long? StorageLimit = null,
    long? SingleFileLimit = null,
    int? FileCountLimit = null,
    bool? UnlimitedStorage = null
);

/// <summary>
/// 存储使用趋势 DTO
/// 用于展示用户存储使用历史
/// </summary>
/// <param name="Date">记录日期</param>
/// <param name="StorageUsed">当日存储使用量（字节）</param>
public record StorageUsageTrendDto(
    DateTime Date,
    long StorageUsed
);

/// <summary>
/// 系统配额统计 DTO
/// 用于管理员查看系统整体配额使用情况
/// </summary>
/// <param name="TotalUsers">总用户数</param>
/// <param name="TotalStorageAllocated">已分配的总存储配额（字节）</param>
/// <param name="TotalStorageUsed">已使用的总存储空间（字节）</param>
/// <param name="AverageUsagePercent">平均使用百分比</param>
/// <param name="UsersNearLimit">接近配额限制的用户数（>80%）</param>
/// <param name="UsersAtLimit">达到配额限制的用户数（>95%）</param>
/// <param name="UnlimitedStorageUsers">无限存储用户数</param>
/// <param name="UsersByRole">按角色统计的用户数</param>
public record SystemQuotaStatsDto(
    int TotalUsers,
    long TotalStorageAllocated,
    long TotalStorageUsed,
    double AverageUsagePercent,
    int UsersNearLimit,
    int UsersAtLimit,
    int UnlimitedStorageUsers,
    Dictionary<string, int> UsersByRole
);

#endregion

#region 权限相关 DTO

/// <summary>
/// 文件夹权限 DTO
/// 用于展示文件夹的权限设置
/// </summary>
/// <param name="FolderId">文件夹 ID</param>
/// <param name="FolderName">文件夹名称</param>
/// <param name="UserId">被授权用户 ID</param>
/// <param name="Username">被授权用户名</param>
/// <param name="Permission">权限级别</param>
/// <param name="GrantedBy">授权者用户 ID</param>
/// <param name="GrantedByUsername">授权者用户名</param>
/// <param name="CreatedAt">授权时间</param>
public record FolderPermissionDto(
    string FolderId,
    string FolderName,
    string UserId,
    string Username,
    ResourcePermission Permission,
    string GrantedBy,
    string? GrantedByUsername,
    DateTime CreatedAt
);

/// <summary>
/// 设置文件夹权限请求
/// 用于为单个用户设置文件夹权限
/// </summary>
/// <param name="UserId">目标用户 ID</param>
/// <param name="Permission">要授予的权限</param>
public record SetFolderPermissionRequest(
    string UserId,
    ResourcePermission Permission
);

/// <summary>
/// 批量设置文件夹权限请求项
/// 用于批量权限设置操作
/// </summary>
/// <param name="FolderId">文件夹 ID</param>
/// <param name="UserId">目标用户 ID</param>
/// <param name="Permission">要授予的权限</param>
public record FolderPermissionRequest(
    string FolderId,
    string UserId,
    ResourcePermission Permission
);

/// <summary>
/// 批量设置文件夹权限请求
/// </summary>
/// <param name="Permissions">权限设置列表</param>
public record BatchSetFolderPermissionsRequest(
    List<FolderPermissionRequest> Permissions
);

/// <summary>
/// 用户权限信息 DTO
/// 用于登录响应中返回用户的完整权限信息
/// </summary>
/// <param name="UserId">用户 ID</param>
/// <param name="Role">用户角色</param>
/// <param name="FeaturePermissions">功能权限（位标志值）</param>
/// <param name="FeaturePermissionList">功能权限列表（字符串形式）</param>
/// <param name="Quota">配额信息</param>
public record UserPermissionInfoDto(
    string UserId,
    UserRole Role,
    long FeaturePermissions,
    List<string> FeaturePermissionList,
    UserQuotaDto Quota
);

#endregion

#region 角色相关 DTO

/// <summary>
/// 角色默认配额设置
/// 定义每个角色的默认配额值
/// </summary>
/// <param name="StorageLimit">默认存储配额（字节），-1 表示无限</param>
/// <param name="SingleFileLimit">默认单文件限制（字节），-1 表示无限</param>
/// <param name="FileCountLimit">默认文件数量限制，null 表示无限</param>
/// <param name="UnlimitedStorage">是否默认无限存储</param>
public record RoleQuotaDefaults(
    long StorageLimit,
    long SingleFileLimit,
    int? FileCountLimit,
    bool UnlimitedStorage
)
{
    /// <summary>
    /// Admin 角色默认配额：无限存储
    /// </summary>
    public static RoleQuotaDefaults Admin => new(
        StorageLimit: -1,
        SingleFileLimit: -1,
        FileCountLimit: null,
        UnlimitedStorage: true
    );

    /// <summary>
    /// Power 角色默认配额：500GB 存储，10GB 单文件
    /// </summary>
    public static RoleQuotaDefaults Power => new(
        StorageLimit: 500L * 1024 * 1024 * 1024,  // 500GB
        SingleFileLimit: 10L * 1024 * 1024 * 1024, // 10GB
        FileCountLimit: null,
        UnlimitedStorage: false
    );

    /// <summary>
    /// User 角色默认配额：100GB 存储，2GB 单文件
    /// </summary>
    public static RoleQuotaDefaults User => new(
        StorageLimit: 100L * 1024 * 1024 * 1024,  // 100GB
        SingleFileLimit: 2L * 1024 * 1024 * 1024,  // 2GB
        FileCountLimit: null,
        UnlimitedStorage: false
    );

    /// <summary>
    /// Guest 角色默认配额：1GB 存储，100MB 单文件
    /// </summary>
    public static RoleQuotaDefaults Guest => new(
        StorageLimit: 1L * 1024 * 1024 * 1024,    // 1GB
        SingleFileLimit: 100L * 1024 * 1024,       // 100MB
        FileCountLimit: null,
        UnlimitedStorage: false
    );

    /// <summary>
    /// 根据角色获取默认配额
    /// </summary>
    public static RoleQuotaDefaults GetByRole(UserRole role) => role switch
    {
        UserRole.Admin => Admin,
        UserRole.Power => Power,
        UserRole.User => User,
        UserRole.Guest => Guest,
        _ => User // 默认使用 User 配额
    };
}

/// <summary>
/// 角色定义 DTO
/// 用于展示角色的完整定义信息
/// </summary>
/// <param name="Id">角色 ID</param>
/// <param name="Name">角色名称（英文）</param>
/// <param name="DisplayName">角色显示名称（中文）</param>
/// <param name="Description">角色描述</param>
/// <param name="Permissions">功能权限（位标志值）</param>
/// <param name="PermissionList">功能权限列表（字符串形式）</param>
/// <param name="DefaultStorageLimit">默认存储配额（字节）</param>
/// <param name="DefaultSingleFileLimit">默认单文件限制（字节）</param>
/// <param name="IsSystem">是否为系统内置角色</param>
/// <param name="CreatedAt">创建时间</param>
/// <param name="UpdatedAt">更新时间</param>
public record RoleDefinitionDto(
    string Id,
    string Name,
    string DisplayName,
    string? Description,
    long Permissions,
    List<string> PermissionList,
    long DefaultStorageLimit,
    long DefaultSingleFileLimit,
    bool IsSystem,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

/// <summary>
/// 更新角色请求
/// 用于管理员更新角色定义
/// </summary>
/// <param name="DisplayName">角色显示名称</param>
/// <param name="Description">角色描述</param>
/// <param name="Permissions">功能权限（位标志值）</param>
/// <param name="DefaultStorageLimit">默认存储配额（字节）</param>
/// <param name="DefaultSingleFileLimit">默认单文件限制（字节）</param>
public record UpdateRoleRequest(
    string? DisplayName = null,
    string? Description = null,
    long? Permissions = null,
    long? DefaultStorageLimit = null,
    long? DefaultSingleFileLimit = null
);

#endregion

#region 权限检查相关 DTO

/// <summary>
/// 功能权限检查请求
/// </summary>
/// <param name="Permission">要检查的权限</param>
public record CheckFeaturePermissionRequest(
    string Permission
);

/// <summary>
/// 资源权限检查请求
/// </summary>
/// <param name="ResourceId">资源 ID</param>
/// <param name="Permission">要检查的权限</param>
public record CheckResourcePermissionRequest(
    string ResourceId,
    ResourcePermission Permission
);

/// <summary>
/// 权限检查结果
/// </summary>
/// <param name="HasPermission">是否拥有权限</param>
/// <param name="Permission">检查的权限</param>
/// <param name="ResourceId">资源 ID（如果是资源权限检查）</param>
public record PermissionCheckResult(
    bool HasPermission,
    string Permission,
    string? ResourceId = null
);

#endregion

#region 配额预检查相关 DTO

/// <summary>
/// 上传预检查请求
/// </summary>
/// <param name="FileSize">文件大小（字节）</param>
/// <param name="FileName">文件名（可选，用于日志）</param>
public record PreCheckUploadRequest(
    long FileSize,
    string? FileName = null
);

/// <summary>
/// 批量上传预检查请求
/// </summary>
/// <param name="Files">文件列表</param>
public record BatchPreCheckUploadRequest(
    List<PreCheckUploadFileInfo> Files
);

/// <summary>
/// 预检查文件信息
/// </summary>
/// <param name="FileName">文件名</param>
/// <param name="FileSize">文件大小（字节）</param>
public record PreCheckUploadFileInfo(
    string FileName,
    long FileSize
);

/// <summary>
/// 批量上传预检查结果
/// </summary>
/// <param name="IsAllowed">是否允许所有文件上传</param>
/// <param name="TotalSize">总文件大小（字节）</param>
/// <param name="AvailableSpace">可用空间（字节）</param>
/// <param name="Results">每个文件的检查结果</param>
public record BatchPreCheckUploadResult(
    bool IsAllowed,
    long TotalSize,
    long AvailableSpace,
    List<FilePreCheckResult> Results
);

/// <summary>
/// 单个文件预检查结果
/// </summary>
/// <param name="FileName">文件名</param>
/// <param name="FileSize">文件大小（字节）</param>
/// <param name="IsAllowed">是否允许上传</param>
/// <param name="ErrorCode">错误码（如果不允许）</param>
/// <param name="ErrorMessage">错误消息（如果不允许）</param>
public record FilePreCheckResult(
    string FileName,
    long FileSize,
    bool IsAllowed,
    string? ErrorCode,
    string? ErrorMessage
);

#endregion
