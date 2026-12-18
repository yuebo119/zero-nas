using System.Globalization;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Nexus.API.Frontend;

/// <summary>
/// 前端静态资源来源（单文件 exe 内嵌产物，或 <c>Frontend:StaticPath</c> 指定的物理目录）。
/// 来源可用时后端在根路径托管前端页面、API 与 SignalR 保持同源。
/// </summary>
public sealed class FrontendAssets
{
    public const string EmbeddedResourcePrefix = "FrontendAssets/";
    public const string DefaultLocale = "zh-CN";
    public static readonly string[] SupportedLocales = ["zh-CN", "en"];

    // 与前端 next.config.ts 生产 CSP 保持一致（静态 HTML 含 Next 内联启动脚本）
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob: http: https:; media-src 'self' blob: http: https:; " +
        "connect-src 'self' ws: wss: http: https:; frame-src 'self' blob:; object-src 'none'; " +
        "frame-ancestors 'self'; base-uri 'self'";

    private FrontendAssets(IFileProvider? fileProvider, string? physicalRoot)
    {
        FileProvider = fileProvider;
        PhysicalRoot = physicalRoot;
    }

    public IFileProvider? FileProvider { get; }
    public string? PhysicalRoot { get; }
    public bool Available => FileProvider is not null;

    public static FrontendAssets Create(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configured = configuration["Frontend:StaticPath"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var fullPath = Path.IsPathRooted(configured)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configured.Trim()));
            if (Directory.Exists(fullPath)
                && (File.Exists(Path.Combine(fullPath, "zh-CN", "index.html"))
                    || File.Exists(Path.Combine(fullPath, "index.html"))))
            {
                return new FrontendAssets(new PhysicalFileProvider(fullPath), fullPath);
            }
        }

        var provider = EmbeddedAssetFileProvider.TryCreate(typeof(FrontendAssets).Assembly, EmbeddedResourcePrefix);
        return provider is null
            ? new FrontendAssets(null, null)
            : new FrontendAssets(provider, null);
    }
}

/// <summary>
/// 前端静态托管中间件与 SPA fallback 端点注册。
/// </summary>
public static class FrontendHostingExtensions
{
    private static readonly string[] ReservedFirstSegments =
    [
        "api", "hubs", "health", "metrics", "webdav", "hangfire", "scalar", "openapi", "swagger"
    ];

    /// <summary>
    /// 注册 SPA fallback（仅在存在前端静态资源时）。必须在所有业务端点之后调用。
    /// </summary>
    public static void MapFrontendFallback(this WebApplication app)
    {
        var assets = app.Services.GetService<FrontendAssets>();
        if (assets is not { Available: true })
        {
            return;
        }

        // 注意必须使用自定义 pattern：默认 MapFallback 的 {*path:nonfile} 不匹配带扩展名的
        // RSC segment 预取请求（*.txt），会绕过 fallback 直接 404。
        app.MapFallback("/{*path}", context => HandleFallbackAsync(context, assets));
    }

