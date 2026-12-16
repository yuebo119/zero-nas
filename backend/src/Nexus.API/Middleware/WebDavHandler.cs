using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.API.Middleware;

/// <summary>
/// WebDAV 服务端处理器
///
/// 挂载于 /webdav，暴露专用数据目录（NEXUS_DATA_PATH/webdav），
/// 支持 OPTIONS/PROPFIND/GET/HEAD/PUT/MKCOL/DELETE/COPY/MOVE。
/// 认证用 Basic（文件管理器生态只支持 Basic，须走 HTTPS）；
/// LOCK/PROPPATCH 未实现（返回 501），不伪造支持。
/// </summary>
public class WebDavHandler(
    IAuthService authService,
    ISecurityService securityService,
    ILogger<WebDavHandler> logger,
    string webDavRoot,
    IFileRepository fileRepository,
    FileAccessPolicy accessPolicy,
    IUserRepository userRepository)
{
    /// <summary>WebDAV 路由前缀</summary>
    public const string RoutePrefix = "/webdav";

    private static readonly XNamespace Dav = "DAV:";

    private readonly IAuthService _authService = authService;
    private readonly ISecurityService _securityService = securityService;
    private readonly ILogger<WebDavHandler> _logger = logger;
    private readonly string _root = Path.GetFullPath(webDavRoot);
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly FileAccessPolicy _accessPolicy = accessPolicy;
    private readonly IUserRepository _userRepository = userRepository;
    private User? _currentUser;

    /// <summary>
    /// 本次请求的物理根：管理员为共享根，普通用户为其专属子目录 users/{userId}。
    /// 此前所有用户共用同一棵目录树，Guest 也能读写删共享区。
    /// </summary>
    private string _userRoot = Path.GetFullPath(webDavRoot);

    /// <summary>
    /// 处理 WebDAV 请求（已通过 MapMethods 限定方法集合）
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var user = await AuthenticateBasicAsync(context);
        if (user == null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"Nexus NAS WebDAV\"";
            await context.Response.WriteAsync("未授权：需要 Basic 认证");
            return;
        }

        // WebDAV 的 Basic 认证发生在端点内部，必须在这里接入用户删除写锁。
        using var userGate = await UserOperationLock.AcquireAsync(user.Id, context.RequestAborted);
        var freshUser = await _userRepository.GetByIdAsync(user.Id, context.RequestAborted);
        if (freshUser == null || !freshUser.IsActive)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        user = freshUser;
        _currentUser = user;
        // 按用户隔离根目录：普通用户默认只能看到 users/{userId} 子树，共享目录在解析时映射。
        _userRoot = user.Role == Nexus.Core.Entities.UserRole.Admin
            ? _root
            : Path.GetFullPath(Path.Combine(_root, "users", user.Id));
        Directory.CreateDirectory(_userRoot);

        var relativePath = GetRelativePath(context.Request.Path);
        if (relativePath == null)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("非法路径：禁止目录穿越");
            return;
        }

        var physicalPath = await ResolvePhysicalPathAsync(user, relativePath);

        try
        {
            await AuthorizePathAsync(user, physicalPath, context.Request.Method);
            switch (context.Request.Method.ToUpperInvariant())
            {
                case "OPTIONS":
                    await HandleOptionsAsync(context);
                    break;
                case "PROPFIND":
                    await HandlePropfindAsync(context, physicalPath);
                    break;
                case "GET":
                case "HEAD":
                    await HandleGetAsync(context, physicalPath);
                    break;
                case "PUT":
                    await HandlePutAsync(context, physicalPath);
                    break;
                case "MKCOL":
                    await HandleMkcolAsync(context, physicalPath);
                    break;
                case "DELETE":
                    await HandleDeleteAsync(context, physicalPath);
                    break;
                case "COPY":
                case "MOVE":
                    await HandleCopyMoveAsync(context, physicalPath, isMove: context.Request.Method.Equals("MOVE", StringComparison.OrdinalIgnoreCase));
                    break;
                default:
                    // LOCK/PROPPATCH 等未实现：明确 501，不伪造兼容性
                    context.Response.StatusCode = StatusCodes.Status501NotImplemented;
                    await context.Response.WriteAsync($"WebDAV 方法未实现: {context.Request.Method}");
                    break;
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("WebDAV 权限拒绝: {Method} {Path}, {Message}", context.Request.Method, context.Request.Path, ex.Message);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebDAV 请求处理失败: {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }
    }

    /// <summary>
    /// 从请求路径提取根目录内的相对路径；穿越尝试返回 null
    /// </summary>
    internal string? GetRelativePath(PathString requestPath)
    {
        var path = requestPath.Value ?? "/";
        if (path.StartsWith(RoutePrefix, StringComparison.OrdinalIgnoreCase))
        {
            path = path[RoutePrefix.Length..];
        }

        // URL 解码（客户端发送的是编码后的路径）
        path = Uri.UnescapeDataString(path).TrimStart('/');

        if (path.Length == 0) return string.Empty;

        // 段级拒绝：解码后出现 .. / . 段一律视为穿越（GetFullPath 会把 .. 归一化掉，必须在归一化前检查）
        var segments = path.Split('/', '\\');
        if (segments.Any(s => s is ".." or "."))
        {
            return null;
        }

        // 第二道防线：与用户根组合后必须仍位于用户根内
        var combined = Path.GetFullPath(Path.Combine(_userRoot, path));
        var isInsideRoot = combined.Equals(_userRoot, StringComparison.OrdinalIgnoreCase)
            || combined.StartsWith(_userRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (!isInsideRoot)
        {
            return null;
        }

        return path.Replace('/', Path.DirectorySeparatorChar);
    }

    private async Task<string> ResolvePhysicalPathAsync(User user, string relativePath)
    {
        var ownPath = Path.Combine(_userRoot, relativePath);
        if (user.Role == UserRole.Admin || string.IsNullOrEmpty(relativePath))
        {
            return ownPath;
        }

        var firstSegment = relativePath.Split('/', '\\')[0];
        foreach (var sharedRoot in await _accessPolicy.GetSharedRootsAsync(user.Id))
        {
            if (!string.Equals(firstSegment, sharedRoot.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var suffix = relativePath[firstSegment.Length..].TrimStart('/', '\\');
            return string.IsNullOrEmpty(suffix)
                ? sharedRoot.PhysicalPath
                : Path.Combine(sharedRoot.PhysicalPath, suffix);
        }
        return ownPath;
    }

    private async Task AuthorizePathAsync(User user, string physicalPath, string method)
    {
        if (method == "OPTIONS")
        {
            return;
        }

        var direct = await _fileRepository.GetByPhysicalPathAsync(physicalPath);
        var target = direct;
        var probe = Path.GetFullPath(physicalPath);
        while (target == null && !string.Equals(probe, _root, StringComparison.OrdinalIgnoreCase))
        {
            var parent = Path.GetDirectoryName(probe);
            if (string.IsNullOrEmpty(parent) || !PathHelper.IsWithinRoot(parent, _root))
            {
                break;
            }
            target = await _fileRepository.GetByPhysicalPathAsync(parent);
            probe = parent!;
        }

        if (target == null)
        {
            if (user.Role == UserRole.Admin || PathHelper.IsWithinRoot(physicalPath, _userRoot))
            {
                return;
            }
            throw new UnauthorizedAccessException("路径未登记且无法确定授权父目录");
        }

        var required = method switch
        {
            "GET" or "HEAD" or "PROPFIND" => ResourcePermission.Read,
            "PUT" or "MKCOL" => ResourcePermission.Write,
            "DELETE" => ResourcePermission.Delete,
            "COPY" => ResourcePermission.Read,
            "MOVE" => ResourcePermission.Write | ResourcePermission.Delete,
            _ => ResourcePermission.Read
        };

        if (direct == null && method is "PUT" or "MKCOL")
        {
            await _accessPolicy.RequireAsync(user.Id, target, ResourcePermission.Write);
            return;
        }

        await _accessPolicy.RequireAsync(user.Id, target, required);
        if (direct != null && method is "DELETE" or "COPY" or "MOVE")
        {
            await _accessPolicy.RequireSubtreeAsync(user.Id, direct, required);
        }
    }

    private async Task<bool> CanReadPathAsync(User user, string physicalPath)
    {
        if (user.Role == UserRole.Admin)
        {
            return true;
        }

        var record = await _fileRepository.GetByPhysicalPathAsync(physicalPath);
        if (record != null)
        {
            return await _accessPolicy.CanReadAsync(user.Id, record);
        }

        // 用户自己物理根内的未登记文件仍可浏览；共享区域外的未登记文件默认拒绝。
        return PathHelper.IsWithinRoot(physicalPath, _userRoot);
    }

    private async Task<User?> AuthenticateBasicAsync(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(header) || !header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(header["Basic ".Length..].Trim()));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            _logger.LogDebug("WebDAV Basic 认证头解析失败");
            return null;
        }

        var separatorIndex = decoded.IndexOf(':');
        if (separatorIndex <= 0)
        {
            return null;
        }

        var username = decoded[..separatorIndex];
        var password = decoded[(separatorIndex + 1)..];

        var user = await _authService.ValidateCredentialsAsync(username, password, context.RequestAborted);
        if (user == null)
        {
            // Basic 认证同样参与登录保护：失败计入失败次数（此前 WebDAV 完全不计，
            // 等于给暴力破解留了一条不受锁定约束的通道）。
            await _authService.RecordFailedBasicAuthAsync(username, context.RequestAborted);
            return null;
        }

        // 启用两步验证的账号不能只凭口令走 WebDAV：Basic 无法携带 TOTP，
        // 否则 2FA 形同虚设（文件管理器生态只支持 Basic，需改用应用专用口令，见部署文档）。
        if (await _securityService.IsTwoFactorEnabledAsync(user.Id, context.RequestAborted))
        {
            _logger.LogWarning("WebDAV 拒绝 2FA 账号的 Basic 认证: Username={Username}", username);
            return null;
        }

        return user;
    }

    private static Task HandleOptionsAsync(HttpContext context)
    {
        context.Response.Headers["DAV"] = "1, 2";
        context.Response.Headers["Allow"] = "OPTIONS, GET, HEAD, PUT, DELETE, PROPFIND, MKCOL, COPY, MOVE";
        context.Response.Headers["MS-Author-Via"] = "DAV";
        context.Response.ContentLength = 0;
        return Task.CompletedTask;
    }

    private async Task HandlePropfindAsync(HttpContext context, string physicalPath)
    {
        var depth = context.Request.Headers["Depth"].ToString();
        var includeChildren = depth.Equals("1", StringComparison.OrdinalIgnoreCase);

        if (!Directory.Exists(physicalPath) && !File.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var responses = new List<XElement>();

        // 请求路径自身
        responses.Add(BuildResponseElement(physicalPath, href: BuildHref(context, physicalPath)));

        if (includeChildren && Directory.Exists(physicalPath))
        {
            foreach (var child in Directory.EnumerateFileSystemEntries(physicalPath))
            {
                if (await CanReadPathAsync(_currentUser!, child))
                {
                    responses.Add(BuildResponseElement(child, href: BuildHref(context, child)));
                }
            }
        }

        var multistatus = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(Dav + "multistatus",
                new XAttribute(XNamespace.Xmlns + "D", Dav.NamespaceName),
                responses));

        var xml = multistatus.ToString(SaveOptions.DisableFormatting);

        context.Response.StatusCode = StatusCodes.Status207MultiStatus;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.WriteAsync(xml, Encoding.UTF8);
    }

    /// <summary>
    /// 构建单个资源的 response 元素（displayname/大小/修改时间/类型）
    /// </summary>
    internal static XElement BuildResponseElement(string physicalPath, string href)
    {
        var isDirectory = Directory.Exists(physicalPath);
        var fileName = Path.GetFileName(physicalPath.TrimEnd('/', '\\'));
        var name = string.IsNullOrEmpty(fileName) ? "/" : fileName;

        var propElements = new List<XElement>
        {
            new(Dav + "displayname", name),
            new(Dav + "getlastmodified", FormatHttpDate(GetLastModified(physicalPath)))
        };

        if (isDirectory)
        {
            propElements.Add(new XElement(Dav + "resourcetype", new XElement(Dav + "collection")));
        }
        else
        {
            var fileInfo = new FileInfo(physicalPath);
            propElements.Add(new XElement(Dav + "resourcetype"));
            propElements.Add(new XElement(Dav + "getcontentlength", fileInfo.Length));
            propElements.Add(new XElement(Dav + "getcontenttype", GetContentType(physicalPath)));
        }

        return new XElement(Dav + "response",
            new XElement(Dav + "href", href),
            new XElement(Dav + "propstat",
                new XElement(Dav + "prop", propElements),
                new XElement(Dav + "status", "HTTP/1.1 200 OK")));
    }

    /// <summary>
    /// 构建资源对外 URL（/webdav 前缀 + 相对路径，目录带尾斜杠）
    /// </summary>
    internal string BuildHref(HttpContext context, string physicalPath)
    {
        var relative = Path.GetRelativePath(_userRoot, physicalPath).Replace('\\', '/');
        var href = RoutePrefix + "/" + relative;

        if (Directory.Exists(physicalPath) && !href.EndsWith('/'))
        {
            href += "/";
        }

        return Uri.EscapeDataString(href).Replace("%2F", "/");
    }

    private async Task HandleGetAsync(HttpContext context, string physicalPath)
    {
        if (Directory.Exists(physicalPath))
        {
            // 目录返回简单列表（PROPFIND 才是标准浏览方式）
            context.Response.ContentType = "text/plain; charset=utf-8";
            foreach (var entry in Directory.EnumerateFileSystemEntries(physicalPath))
            {
                if (await CanReadPathAsync(_currentUser!, entry))
                {
                    await context.Response.WriteAsync(Path.GetFileName(entry) + "\n");
                }
            }
            return;
        }

        if (!File.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var fileInfo = new FileInfo(physicalPath);
        context.Response.ContentType = GetContentType(physicalPath);
        context.Response.ContentLength = fileInfo.Length;
        context.Response.Headers["Last-Modified"] = FormatHttpDate(fileInfo.LastWriteTimeUtc);
        context.Response.Headers["ETag"] = $"\"{fileInfo.LastWriteTimeUtc.Ticks:x}\"";

        if (context.Request.Method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await context.Response.SendFileAsync(physicalPath);
    }

    private async Task HandlePutAsync(HttpContext context, string physicalPath)
    {
        if (Directory.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

        await using (var fileStream = new FileStream(physicalPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await context.Request.Body.CopyToAsync(fileStream, context.RequestAborted);
        }

        context.Response.StatusCode = StatusCodes.Status201Created;
    }

    private Task HandleMkcolAsync(HttpContext context, string physicalPath)
    {
        if (Directory.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return Task.CompletedTask;
        }

        if (File.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            return Task.CompletedTask;
        }

        Directory.CreateDirectory(physicalPath);
        context.Response.StatusCode = StatusCodes.Status201Created;
        return Task.CompletedTask;
    }

    private Task HandleDeleteAsync(HttpContext context, string physicalPath)
    {
        if (Directory.Exists(physicalPath))
        {
            Directory.Delete(physicalPath, recursive: true);
        }
        else if (File.Exists(physicalPath))
        {
            File.Delete(physicalPath);
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }

    private async Task HandleCopyMoveAsync(HttpContext context, string physicalPath, bool isMove)
    {
        var destinationHeader = context.Request.Headers["Destination"].ToString();
        if (string.IsNullOrEmpty(destinationHeader))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("缺少 Destination 头");
            return;
        }

        // Destination 可能是完整 URL，取路径部分
        var destinationUri = new Uri(destinationHeader, UriKind.RelativeOrAbsolute);
        var destinationPathString = destinationUri.IsAbsoluteUri ? destinationUri.AbsolutePath : destinationUri.OriginalString;
        var destinationRelative = GetRelativePath(new PathString(destinationPathString));
        if (destinationRelative == null)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("非法目标路径");
            return;
        }

        var destinationPhysical = await ResolvePhysicalPathAsync(_currentUser!, destinationRelative);
        await AuthorizePathAsync(_currentUser!, destinationPhysical, "MOVE");

        if (!File.Exists(physicalPath) && !Directory.Exists(physicalPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPhysical)!);

        var overwrite = !context.Request.Headers["Overwrite"].ToString().Equals("F", StringComparison.OrdinalIgnoreCase);

        if (Directory.Exists(physicalPath))
        {
            if (Directory.Exists(destinationPhysical))
            {
                if (!overwrite)
                {
                    context.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
                    return;
                }
                Directory.Delete(destinationPhysical, recursive: true);
            }

            if (isMove)
            {
                Directory.Move(physicalPath, destinationPhysical);
            }
            else
            {
                CopyDirectory(physicalPath, destinationPhysical);
            }
        }
        else
        {
            if (File.Exists(destinationPhysical) && !overwrite)
            {
                context.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
                return;
            }

            if (isMove)
            {
                File.Move(physicalPath, destinationPhysical, overwrite);
            }
            else
            {
                File.Copy(physicalPath, destinationPhysical, overwrite);
            }
        }

        // 目标已存在被覆盖时 204，新建 201
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
    }

    private static DateTime GetLastModified(string physicalPath)
    {
        if (Directory.Exists(physicalPath))
        {
            return new DirectoryInfo(physicalPath).LastWriteTimeUtc;
        }

        return new FileInfo(physicalPath).LastWriteTimeUtc;
    }

    private static string FormatHttpDate(DateTime utc) =>
        utc.ToString("R", CultureInfo.InvariantCulture);

    private static string GetContentType(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".txt" or ".md" or ".log" or ".csv" => "text/plain; charset=utf-8",
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".css" => "text/css",
            ".js" or ".mjs" => "application/javascript",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mkv" => "video/x-matroska",
            ".mp3" => "audio/mpeg",
            ".flac" => "audio/flac",
            ".zip" => "application/zip",
            ".gz" => "application/gzip",
            ".7z" => "application/x-7z-compressed",
            _ => "application/octet-stream"
        };
}

/// <summary>
/// WebDAV 路由注册扩展
/// </summary>
public static class WebDavEndpointExtensions
{
    /// <summary>
    /// WebDAV 数据根目录（NEXUS_DATA_PATH/webdav，与模型目录同级）
    /// </summary>
    public static string GetWebDavRoot() =>
        Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "webdav");

    /// <summary>
    /// 注册 WebDAV 端点（/webdav 及子路径，覆盖全部 WebDAV 方法）
    /// </summary>
    public static async Task<WebApplication> MapWebDavEndpoints(this WebApplication app)
    {
        // ISettingsService 是 Scoped：必须从 scope 解析，否则在开启作用域校验的环境
        // （Testing/开发）根容器解析会直接让应用启动失败。
        using var scope = app.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
        var configuredRoot = await settings.GetRootDirectoryAsync();
        var webDavRoot = string.IsNullOrWhiteSpace(configuredRoot.Path) ? GetWebDavRoot() : configuredRoot.Path;
        var methods = new[] { "OPTIONS", "PROPFIND", "GET", "HEAD", "PUT", "MKCOL", "DELETE", "COPY", "MOVE", "LOCK", "PROPPATCH", "UNLOCK" };

        app.MapMethods("/webdav", methods, async context =>
        {
            var handler = new WebDavHandler(
                context.RequestServices.GetRequiredService<Nexus.Core.Interfaces.IAuthService>(),
                context.RequestServices.GetRequiredService<Nexus.Core.Interfaces.ISecurityService>(),
                context.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILogger<WebDavHandler>>(),
                webDavRoot,
                context.RequestServices.GetRequiredService<IFileRepository>(),
                context.RequestServices.GetRequiredService<FileAccessPolicy>(),
                context.RequestServices.GetRequiredService<IUserRepository>());
            await handler.InvokeAsync(context);
        });

        app.MapMethods("/webdav/{**path}", methods, async context =>
        {
            var handler = new WebDavHandler(
                context.RequestServices.GetRequiredService<Nexus.Core.Interfaces.IAuthService>(),
                context.RequestServices.GetRequiredService<Nexus.Core.Interfaces.ISecurityService>(),
                context.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILogger<WebDavHandler>>(),
                webDavRoot,
                context.RequestServices.GetRequiredService<IFileRepository>(),
                context.RequestServices.GetRequiredService<FileAccessPolicy>(),
                context.RequestServices.GetRequiredService<IUserRepository>());
            await handler.InvokeAsync(context);
        });

        return app;
    }
}
