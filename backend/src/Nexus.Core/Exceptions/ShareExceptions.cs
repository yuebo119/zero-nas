using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 分享相关异常基类
/// </summary>
public class ShareException(string errorCode, string message, int statusCode = 400, object? details = null) : NexusException(errorCode, message, statusCode, details)
{
}

/// <summary>
/// 分享链接已过期异常
/// </summary>
public class ShareLinkExpiredException(string? token = null) : ShareException(ErrorCodes.ShareLinkExpired, 
           "分享链接已过期", 
           410,
           token != null ? new { Token = token } : null)
{
}

/// <summary>
/// 分享需要密码异常
/// </summary>
public class SharePasswordRequiredException : ShareException
{
    public SharePasswordRequiredException()
        : base(ErrorCodes.SharePasswordRequired, "需要访问密码", 401)
    {
    }
}

/// <summary>
/// 分享已达最大下载次数异常
/// </summary>
public class ShareMaxDownloadsException(int maxDownloads) : ShareException(ErrorCodes.ShareMaxDownloads, 
           $"已达最大下载次数 ({maxDownloads})", 
           410,
           new { MaxDownloads = maxDownloads })
{
}

/// <summary>
/// 分享链接不存在异常
/// </summary>
public class ShareNotFoundException(string? token = null) : ShareException(ErrorCodes.ShareNotFound, 
           "分享链接不存在", 
           404,
           token != null ? new { Token = token } : null)
{
}

/// <summary>
/// 分享密码错误异常
/// </summary>
public class SharePasswordInvalidException : ShareException
{
    public SharePasswordInvalidException()
        : base(ErrorCodes.SharePasswordInvalid, "访问密码错误", 401)
    {
    }
}
