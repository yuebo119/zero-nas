using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.Helpers;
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

    /// <summary>
    /// 构造最小 v1 单文件种子。单文件种子的文件路径直接取自 name，
    /// MonoTorrent 3.0.2 不对其做路径校验，因此这是路径穿越的入口。
    /// </summary>
    private static byte[] BuildSingleFileTorrent(string name, int length = 4)
    {
        static byte[] BStr(string value)
        {
            var utf8 = Encoding.UTF8.GetBytes(value);
            return [.. Encoding.ASCII.GetBytes($"{utf8.Length}:"), .. utf8];
        }

        var info = new List<byte> { (byte)'d' };
        info.AddRange(BStr("length"));
        info.AddRange(Encoding.ASCII.GetBytes($"i{length}e"));
        info.AddRange(BStr("name"));
        info.AddRange(BStr(name));
        info.AddRange(BStr("piece length"));
        info.AddRange(Encoding.ASCII.GetBytes("i16384e"));
        info.AddRange(BStr("pieces"));
        info.AddRange(Encoding.ASCII.GetBytes("20:"));
        info.AddRange(new byte[20]);
        info.Add((byte)'e');

        var torrent = new List<byte> { (byte)'d' };
        torrent.AddRange(BStr("info"));
        torrent.AddRange(info);
        torrent.Add((byte)'e');
        return [.. torrent];
    }

    private static string WriteTorrentUnderStorageRoot(string name)
    {
        Directory.CreateDirectory(PathHelper.StorageRoot);
        var path = Path.Combine(PathHelper.StorageRoot, "torrent-test-" + Guid.NewGuid().ToString("N") + ".torrent");
        File.WriteAllBytes(path, BuildSingleFileTorrent(name));
        return path;
    }

    [Fact]
    public async Task AddTorrentFileAsync_WithEscapingSingleFileName_ShouldBeForbidden()
    {
        // name 里的 .. 会让文件落到下载根之外（任意文件写），必须在建任务前拒绝
        var torrentPath = WriteTorrentUnderStorageRoot(@"..\..\escaped-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var act = async () => await _service.AddTorrentFileAsync(
                torrentPath, "user-1", PathHelper.StorageRoot);

            await act.Should().ThrowAsync<UnauthorizedAccessException>(
                "种子内部路径越出下载根时必须拒绝");
            _service.ListTasks("user-1").Should().BeEmpty("被拒绝的任务不应残留");
        }
        finally
        {
            File.Delete(torrentPath);
        }
    }

    [Fact]
    public async Task AddTorrentFileAsync_WithNormalSingleFileName_ShouldSucceed()
    {
        var torrentPath = WriteTorrentUnderStorageRoot("safe-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var taskId = await _service.AddTorrentFileAsync(torrentPath, "user-1", PathHelper.StorageRoot);

            taskId.Should().NotBeNullOrWhiteSpace();
            _service.ListTasks("user-1").Should().ContainSingle(t => t.TaskId == taskId);
        }
        finally
        {
            File.Delete(torrentPath);
        }
    }

    [Fact]
    public async Task AddTorrentFileAsync_WithAbsoluteName_ShouldBeForbidden()
    {
        var torrentPath = WriteTorrentUnderStorageRoot("C:\\Windows\\Temp\\abs-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var act = async () => await _service.AddTorrentFileAsync(
                torrentPath, "user-1", PathHelper.StorageRoot);

            await act.Should().ThrowAsync<UnauthorizedAccessException>("绝对路径不能作为下载目标");
        }
        finally
        {
            File.Delete(torrentPath);
        }
    }

    [Fact]
    public async Task AddMagnetAsync_WithEmptyLink_ShouldThrow()
    {
        var act = async () => await _service.AddMagnetAsync("", "user-1");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AddMagnetAsync_WithGarbageLink_ShouldThrow()
    {
        var act = async () => await _service.AddMagnetAsync("这不是磁力链接", "user-1");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AddTorrentFileAsync_WithMissingFile_ShouldThrow()
    {
        var act = async () => await _service.AddTorrentFileAsync(
            Path.Combine(Path.GetTempPath(), "not-exist-" + Guid.NewGuid().ToString("N") + ".torrent"),
            "user-1",
            PathHelper.StorageRoot);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task AddTorrentFileAsync_NonAdmin_OutsideStorageRoot_ShouldBeForbidden()
    {
        // 系统临时目录下的真实文件：非管理员不应能把它当种子加载
        var tempFile = Path.Combine(Path.GetTempPath(), "torrent-" + Guid.NewGuid().ToString("N") + ".torrent");
        await File.WriteAllTextAsync(tempFile, "not a torrent");
        try
        {
            var act = async () => await _service.AddTorrentFileAsync(tempFile, "user-1", PathHelper.StorageRoot);

            await act.Should().ThrowAsync<UnauthorizedAccessException>(
                "非管理员只能加载存储根内的种子文件");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void ListTasks_Initially_ShouldBeEmpty()
    {
        _service.ListTasks("user-1").Should().BeEmpty();
    }

    [Fact]
    public async Task PauseAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.PauseAsync("not-exist-task", "user-1");

        result.Should().BeFalse();
    }

    [Fact]
    public async Task ResumeAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.ResumeAsync("not-exist-task", "user-1");

        result.Should().BeFalse();
    }

    [Fact]
    public async Task RemoveAsync_UnknownTask_ShouldReturnFalse()
    {
        var result = await _service.RemoveAsync("not-exist-task", deleteData: false, "user-1");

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
