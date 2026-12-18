using Nexus.Core.Helpers;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// SemVer 2.0.0 解析与比较测试：覆盖 v 前缀、预发布排序、构建元数据忽略与非法输入。
/// </summary>
public class SemanticVersionTests
{
    [Theory]
    [InlineData("1.2.3", 1, 2, 3, null)]
    [InlineData("v1.2.3", 1, 2, 3, null)]
    [InlineData("V0.1.0", 0, 1, 0, null)]
    [InlineData("0.2.0-rc.1", 0, 2, 0, "rc.1")]
    [InlineData("1.0.0-alpha.1+build.20261217", 1, 0, 0, "alpha.1")]
    [InlineData("  2.10.3  ", 2, 10, 3, null)]
    public void TryParse_合法版本应解析正确(string input, int major, int minor, int patch, string? prerelease)
    {
        SemanticVersion.TryParse(input, out var version).Should().BeTrue();
        version.Major.Should().Be(major);
        version.Minor.Should().Be(minor);
        version.Patch.Should().Be(patch);
        version.Prerelease.Should().Be(prerelease);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("01.2.3")]
    [InlineData("1.02.3")]
    [InlineData("1.2.3-")]
    [InlineData("1.2.3-rc..1")]
    [InlineData("1.2.3-01")]
    [InlineData("not-a-version")]
    [InlineData("v")]
    public void TryParse_非法版本应返回false(string? input)
    {
        SemanticVersion.TryParse(input, out _).Should().BeFalse();
    }

    [Fact]
    public void 比较_按核心版本号与预发布优先级排序()
    {
        var ordered = new[]
        {
            "1.0.0-alpha",
            "1.0.0-alpha.1",
            "1.0.0-alpha.beta",
            "1.0.0-beta",
            "1.0.0-beta.2",
            "1.0.0-beta.11",
            "1.0.0-rc.1",
            "1.0.0",
            "1.0.1",
            "1.1.0",
            "2.0.0",
            "10.0.0"
        };

        for (var i = 0; i < ordered.Length - 1; i++)
        {
            SemanticVersion.TryParse(ordered[i], out var lower).Should().BeTrue();
            SemanticVersion.TryParse(ordered[i + 1], out var higher).Should().BeTrue();
            lower.CompareTo(higher).Should().BeNegative($"{ordered[i]} 应小于 {ordered[i + 1]}");
            higher.CompareTo(lower).Should().BePositive();
        }
    }

    [Fact]
    public void 比较_数字标识按数值而非字典序()
    {
        SemanticVersion.TryParse("0.2.0", out var a).Should().BeTrue();
        SemanticVersion.TryParse("0.10.0", out var b).Should().BeTrue();
        a.CompareTo(b).Should().BeNegative();

        SemanticVersion.TryParse("1.0.0-2", out var rc2).Should().BeTrue();
        SemanticVersion.TryParse("1.0.0-11", out var rc11).Should().BeTrue();
        rc2.CompareTo(rc11).Should().BeNegative();
    }

    [Fact]
    public void 比较_忽略构建元数据与v前缀()
    {
        SemanticVersion.TryParse("v0.2.0+abc123", out var a).Should().BeTrue();
        SemanticVersion.TryParse("0.2.0+def456", out var b).Should().BeTrue();
        a.CompareTo(b).Should().Be(0);
        a.ToString().Should().Be("0.2.0");
    }

    [Fact]
    public void AppVersion_应为可解析的版本号()
    {
        AppVersion.Current.Should().NotBeNullOrWhiteSpace();
        SemanticVersion.TryParse(AppVersion.Current, out var parsed).Should().BeTrue();
        parsed.ToString().Should().Be(AppVersion.Current);
        AppVersion.Current.Should().NotContain("+", "构建元数据应被剥离");
    }
}
