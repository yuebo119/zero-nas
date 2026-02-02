using System.Security.Claims;
using System.Text.Json;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Middleware;

/// <summary>
/// 审计日志中间件
/// 自动记录所有 API 请求的审计日志
/// </summary>
public class AuditMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditMiddleware> _logger;

    // 需要记录审计日志的路径前缀
    private static readonly string[] AuditablePaths =
    [
        "/api/v1/auth",
        "/api/v1/files",
        "/api/v1/share",
        "/api/v1/users",
        "/api/v1/system/settings",
        "/api/v1/storage",
        "/api/v1/media",
        "/api/v1/ai",
        "/api/v1/audit"
    ];

    // 排除的路径（不记录审计日志）
    private static readonly string[] ExcludedPaths =
    [
        "/api/v1/auth/refresh",  // Token 刷新太频繁
        "/api/v1/files/upload/chunk",  // 分片上传太频繁
        "/api/health",
        "/api/v1",
        "/api/v1/public",
        "/api/v1/search/suggestions",  // 搜索建议太频繁
    ];

    // HTTP 方法到操作类型的映射
    private static readonly Dictionary<string, string> MethodActionMap = new()
    {
        ["GET"] = "READ",
        ["POST"] = "CREATE",
        ["PUT"] = "UPDATE",
        ["PATCH"] = "UPDATE",
        ["DELETE"] = "DELETE"
    };

    public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IAuditService auditService)
    {
        var path = context.Request.Path.Value ?? "";
        var method = context.Request.Method;

        // 检查是否需要记录审计日志
        if (!ShouldAudit(path, method))
        {
            await _next(context);
            return;
        }

        // 获取用户信息
        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var ipAddress = GetClientIpAddress(context);
        var userAgent = context.Request.Headers.UserAgent.ToString();

        // 记录请求开始时间
        var startTime = DateTime.UtcNow;

        // 执行请求
        await _next(context);

        // 请求完成后记录审计日志
        try
        {
            // 只有已认证用户的请求才记录（除了登录/注册）
            if (string.IsNullOrEmpty(userId) && !IsAuthEndpoint(path))
            {
                return;
            }

            // 解析操作信息
            var (action, entityType, entityId) = ParseOperation(path, method);

            // 构建详情
            var details = new Dictionary<string, object>
            {
                ["path"] = path,
                ["method"] = method,
                ["statusCode"] = context.Response.StatusCode,
                ["duration"] = (DateTime.UtcNow - startTime).TotalMilliseconds
            };

            // 添加查询参数（排除敏感信息）
            if (context.Request.QueryString.HasValue)
            {
                var safeQuery = SanitizeQueryString(context.Request.QueryString.Value);
                if (!string.IsNullOrEmpty(safeQuery))
                {
                    details["query"] = safeQuery;
                }
            }

            // 确定操作结果
            var result = context.Response.StatusCode < 400 ? "success" : "failure";

            // 记录审计日志
            await auditService.LogAsync(new CreateAuditLogRequest(
                UserId: userId ?? "anonymous",
                Action: action,
                EntityType: entityType,
                EntityId: entityId,
                Details: details,
                IpAddress: ipAddress,
                UserAgent: userAgent,
                Result: result
            ));
        }
        catch (Exception ex)
        {
            // 审计日志记录失败不应影响请求
            _logger.LogWarning(ex, "记录审计日志失败: {Path}", path);
        }
    }

    /// <summary>
    /// 检查是否需要记录审计日志
    /// </summary>
    private static bool ShouldAudit(string path, string method)
    {
        // 排除 GET 请求（除了特定端点）
        if (method == "GET" && !IsImportantGetEndpoint(path))
        {
            return false;
        }

        // 检查排除路径
        foreach (var excluded in ExcludedPaths)
        {
            if (path.StartsWith(excluded, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // 检查是否在可审计路径中
        foreach (var auditable in AuditablePaths)
        {
            if (path.StartsWith(auditable, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 检查是否是重要的 GET 端点（需要记录）
    /// </summary>
    private static bool IsImportantGetEndpoint(string path)
    {
        // 文件下载
        if (path.Contains("/download", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 分享访问
        if (path.StartsWith("/api/v1/share/", StringComparison.OrdinalIgnoreCase) &&
            !path.EndsWith("/share", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 审计日志导出
        if (path.Contains("/audit/logs/export", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// 检查是否是认证端点
    /// </summary>
    private static bool IsAuthEndpoint(string path)
    {
        return path.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 解析操作信息
    /// </summary>
    private static (string Action, string EntityType, string? EntityId) ParseOperation(string path, string method)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        
        // 默认值
        var action = MethodActionMap.GetValueOrDefault(method, "UNKNOWN");
        var entityType = "Unknown";
        string? entityId = null;

        // 解析路径
        // 格式: /api/v1/{resource}/{id?}/{action?}
        if (segments.Length >= 3)
        {
            var resource = segments[2].ToUpperInvariant();
            entityType = GetEntityType(resource);

            // 获取实体 ID
            if (segments.Length >= 4 && IsValidId(segments[3]))
            {
                entityId = segments[3];
            }

            // 解析具体操作
            action = ParseAction(segments, method, resource);
        }

        return (action, entityType, entityId);
    }

    /// <summary>
    /// 获取实体类型
    /// </summary>
    private static string GetEntityType(string resource)
    {
        return resource switch
        {
            "AUTH" => "User",
            "FILES" => "File",
            "SHARE" => "ShareLink",
            "USERS" => "User",
            "SYSTEM" => "System",
            "STORAGE" => "Storage",
            "MEDIA" => "Media",
            "AI" => "AI",
            "AUDIT" => "AuditLog",
            _ => resource
        };
    }

    /// <summary>
    /// 解析具体操作
    /// </summary>
    private static string ParseAction(string[] segments, string method, string resource)
    {
        // 认证相关
        if (resource == "AUTH")
        {
            if (segments.Length >= 4)
            {
                return segments[3].ToUpperInvariant() switch
                {
                    "LOGIN" => "USER_LOGIN",
                    "LOGOUT" => "USER_LOGOUT",
                    "REGISTER" => "USER_REGISTER",
                    "REFRESH" => "TOKEN_REFRESH",
                    _ => $"AUTH_{segments[3].ToUpperInvariant()}"
                };
            }
        }

        // 文件相关
        if (resource == "FILES")
        {
            // 检查子操作
            foreach (var segment in segments)
            {
                var upper = segment.ToUpperInvariant();
                if (upper == "UPLOAD") return "FILE_UPLOAD";
                if (upper == "DOWNLOAD") return "FILE_DOWNLOAD";
                if (upper == "RENAME") return "FILE_RENAME";
                if (upper == "MOVE") return "FILE_MOVE";
                if (upper == "COPY") return "FILE_COPY";
                if (upper == "RESTORE") return "FILE_RESTORE";
                if (upper == "FOLDER") return "FOLDER_CREATE";
                if (upper == "RECYCLED") return method == "DELETE" ? "FILE_PERMANENT_DELETE" : "FILE_READ_RECYCLED";
            }

            return method switch
            {
                "DELETE" => "FILE_DELETE",
                "POST" => "FILE_UPLOAD",
                _ => $"FILE_{MethodActionMap.GetValueOrDefault(method, "UNKNOWN")}"
            };
        }

        // 分享相关
        if (resource == "SHARE")
        {
            return method switch
            {
                "POST" => "SHARE_CREATE",
                "GET" => "SHARE_ACCESS",
                "DELETE" => "SHARE_DELETE",
                _ => $"SHARE_{MethodActionMap.GetValueOrDefault(method, "UNKNOWN")}"
            };
        }

        // 用户管理
        if (resource == "USERS")
        {
            foreach (var segment in segments)
            {
                var upper = segment.ToUpperInvariant();
                if (upper == "QUOTA") return "USER_QUOTA_UPDATE";
                if (upper == "STATUS") return method == "PUT" ? "USER_STATUS_UPDATE" : "USER_STATUS_READ";
            }

            return method switch
            {
                "POST" => "USER_CREATE",
                "PUT" => "USER_UPDATE",
                "DELETE" => "USER_DELETE",
                _ => $"USER_{MethodActionMap.GetValueOrDefault(method, "UNKNOWN")}"
            };
        }

        // 系统设置
        if (resource == "SYSTEM")
        {
            return method switch
            {
                "PUT" => "SYSTEM_SETTING_UPDATE",
                _ => $"SYSTEM_{MethodActionMap.GetValueOrDefault(method, "UNKNOWN")}"
            };
        }

        // 审计日志
        if (resource == "AUDIT")
        {
            foreach (var segment in segments)
            {
                if (segment.Equals("export", StringComparison.OrdinalIgnoreCase))
                {
                    return "AUDIT_EXPORT";
                }
                if (segment.Equals("cleanup", StringComparison.OrdinalIgnoreCase))
                {
                    return "AUDIT_CLEANUP";
                }
            }
        }

        // 默认操作
        return $"{resource}_{MethodActionMap.GetValueOrDefault(method, "UNKNOWN")}";
    }

    /// <summary>
    /// 检查是否是有效的 ID
    /// </summary>
    private static bool IsValidId(string segment)
    {
        // GUID 格式
        if (Guid.TryParse(segment, out _))
        {
            return true;
        }

        // 排除已知的操作名称
        var knownActions = new[] { "upload", "download", "rename", "move", "copy", "restore", 
            "folder", "recycled", "me", "settings", "status", "quota", "export", "cleanup", "logs" };
        
        return !knownActions.Contains(segment.ToLowerInvariant());
    }

    /// <summary>
    /// 获取客户端 IP 地址
    /// </summary>
    private static string? GetClientIpAddress(HttpContext context)
    {
        // 优先从 X-Forwarded-For 获取（反向代理场景）
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            // 取第一个 IP（最原始的客户端 IP）
            return forwardedFor.Split(',')[0].Trim();
        }

        // 从 X-Real-IP 获取
        var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        if (!string.IsNullOrEmpty(realIp))
        {
            return realIp;
        }

        // 从连接获取
        return context.Connection.RemoteIpAddress?.ToString();
    }

    /// <summary>
    /// 清理查询字符串（移除敏感信息）
    /// </summary>
    private static string SanitizeQueryString(string? queryString)
    {
        if (string.IsNullOrEmpty(queryString))
        {
            return "";
        }

        var sensitiveKeys = new[] { "password", "token", "secret", "key", "auth" };
        var parts = queryString.TrimStart('?').Split('&');
        var safeParts = new List<string>();

        foreach (var part in parts)
        {
            var keyValue = part.Split('=');
            if (keyValue.Length == 2)
            {
                var key = keyValue[0].ToLowerInvariant();
                if (sensitiveKeys.Any(s => key.Contains(s)))
                {
                    safeParts.Add($"{keyValue[0]}=***");
                }
                else
                {
                    safeParts.Add(part);
                }
            }
            else
            {
                safeParts.Add(part);
            }
        }

        return string.Join("&", safeParts);
    }
}

/// <summary>
/// AuditMiddleware 扩展方法
/// </summary>
public static class AuditMiddlewareExtensions
{
    /// <summary>
    /// 注册审计日志中间件
    /// </summary>
    public static IApplicationBuilder UseAuditLogging(this IApplicationBuilder app)
    {
        return app.UseMiddleware<AuditMiddleware>();
    }
}

