using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 认证相关异常基类
/// </summary>
public class AuthException : NexusException
{
    public AuthException(string errorCode, string message, int statusCode = 401, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 无效凭据异常
/// </summary>
public class InvalidCredentialsException : AuthException
{
    public InvalidCredentialsException(string message = "用户名或密码错误")
        : base(ErrorCodes.AuthInvalidCredentials, message, 401)
    {
    }
}

/// <summary>
/// Token 过期异常
/// </summary>
public class TokenExpiredException : AuthException
{
    public TokenExpiredException(string message = "Token 已过期")
        : base(ErrorCodes.AuthTokenExpired, message, 401)
    {
    }
}

/// <summary>
/// 账号锁定异常
/// </summary>
public class AccountLockedException : AuthException
{
    public AccountLockedException(string message = "账号已锁定，请稍后再试")
        : base(ErrorCodes.AuthAccountLocked, message, 403)
    {
    }
}

/// <summary>
/// 用户名已存在异常
/// </summary>
public class UsernameExistsException : AuthException
{
    public UsernameExistsException(string message = "用户名已存在")
        : base(ErrorCodes.AuthUsernameExists, message, 409)
    {
    }
}

/// <summary>
/// 邮箱已存在异常
/// </summary>
public class EmailExistsException : AuthException
{
    public EmailExistsException(string message = "邮箱已被注册")
        : base(ErrorCodes.AuthEmailExists, message, 409)
    {
    }
}

/// <summary>
/// 密码强度不足异常
/// </summary>
public class WeakPasswordException : AuthException
{
    public WeakPasswordException(string message = "密码强度不足，需要至少8个字符，包含大小写字母和数字")
        : base(ErrorCodes.AuthWeakPassword, message, 400)
    {
    }
}

/// <summary>
/// 未授权访问异常
/// </summary>
public class UnauthorizedException : AuthException
{
    public UnauthorizedException(string message = "未授权访问")
        : base(ErrorCodes.AuthUnauthorized, message, 401)
    {
    }
}
