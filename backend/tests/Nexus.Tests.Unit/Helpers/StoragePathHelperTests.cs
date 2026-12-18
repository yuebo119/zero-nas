using System.Security;
using FluentAssertions;
using Nexus.Core.Helpers;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// 用户物理根解析测试（per-user 布局的唯一入口）。
/// </summary>
public class StoragePathHelperTests
{
    [Fact]
    public void ResolveUserRoot_WithConfiguredRoot_ShouldNestUnderUsers()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexus-root-" + Guid.NewGuid().ToString("N")[..8]);

        var userRoot = PathHelper.ResolveUserRoot(root, "user-1");

        userRoot.Should().Be(Path.GetFullPath(Path.Combine(root, "users", "user-1")));
    }

    [Fact]
    public void ResolveUserRoot_WithoutConfiguredRoot_ShouldFallbackToStorageRoot()
    {
        var userRoot = PathHelper.ResolveUserRoot(null, "user-1");

        userRoot.Should().Be(Path.GetFullPath(Path.Combine(PathHelper.StorageRoot, "users", "user-1")));
    }

    [Fact]
    public void CombineUnderUserRoot_ShouldReturnPathInsideUserRoot()
    {
        var userRoot = PathHelper.ResolveUserRoot(null, "user-1");

        var physical = PathHelper.CombineUnderUserRoot(userRoot, "/photos/2024/a.jpg");

        physical.Should().Be(Path.GetFullPath(Path.Combine(userRoot, "photos", "2024", "a.jpg")));
    }

    [Theory]
    [InlineData("../other-user/secret.txt")]
    [InlineData("..\\other-user\\secret.txt")]
    [InlineData("photos/%2e%2e/secret.txt")]
    public void CombineUnderUserRoot_WithTraversal_ShouldThrow(string virtualPath)
    {
        var userRoot = PathHelper.ResolveUserRoot(null, "user-1");

        var act = () => PathHelper.CombineUnderUserRoot(userRoot, virtualPath);

        act.Should().Throw<SecurityException>("虚拟路径不得逃逸用户物理根");
    }

    [Fact]
    public void CombineUnderUserRoot_WithRootedAbsolutePath_ShouldNotEscapeUserRoot()
    {
        var userRoot = PathHelper.ResolveUserRoot(null, "user-1");

        if (OperatingSystem.IsWindows())
        {
            // Path.Combine 遇到带盘符的绝对路径会丢弃根，逃逸必须被拒绝
            var act = () => PathHelper.CombineUnderUserRoot(userRoot, Path.GetTempPath());

            act.Should().Throw<SecurityException>();
        }
        else
        {
            // Unix 上以 / 开头是虚拟路径的根锚点（先 TrimStart），结果仍必须落在用户根内
            var physical = PathHelper.CombineUnderUserRoot(userRoot, Path.GetTempPath());

            PathHelper.IsWithinRoot(physical, userRoot).Should().BeTrue("虚拟绝对路径不得逃逸用户物理根");
        }
    }

    [Fact]
    public void DifferentUsers_ResolveUserRoot_ShouldBeDisjoint()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexus-root-" + Guid.NewGuid().ToString("N")[..8]);

        var rootA = PathHelper.ResolveUserRoot(root, "user-a");
        var rootB = PathHelper.ResolveUserRoot(root, "user-b");

        PathHelper.IsWithinRoot(rootA, rootB).Should().BeFalse("不同用户的物理根不能互相包含");
        PathHelper.IsWithinRoot(rootB, rootA).Should().BeFalse();
    }
}