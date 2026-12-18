using System.Reflection;

namespace Nexus.Core.Helpers;

/// <summary>
/// 应用版本号单一入口：从 Nexus.Core 程序集的信息版本读取。
/// <para>
/// 后端所有程序集由 backend/Directory.Build.props 注入仓库根目录 VERSION 作为 &lt;Version&gt;，
/// 因此 Nexus.Core 的 AssemblyInformationalVersion 与发布版本一致（形如 <c>0.1.0+commit</c>，
/// 构建元数据在此剥离）。不读入口程序集：测试宿主下入口程序集是 testhost。
/// </para>
/// </summary>
public static class AppVersion
{
    public static string Current { get; } = Resolve();

    private static string Resolve()
    {
        var assembly = typeof(AppVersion).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var text = informational.Trim();
            var plusIndex = text.IndexOf('+');
            if (plusIndex >= 0)
            {
                text = text[..plusIndex];
            }
            if (SemanticVersion.TryParse(text, out var parsed))
            {
                return parsed.ToString();
            }
            return text;
        }

        var version = assembly.GetName().Version;
        return version is null
            ? "0.0.0"
            : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
    }
}
