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
        // 普通检出时 .git 是目录；git worktree 里 .git 是指向主仓库的文本文件。
        while (dir is not null)
        {
            var gitPath = Path.Combine(dir.FullName, ".git");
            if (Directory.Exists(gitPath) || File.Exists(gitPath))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("约定测试必须在仓库内运行，未能从测试输出目录定位到 .git");
    }
}
