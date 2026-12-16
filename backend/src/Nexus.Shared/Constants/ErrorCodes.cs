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
    /// <summary>密码正确但账号启用了两步验证，需要客户端补传验证码</summary>
    public const string AuthTwoFactorRequired = "AUTH_2FA_REQUIRED";
    /// <summary>两步验证码无效（TOTP 错误或备份码已用）</summary>
    public const string AuthTwoFactorInvalid = "AUTH_2FA_INVALID";
    /// <summary>登录失败次数达到阈值，需要验证码</summary>
    public const string AuthCaptchaRequired = "AUTH_CAPTCHA_REQUIRED";
    /// <summary>验证码错误、过期或已消费</summary>
    public const string AuthCaptchaInvalid = "AUTH_CAPTCHA_INVALID";

    /// <summary>管理员已关闭自助注册</summary>
    public const string AuthRegistrationDisabled = "AUTH_REGISTRATION_DISABLED";

    // 文件相关错误码 (FILE_*)
    public const string FileNotFound = "FILE_NOT_FOUND";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
    /// <summary>回收站恢复被同名活跃文件阻塞</summary>
    public const string FileRestoreConflict = "FILE_RESTORE_CONFLICT";

    // 存储相关错误码 (STORAGE_*)
    public const string StorageQuotaExceeded = "STORAGE_QUOTA_EXCEEDED";

    // 配额相关错误码 (QUOTA_*)
    public const string SingleFileLimitExceeded = "QUOTA_SINGLE_FILE_LIMIT_EXCEEDED";
    public const string InvalidQuotaValue = "QUOTA_INVALID_VALUE";
    public const string QuotaNotFound = "QUOTA_NOT_FOUND";
    public const string CannotReduceQuotaBelowUsed = "QUOTA_CANNOT_REDUCE_BELOW_USED";

    // 权限相关错误码 (PERMISSION_*)
    public const string PermissionDenied = "PERMISSION_DENIED";
    public const string ResourcePermissionDenied = "RESOURCE_PERMISSION_DENIED";
    public const string CannotModifyOwnRole = "CANNOT_MODIFY_OWN_ROLE";
    public const string CannotRevokeOwnerPermission = "CANNOT_REVOKE_OWNER_PERMISSION";
    public const string FolderNotFound = "FOLDER_NOT_FOUND";
    public const string NotFolderOwner = "NOT_FOLDER_OWNER";
    public const string CannotSetPermissionForSelf = "CANNOT_SET_PERMISSION_FOR_SELF";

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
    public const string InvalidLocale = "USER_INVALID_LOCALE";

    // 终端相关错误码 (TERM_*)
    /// <summary>容器未运行，无法创建终端会话 (400)</summary>
    public const string TermContainerNotRunning = "TERM_001";
    /// <summary>Docker 服务不可用 (503)</summary>
    public const string TermDockerUnavailable = "TERM_002";
    /// <summary>终端会话不存在 (404)</summary>
    public const string TermSessionNotFound = "TERM_003";
    /// <summary>终端会话已关闭 (410)</summary>
    public const string TermSessionClosed = "TERM_004";
    /// <summary>指定的 shell 在容器中不可用 (400)</summary>
    public const string TermShellUnavailable = "TERM_005";
    /// <summary>权限不足，仅管理员可使用终端 (403)</summary>
    public const string TermPermissionDenied = "TERM_006";
    /// <summary>会话因空闲超时被关闭 (408)</summary>
    public const string TermIdleTimeout = "TERM_007";

    // AI 助手错误码 (AI_ASSISTANT_*)
    /// <summary>AI 助手配置不合法（地址协议、模型名或启用条件）</summary>
    public const string AiAssistantConfigInvalid = "AI_ASSISTANT_CONFIG_INVALID";
    /// <summary>AI 助手未配置或未启用，无法回答</summary>
    public const string AiAssistantNotConfigured = "AI_ASSISTANT_NOT_CONFIGURED";
    /// <summary>上游模型服务调用失败</summary>
    public const string AiAssistantUpstreamError = "AI_ASSISTANT_UPSTREAM_ERROR";

    // 系统错误码 (INTERNAL_*)
    public const string InternalError = "INTERNAL_ERROR";

    // 通用错误（GlobalExceptionFilter 的统一兜底）
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string InvalidOperation = "INVALID_OPERATION";
    public const string InvalidArgument = "INVALID_ARGUMENT";
}
