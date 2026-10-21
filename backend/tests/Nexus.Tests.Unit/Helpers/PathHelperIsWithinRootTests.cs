using FluentAssertions;
using Nexus.Core.Helpers;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// 路径归属校验测试。
/// 锁定「同前缀兄弟目录」逃逸：只比较根字符串时，
/// C:\data\StorageEvil 会被判为在 C:\data\Storage 之内。
/// </summary>
public class PathHelperIsWithinRootTests
{
    private static readonly string Root =
        Path.Combine(Path.GetTempPath(), "NexusRootProbe");

    [Fact]
    public void 根目录本身_应判定在内()
    {
        PathHelper.IsWithinRoot(Root, Root).Should().BeTrue();
    }

    [Fact]
    public void 子目录_应判定在内()
    {
        var child = Path.Combine(Root, "users", "u1", "a.txt");
        PathHelper.IsWithinRoot(child, Root).Should().BeTrue();
    }

    [Fact]
    public void 同前缀兄弟目录_应判定在外()
    {
        // 这是原实现的漏点：StorageEvil 以 Storage 为前缀
        var sibling = Root + "Evil";
        PathHelper.IsWithinRoot(Path.Combine(sibling, "x.txt"), Root).Should().BeFalse();
    }

    [Fact]
    public void 通过上跳目录到达同前缀兄弟_应判定在外()
    {
        var escaped = Path.GetFullPath(Path.Combine(Root, "..", Path.GetFileName(Root) + "Evil", "x.txt"));
        PathHelper.IsWithinRoot(escaped, Root).Should().BeFalse();
    }

    [Fact]
    public void 根目录尾部带分隔符_仍应正确判定()
    {
        var rootWithSeparator = Root + Path.DirectorySeparatorChar;
        PathHelper.IsWithinRoot(Path.Combine(Root, "a.txt"), rootWithSeparator).Should().BeTrue();
        PathHelper.IsWithinRoot(Root + "Evil", rootWithSeparator).Should().BeFalse();
    }

    [Fact]
    public void 完全无关的路径_应判定在外()
    {
        var other = Path.Combine(Path.GetTempPath(), "AnotherRoot", "a.txt");
        PathHelper.IsWithinRoot(other, Root).Should().BeFalse();
    }
}
