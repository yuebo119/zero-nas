using System.Reflection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace Nexus.API.Frontend;

/// <summary>
/// 从程序集嵌入资源提供前端静态文件的只读 <see cref="IFileProvider"/>。
/// 资源逻辑名形如 <c>FrontendAssets/{relative-path}</c>（单文件 exe 内嵌前端静态导出产物）；
/// 路径统一规范化为 '/' 分隔并忽略大小写。
/// </summary>
internal sealed class EmbeddedAssetFileProvider : IFileProvider
{
    private readonly Assembly _assembly;
    private readonly Dictionary<string, string> _files;
    private readonly DateTimeOffset _lastModified;

    private EmbeddedAssetFileProvider(
        Assembly assembly,
        Dictionary<string, string> files,
        DateTimeOffset lastModified)
    {
        _assembly = assembly;
        _files = files;
        _lastModified = lastModified;
    }

    public int FileCount => _files.Count;

    public static EmbeddedAssetFileProvider? TryCreate(Assembly assembly, string resourcePrefix)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(resourcePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var relative = Normalize(name[resourcePrefix.Length..]);
            if (relative.Length == 0)
            {
                continue;
            }
            files[relative] = name;
        }

        return files.Count == 0
            ? null
            : new EmbeddedAssetFileProvider(assembly, files, DateTimeOffset.UtcNow);
    }

    public IFileInfo GetFileInfo(string subpath)
    {
        var path = Normalize(subpath);
        if (path.Length == 0)
        {
            return new EmbeddedDirectoryInfo(string.Empty);
        }

        if (_files.TryGetValue(path, out var resourceName))
        {
            return new EmbeddedAssetFileInfo(_assembly, path, resourceName, _lastModified);
        }

        // URL 百分号编码兜底（$、! 等字符在部分客户端会被编码）
        try
        {
            var decoded = Normalize(Uri.UnescapeDataString(path));
            if (decoded.Length > 0 && !string.Equals(decoded, path, StringComparison.Ordinal)
                && _files.TryGetValue(decoded, out resourceName))
            {
                return new EmbeddedAssetFileInfo(_assembly, decoded, resourceName, _lastModified);
            }
        }
        catch (UriFormatException)
        {
            // 非法编码按未找到处理
        }

        if (IsDirectory(path))
        {
            return new EmbeddedDirectoryInfo(GetFileName(path));
        }

        return new NotFoundFileInfo(subpath);
    }

    public IDirectoryContents GetDirectoryContents(string subpath)
    {
        var path = Normalize(subpath);
        if (path.Length != 0 && !IsDirectory(path))
        {
            return NotFoundDirectoryContents.Singleton;
        }

        var prefix = path.Length == 0 ? string.Empty : path + "/";
        var entries = new List<IFileInfo>();
        var seenDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in _files.Keys)
        {
            if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var remainder = file[prefix.Length..];
            var slash = remainder.IndexOf('/');
            if (slash < 0)
            {
                entries.Add(new EmbeddedAssetFileInfo(_assembly, file, _files[file], _lastModified));
                continue;
            }

            var childDirectory = remainder[..slash];
            if (seenDirectories.Add(childDirectory))
            {
                entries.Add(new EmbeddedDirectoryInfo(childDirectory));
            }
        }

        return new EmbeddedDirectoryContents(entries);
    }

    public IChangeToken Watch(string filter) => NullChangeToken.Singleton;

    private bool IsDirectory(string path)
        => _files.Keys.Any(file => file.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase));

    private static string Normalize(string path)
        => path.Replace('\\', '/').Trim('/');

    private static string GetFileName(string path)
    {
        var index = path.LastIndexOf('/');
        return index < 0 ? path : path[(index + 1)..];
    }

    private sealed class EmbeddedAssetFileInfo(
        Assembly assembly,
        string relativePath,
        string resourceName,
        DateTimeOffset lastModified) : IFileInfo
    {
        public bool Exists => true;
        public bool IsDirectory => false;
        public string Name => GetFileName(relativePath);
        public string? PhysicalPath => null;
        public DateTimeOffset LastModified => lastModified;

        public long Length
        {
            get
            {
                try
                {
                    using var stream = CreateReadStream();
                    return stream.Length;
                }
                catch (NotSupportedException)
                {
                    return 0;
                }
            }
        }

        public Stream CreateReadStream()
            => assembly.GetManifestResourceStream(resourceName)
               ?? throw new FileNotFoundException($"嵌入资源不存在: {resourceName}");
    }

    private sealed class EmbeddedDirectoryInfo(string name) : IFileInfo
    {
        public bool Exists => true;
        public bool IsDirectory => true;
        public long Length => -1;
        public string PhysicalPath => string.Empty;
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UtcNow;
        public Stream CreateReadStream() => throw new InvalidOperationException("目录不能直接读取为流");
    }

    private sealed class EmbeddedDirectoryContents(IReadOnlyList<IFileInfo> entries) : IDirectoryContents
    {
        public bool Exists => true;
        public IEnumerator<IFileInfo> GetEnumerator() => entries.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => entries.GetEnumerator();
    }
}