    private static async Task HandleFallbackAsync(HttpContext context, FrontendAssets assets)
    {
        var provider = assets.FileProvider!;
        var isHead = HttpMethods.IsHead(context.Request.Method);
        if (!HttpMethods.IsGet(context.Request.Method) && !isHead)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var path = context.Request.Path.Value ?? "/";
        if (IsReservedPath(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        // 捕获式 fallback 端点优先于 StaticFileMiddleware（路由已选中端点时静态文件中间件会跳过），
        // 因此这里统一按嵌入/物理资源直接提供存在的文件（_next/static、favicon、sw.js、RSC 载荷等）。
        var exactRelative = path.TrimStart('/');
        if (exactRelative.Length > 0
            && await ServeFileAsync(context, provider, exactRelative, StatusCodes.Status200OK, isHead))
        {
            return;
        }

        if (LooksLikeStaticAsset(path))
        {
            // Next 16 静态导出把多段路由的 RSC segment 预取文件写成嵌套目录
            // （__next.$d$locale/!KGF1dGgp/login/__PAGE__.txt），客户端按点分文件名请求
            // （__next.$d$locale.!KGF1dGgp.login.__PAGE__.txt）；这里做路径映射兜底。
            if (await TryServeSegmentPrefetchAsync(context, provider, path, isHead))
            {
                return;
            }
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var locale = ResolveLocale(context.Request);
        if (path == "/" || path.Length == 0)
        {
            Redirect(context, $"/{locale}/");
            return;
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            Redirect(context, $"/{locale}/");
            return;
        }

        if (!IsSupportedLocale(segments[0]))
        {
            // 旧无前缀地址（/files、/s/{token} 等）补语言前缀，保留查询串
            if (LooksLikeFileRequest(path))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            Redirect(context, $"/{locale}{path}");
            return;
        }

        if (await ServeLocalePageAsync(context, provider, segments, isHead))
        {
            return;
        }

        if (!await ServeFileAsync(context, provider, "404.html", StatusCodes.Status404NotFound, isHead))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }
    }

    private static async Task<bool> ServeLocalePageAsync(
        HttpContext context,
        IFileProvider provider,
        string[] segments,
        bool isHead)
    {
        var locale = segments[0];
        var normalized = "/" + string.Join('/', segments);

        // 分享页动态 token：静态导出只生成占位壳，内容由页面从 location.pathname 解析
        if (segments.Length >= 3
            && string.Equals(segments[1], "s", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(segments[2], "share", StringComparison.OrdinalIgnoreCase))
        {
            return await ServeFileAsync(context, provider, $"{locale}/s/share/index.html", StatusCodes.Status200OK, isHead);
        }

        var relative = normalized.TrimStart('/');
        if (await ServeFileAsync(context, provider, $"{relative}/index.html", StatusCodes.Status200OK, isHead))
        {
            return true;
        }
        if (await ServeFileAsync(context, provider, $"{relative}.html", StatusCodes.Status200OK, isHead))
        {
            return true;
        }
        if (relative.Contains('.', StringComparison.Ordinal)
            && await ServeFileAsync(context, provider, relative, StatusCodes.Status200OK, isHead))
        {
            return true;
        }
        return false;
    }

    private static async Task<bool> TryServeSegmentPrefetchAsync(
        HttpContext context, IFileProvider provider, string path, bool isHead)
    {
        const string marker = "/__next.";
        if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var markerIndex = path.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return false;
        }

        var prefix = path[..(markerIndex + marker.Length)];
        var tail = path[(markerIndex + marker.Length)..^4];
        var segments = tail.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            return false;
        }

        var nested = prefix + segments[0] + "/" + string.Join('/', segments.Skip(1)) + ".txt";
        return await ServeFileAsync(context, provider, nested.TrimStart('/'), StatusCodes.Status200OK, isHead);
    }

    private static async Task<bool> ServeFileAsync(
        HttpContext context,
        IFileProvider provider,
        string relativePath,
        int statusCode,
        bool isHead)
    {
        var fileInfo = provider.GetFileInfo(relativePath);
        if (!fileInfo.Exists || fileInfo.IsDirectory)
        {
            return false;
        }

        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".webmanifest"] = "application/manifest+json";
        contentTypeProvider.Mappings[".map"] = "application/json";
        contentTypeProvider.Mappings[".mjs"] = "text/javascript";
        var contentType = contentTypeProvider.TryGetContentType(relativePath, out var mapped)
            ? mapped
            : "application/octet-stream";

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = contentType;
        if (relativePath.StartsWith("_next/static/", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
        else if (relativePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.CacheControl = "no-cache";
            context.Response.Headers["Content-Security-Policy"] = FrontendAssets.ContentSecurityPolicy;
        }
        else if (string.Equals(relativePath, "sw.js", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.CacheControl = "no-cache";
        }
        else
        {
            context.Response.Headers.CacheControl = "public,max-age=3600";
        }

        if (isHead)
        {
            context.Response.ContentLength = fileInfo.Length;
            return true;
        }

        await using var stream = fileInfo.CreateReadStream();
        context.Response.ContentLength = fileInfo.Length;
        await stream.CopyToAsync(context.Response.Body, context.RequestAborted);
        return true;
    }

    private static bool IsReservedPath(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return false;
        }
        foreach (var reserved in ReservedFirstSegments)
        {
            if (string.Equals(segments[0], reserved, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool LooksLikeStaticAsset(string path)
    {
        // 内部静态资源与带扩展名的文件：由静态文件中间件处理，缺失即 404（不参与 SPA fallback/重定向）
        if (path.StartsWith("/_next/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        var lastSlash = path.LastIndexOf('/');
        var lastSegment = lastSlash < 0 ? path : path[(lastSlash + 1)..];
        return lastSegment.Contains('.', StringComparison.Ordinal);
    }

    private static bool LooksLikeFileRequest(string path)
        => path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Contains('.', StringComparison.Ordinal) == true;

    private static bool IsSupportedLocale(string segment)
        => Array.Exists(FrontendAssets.SupportedLocales,
            locale => string.Equals(locale, segment, StringComparison.Ordinal));

    private static void Redirect(HttpContext context, string location)
    {
        context.Response.StatusCode = StatusCodes.Status302Found;
        context.Response.Headers.Location = location + context.Request.QueryString.Value;
    }

    internal static string ResolveLocale(HttpRequest request)
    {
        var cookie = request.Cookies["NEXT_LOCALE"];
        if (!string.IsNullOrWhiteSpace(cookie))
        {
            var fromCookie = NormalizeLocale(cookie);
            if (fromCookie is not null) return fromCookie;
        }

        var accept = request.Headers.AcceptLanguage.ToString();
        if (!string.IsNullOrWhiteSpace(accept))
        {
            var candidates = accept.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(part =>
                {
                    var pieces = part.Split(';');
                    var language = pieces[0].Trim();
                    var quality = 1.0;
                    foreach (var piece in pieces.Skip(1))
                    {
                        var trimmed = piece.Trim();
                        if (trimmed.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                            && double.TryParse(trimmed[2..], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                        {
                            quality = parsed;
                        }
                    }
                    return (Language: language, Quality: quality);
                })
                .OrderByDescending(item => item.Quality);

            foreach (var (language, _) in candidates)
            {
                if (language.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
                if (language.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return "en";
            }
        }

        return FrontendAssets.DefaultLocale;
    }

    private static string? NormalizeLocale(string value)
    {
        var trimmed = value.Trim();
        if (string.Equals(trimmed, "zh-CN", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (string.Equals(trimmed, "en", StringComparison.OrdinalIgnoreCase)) return "en";
        return null;
    }
}
