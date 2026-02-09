using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 权限相关异常基类
/// </summary>
public class PermissionException : NexusException
{
    public PermissionException(string errorCode, string message, int statusCode = 403, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 功能权限拒绝异常
/// 当用户没有执行某功能的权限时抛出
/// </summary>
public class FeaturePermissionDeniedException : PermissionException
{
    public FeaturePermissionDeniedException(string? feature = null)
        : base(ErrorCodes.PermissionDenied,
               feature != null ? $"权限不足，无法访问功能: {feature}" : "权限不足",
               403)
    {
    }

    public FeaturePermissionDeniedException(string userId, string feature)
        : base(ErrorCodes.PermissionDenied,
               $"用户 {userId} 没有访问功能 {feature} 的权限",
               403,
               new { UserId = userId, Feature = feature })
    {
    }
}

/// <summary>
/// 资源权限拒绝异常
/// 当用户没有访问某资源的权限时抛出
/// </summary>
public class ResourcePermissionDeniedException : PermissionException
{
    public ResourcePermissionDeniedException(string? resourceId = null)
        : base(ErrorCodes.ResourcePermissionDenied,
               resourceId != null ? $"权限不足，无法访问资源: {resourceId}" : "资源访问权限不足",
               403)
    {
    }

    public ResourcePermissionDeniedException(string userId, string resourceId, string operation)
        : base(ErrorCodes.ResourcePermissionDenied,
               $"用户 {userId} 没有对资源 {resourceId} 执行 {operation} 操作的权限",
               403,
               new { UserId = userId, ResourceId = resourceId, Operation = operation })
    {
    }
}

/// <summary>
/// 文件夹不存在异常
/// </summary>
public class FolderNotFoundException : PermissionException
{
    public FolderNotFoundException(string folderId)
        : base(ErrorCodes.FolderNotFound,
               $"文件夹不存在: {folderId}",
               404,
               new { FolderId = folderId })
    {
    }
}

/// <summary>
/// 非文件夹所有者异常
/// 当用户尝试管理不属于自己的文件夹权限时抛出
/// </summary>
public class NotFolderOwnerException : PermissionException
{
    public NotFolderOwnerException(string folderId)
        : base(ErrorCodes.NotFolderOwner,
               $"您不是文件夹 {folderId} 的所有者，无法管理其权限",
               403,
               new { FolderId = folderId })
    {
    }
}

/// <summary>
/// 无法撤销所有者权限异常
/// 当尝试撤销资源所有者的权限时抛出
/// </summary>
public class CannotRevokeOwnerPermissionException : PermissionException
{
    public CannotRevokeOwnerPermissionException(string resourceId)
        : base(ErrorCodes.CannotRevokeOwnerPermission,
               $"无法撤销资源 {resourceId} 所有者的权限",
               400,
               new { ResourceId = resourceId })
    {
    }
}

/// <summary>
/// 无法为自己设置权限异常
/// 当用户尝试为自己设置文件夹权限时抛出
/// </summary>
public class CannotSetPermissionForSelfException : PermissionException
{
    public CannotSetPermissionForSelfException()
        : base(ErrorCodes.CannotSetPermissionForSelf,
               "无法为自己设置文件夹权限",
               400)
    {
    }
}


#region 配额相关异常

/// <summary>
/// 配额相关异常基类
/// </summary>
public class QuotaException : NexusException
{
    public QuotaException(string errorCode, string message, int statusCode = 413, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 单文件大小超限异常
/// 当文件大小超过单文件限制时抛出
/// </summary>
public class SingleFileLimitExceededException : QuotaException
{
    public SingleFileLimitExceededException(long fileSize, long maxAllowedSize)
        : base(ErrorCodes.SingleFileLimitExceeded,
               $"文件大小 {fileSize} 字节超过限制 {maxAllowedSize} 字节",
               413,
               new { FileSize = fileSize, MaxAllowedSize = maxAllowedSize })
    {
    }
}

/// <summary>
/// 无效配额值异常
/// 当配额值无效时抛出（必须为正数或 -1）
/// </summary>
public class InvalidQuotaValueException : QuotaException
{
    public InvalidQuotaValueException(string fieldName, long value)
        : base(ErrorCodes.InvalidQuotaValue,
               $"配额值无效: {fieldName} = {value}，必须为正数或 -1（无限）",
               400,
               new { FieldName = fieldName, Value = value })
    {
    }
}

/// <summary>
/// 配额记录不存在异常
/// </summary>
public class QuotaNotFoundException : QuotaException
{
    public QuotaNotFoundException(string userId)
        : base(ErrorCodes.QuotaNotFound,
               $"用户配额记录不存在: {userId}",
               404,
               new { UserId = userId })
    {
    }
}

/// <summary>
/// 无法将配额设置为低于当前使用量异常
/// </summary>
public class CannotReduceQuotaBelowUsedException : QuotaException
{
    public CannotReduceQuotaBelowUsedException(long newLimit, long currentUsed)
        : base(ErrorCodes.CannotReduceQuotaBelowUsed,
               $"无法将配额设置为 {newLimit} 字节，当前已使用 {currentUsed} 字节",
               400,
               new { NewLimit = newLimit, CurrentUsed = currentUsed })
    {
    }
}

#endregion
