using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 用户相关异常基类
/// </summary>
public class UserException : NexusException
{
    public UserException(string errorCode, string message, int statusCode = 400, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 用户不存在异常
/// </summary>
public class UserNotFoundException : UserException
{
    public UserNotFoundException(string message = "用户不存在")
        : base(ErrorCodes.UserNotFound, message, 404)
    {
    }
}

/// <summary>
/// 存储配额超限异常
/// </summary>
public class StorageQuotaExceededException : UserException
{
    public StorageQuotaExceededException(string message = "存储空间不足")
        : base(ErrorCodes.StorageQuotaExceeded, message, 507)
    {
    }

    public StorageQuotaExceededException(long required, long available)
        : base(ErrorCodes.StorageQuotaExceeded, 
            $"存储空间不足，需要 {FormatSize(required)}，可用 {FormatSize(available)}", 
            507,
            new { Required = required, Available = available })
    {
    }

    private static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        int order = 0;
        double size = bytes;
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {sizes[order]}";
    }
}

/// <summary>
/// 无法删除自己异常
/// </summary>
public class CannotDeleteSelfException : UserException
{
    public CannotDeleteSelfException(string message = "无法删除自己的账号")
        : base(ErrorCodes.PermissionDenied, message, 400)
    {
    }
}

/// <summary>
/// 无法修改自己角色异常
/// </summary>
public class CannotChangeOwnRoleException : UserException
{
    public CannotChangeOwnRoleException(string message = "无法修改自己的角色")
        : base(ErrorCodes.PermissionDenied, message, 400)
    {
    }
}

/// <summary>
/// 无效角色异常
/// </summary>
public class InvalidRoleException : UserException
{
    public InvalidRoleException(string role)
        : base(ErrorCodes.InvalidRole, $"无效的角色: {role}，有效角色为 admin 或 user", 400)
    {
    }
}

/// <summary>
/// 无效配额异常
/// </summary>
public class InvalidQuotaException : UserException
{
    public InvalidQuotaException(string message = "配额值无效，必须大于 0")
        : base(ErrorCodes.InvalidQuota, message, 400)
    {
    }
}

/// <summary>
/// 无效语言偏好异常
/// </summary>
public class InvalidLocaleException : UserException
{
    public InvalidLocaleException(string locale, string[] supportedLocales)
        : base(ErrorCodes.InvalidLocale,
            $"不支持的语言: {locale}，支持的语言: {string.Join(", ", supportedLocales)}",
            400,
            new { Locale = locale, SupportedLocales = supportedLocales })
    {
    }
}
