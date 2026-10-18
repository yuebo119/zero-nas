using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Download;
using NSubstitute;

namespace Nexus.Tests.Unit.Download;

/// <summary>
/// BT/PT 下载服务测试（P1-6 锁定测试）
/// 不触网：覆盖输入校验与未知任务的安全失败
/// </summary>
public class TorrentServiceTests : IDisposable
{
    private readonly TorrentService _service;
    private bool _disposed;

    public TorrentServiceTests()
    {
        _service = new TorrentService(Substitute.For<ILogger<TorrentService>>());
    }

    [Fact]
    public async Task AddMagnetAsync_WithEmptyLink_ShouldThrow()
    {
        var act = async () => await _service.AddMagnetAsync("");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AddMagnetAsync_WithGarbageLink_ShouldThrow()
    {
        var act = async () => await _service.AddMagnetAsync("这不是磁力链接");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AddTorrentFileAsync_WithMissingFile_ShouldThrow()
    {
        var act = async () => await _service.AddTorrentFileAsync(
            Path.Combine(Path.GetTempPath(), "not-exist-" + Guid.NewGuid().ToString("N") + ".torrent"));

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public void ListTasks_Initially_ShouldBeEmpty()
    {
        _service.ListTasks().Should().BeEmpty();
    }

    [Fact]
    public async Task PauseAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.PauseAsync("not-exist-task");

        result.Should().BeFalse();
    }

    [Fact]
    public async Task ResumeAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.ResumeAsync("not-exist-task");

        result.Should().BeFalse();
    }

    [Fact]
    public async Task RemoveAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.RemoveAsync("not-exist-task", deleteData: false);

        result.Should().BeFalse();
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _service.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
