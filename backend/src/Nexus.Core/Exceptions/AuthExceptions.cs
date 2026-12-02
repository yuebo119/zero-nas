using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 认证相关异常基类
/// </summary>
public class AuthException(string errorCode, string message, int statusCode = 401, object? details = null) : NexusException(errorCode, message, statusCode, details)
{
}

/// <summary>
/// 无效凭据异常
/// </summary>
public class InvalidCredentialsException(string message = "用户名或密码错误") : AuthException(ErrorCodes.AuthInvalidCredentials, message, 401)
{
}

/// <summary>
/// Token 过期异常
/// </summary>
public class TokenExpiredException(string message = "Token 已过期") : AuthException(ErrorCodes.AuthTokenExpired, message, 401)
{
}

/// <summary>
/// 账号锁定异常
/// </summary>
public class AccountLockedException(string message = "账号已锁定，请稍后再试") : AuthException(ErrorCodes.AuthAccountLocked, message, 403)
{
}

/// <summary>
/// 用户名已存在异常
/// </summary>
public class UsernameExistsException(string message = "用户名已存在") : AuthException(ErrorCodes.AuthUsernameExists, message, 409)
{
}

/// <summary>
/// 邮箱已存在异常
/// </summary>
public class EmailExistsException(string message = "邮箱已被注册") : AuthException(ErrorCodes.AuthEmailExists, message, 409)
{
}

/// <summary>
/// 密码强度不足异常
/// </summary>
public class WeakPasswordException(string message = "密码强度不足，需要至少8个字符，包含大小写字母和数字") : AuthException(ErrorCodes.AuthWeakPassword, message, 400)
{
}

/// <summary>
/// 未授权访问异常
/// </summary>
public class UnauthorizedException(string message = "未授权访问") : AuthException(ErrorCodes.AuthUnauthorized, message, 401)
{
}

/// <summary>
/// 需要两步验证异常。
/// 密码校验已通过，但不签发任何令牌：客户端必须带上 twoFactorCode 重新登录。
/// </summary>
public class TwoFactorRequiredException(string message = "该账号已启用两步验证，请输入验证码")
    : AuthException(ErrorCodes.AuthTwoFactorRequired, message, 401,
        new { twoFactorRequired = true })
{
}

/// <summary>
/// 两步验证码无效异常
/// </summary>
public class TwoFactorInvalidException(string message = "两步验证码无效")
    : AuthException(ErrorCodes.AuthTwoFactorInvalid, message, 401)
{
}

/// <summary>
/// 登录失败次数达到阈值，需要先完成验证码。
/// </summary>
public class CaptchaRequiredException(string message = "请输入验证码后继续登录")
    : AuthException(ErrorCodes.AuthCaptchaRequired, message, 401, new { captchaRequired = true })
{
}

/// <summary>
/// 验证码错误、过期或已被使用。
/// </summary>
public class CaptchaInvalidException(string message = "验证码错误或已过期")
    : AuthException(ErrorCodes.AuthCaptchaInvalid, message, 401)
{
}

/// <summary>
/// 管理员已关闭自助注册
/// </summary>
public class RegistrationDisabledException(string message = "系统已关闭用户注册")
    : AuthException(ErrorCodes.AuthRegistrationDisabled, message, 403)
{
}
