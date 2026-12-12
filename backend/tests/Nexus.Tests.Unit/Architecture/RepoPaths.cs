namespace Nexus.Tests.Unit.Architecture;

/// <summary>
/// 约定测试共用的仓库路径解析。
/// </summary>
internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string BackendSrc { get; } = Path.Combine(Root, "backend", "src");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, ".git")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException("约定测试必须在仓库内运行，未能从测试输出目录定位到 .git");
        }

        return dir.FullName;
    }
}
