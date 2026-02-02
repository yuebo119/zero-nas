namespace Nexus.Shared.Constants;

/// <summary>
/// 系统错误码常量定义
/// </summary>
public static class ErrorCodes
{
    // 认证相关错误码 (AUTH_*)
    public const string AuthInvalidCredentials = "AUTH_INVALID_CREDENTIALS";
    public const string AuthTokenExpired = "AUTH_TOKEN_EXPIRED";
    public const string AuthAccountLocked = "AUTH_ACCOUNT_LOCKED";
    public const string AuthUsernameExists = "AUTH_USERNAME_EXISTS";
    public const string AuthEmailExists = "AUTH_EMAIL_EXISTS";
    public const string AuthWeakPassword = "AUTH_WEAK_PASSWORD";
    public const string AuthUnauthorized = "AUTH_UNAUTHORIZED";

    // 文件相关错误码 (FILE_*)
    public const string FileNotFound = "FILE_NOT_FOUND";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";

    // 存储相关错误码 (STORAGE_*)
    public const string StorageQuotaExceeded = "STORAGE_QUOTA_EXCEEDED";

    // 权限相关错误码 (PERMISSION_*)
    public const string PermissionDenied = "PERMISSION_DENIED";

    // 安全相关错误码 (PATH_*)
    public const string PathTraversalDetected = "PATH_TRAVERSAL_DETECTED";

    // 分享相关错误码 (SHARE_*)
    public const string ShareLinkExpired = "SHARE_LINK_EXPIRED";
    public const string SharePasswordRequired = "SHARE_PASSWORD_REQUIRED";
    public const string ShareMaxDownloads = "SHARE_MAX_DOWNLOADS";
    public const string ShareNotFound = "SHARE_NOT_FOUND";
    public const string SharePasswordInvalid = "SHARE_PASSWORD_INVALID";

    // 用户相关错误码 (USER_*)
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string InvalidRole = "USER_INVALID_ROLE";
    public const string InvalidQuota = "USER_INVALID_QUOTA";

    // 系统错误码 (INTERNAL_*)
    public const string InternalError = "INTERNAL_ERROR";
}
