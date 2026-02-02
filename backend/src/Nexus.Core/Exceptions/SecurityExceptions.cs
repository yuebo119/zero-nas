using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 安全相关异常基类
/// </summary>
public class SecurityException : NexusException
{
    public SecurityException(string errorCode, string message, int statusCode = 400, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 目录遍历攻击检测异常
/// </summary>
public class PathTraversalException : SecurityException
{
    public PathTraversalException(string? path = null)
        : base(ErrorCodes.PathTraversalDetected, 
               path != null ? $"检测到目录遍历攻击: {path}" : "检测到目录遍历攻击", 
               400)
    {
    }
}

/// <summary>
/// 权限拒绝异常
/// </summary>
public class PermissionDeniedException : SecurityException
{
    public PermissionDeniedException(string? resource = null)
        : base(ErrorCodes.PermissionDenied, 
               resource != null ? $"权限不足，无法访问: {resource}" : "权限不足", 
               403)
    {
    }
}
