using FluentAssertions;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 下载落点命名策略锁定测试。
/// 回归背景（2026-10-24 审计 P2-10）：下载中心用 FileMode.Create 写盘，
/// 目标同名即静默截断；首版修复只查了 DB 活跃记录，漏掉“物理存在但无记录”
/// 的文件（失败残留、WebDAV 放入未同步）。
/// </summary>
public class DownloadPathPolicyTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "download-path-policy", Guid.NewGuid().ToString("N"));

    public DownloadPathPolicyTests()
    {
        Directory.CreateDirectory(_dir);
    }

    private static Func<string, CancellationToken, Task<bool>> NoRegistration() =>
        (_, _) => Task.FromResult(false);

    [Fact]
    public async Task ResolveUniquePathAsync_WhenFree_ShouldReturnDesiredPath()
    {
        var desired = Path.Combine(_dir, "movie.mp4");

        var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(desired, NoRegistration());

        resolved.Should().Be(desired);
    }

    [Fact]
    public async Task ResolveUniquePathAsync_WhenPhysicalFileExists_ShouldAppendSuffix()
    {
        var desired = Path.Combine(_dir, "movie.mp4");
        await File.WriteAllTextAsync(desired, "existing");

        var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(desired, NoRegistration());

        resolved.Should().Be(Path.Combine(_dir, "movie (1).mp4"));
        File.ReadAllText(desired).Should().Be("existing", "原文件不能被改动");
    }

    [Fact]
    public async Task ResolveUniquePathAsync_WhenOnlyRegistrationExists_ShouldAppendSuffix()
    {
        var desired = Path.Combine(_dir, "movie.mp4");
        Func<string, CancellationToken, Task<bool>> registered =
            (path, _) => Task.FromResult(path == desired);

        var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(desired, registered);

        resolved.Should().Be(Path.Combine(_dir, "movie (1).mp4"));
    }

    [Fact]
    public async Task ResolveUniquePathAsync_WhenSeveralCandidatesTaken_ShouldFindNextFree()
    {
        var desired = Path.Combine(_dir, "movie.mp4");
        await File.WriteAllTextAsync(desired, "a");
        await File.WriteAllTextAsync(Path.Combine(_dir, "movie (1).mp4"), "b");
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(_dir, "movie (2).mp4")
        };
        Func<string, CancellationToken, Task<bool>> registered =
            (path, _) => Task.FromResult(taken.Contains(path));

        var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(desired, registered);

        resolved.Should().Be(Path.Combine(_dir, "movie (3).mp4"));
    }

    [Fact]
    public async Task ResolveUniquePathAsync_WhenAllCandidatesTaken_ShouldFallBackToTimestampName()
    {
        var desired = Path.Combine(_dir, "movie.mp4");
        Func<string, CancellationToken, Task<bool>> allTaken =
            (_, _) => Task.FromResult(true);

        var resolved = await DownloadPathPolicy.ResolveUniquePathAsync(desired, allTaken);

        resolved.Should().NotBe(desired);
        resolved.Should().StartWith(Path.Combine(_dir, "movie_"));
        resolved.Should().EndWith(".mp4");
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            try { Directory.Delete(_dir, true); } catch { /* 清理失败不影响结论 */ }
        }
        GC.SuppressFinalize(this);
    }
}