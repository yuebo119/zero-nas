using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 分享下载（ZIP 打包）的取消语义测试。
/// 背景：批量/文件夹分享会把全部命中文件逐一读入 ZIP，是分享链路里最重的一段；
/// 逐项兜底 catch(Exception) 会把取消当成「这个文件打包失败」吞掉，
/// 然后继续把剩下的文件全部打包完。
/// </summary>
public class ShareServiceDownloadCancellationTests : IDisposable
{
    private readonly string _file1;
    private readonly string _file2;
    private readonly IShareRepository _shareRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly ShareLink _shareLink;

    public ShareServiceDownloadCancellationTests()
    {
        _file1 = Path.GetTempFileName();
        _file2 = Path.GetTempFileName();
        File.WriteAllText(_file1, "payload-1");
        File.WriteAllText(_file2, "payload-2");

        _shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = "token-1",
            FileId = "f1,f2",
            CreatedBy = "owner-1",
            Password = null,
            ExpiresAt = null,
            MaxDownloads = null,
            AccessCount = 0,
            IsBatch = true,
            CreatedAt = DateTime.UtcNow
        };

        _shareRepository = Substitute.For<IShareRepository>();
        _fileRepository = Substitute.For<IFileRepository>();
        _storageProvider = Substitute.For<IStorageProvider>();

        _shareRepository.GetByTokenAsync(_shareLink.Token, Arg.Any<CancellationToken>())
            .Returns(_shareLink);
        _shareRepository.TryConsumeDownloadAsync(_shareLink.Id, Arg.Any<CancellationToken>())
            .Returns(true);

        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>())
            .Returns([
                new FileItem
                {
                    Id = "f1", Name = "a.txt", Path = "/a.txt", PhysicalPath = _file1,
                    Size = 9, MimeType = "text/plain", IsDirectory = false, IsDeleted = false,
                    OwnerId = "owner-1", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
                },
                new FileItem
                {
                    Id = "f2", Name = "b.txt", Path = "/b.txt", PhysicalPath = _file2,
                    Size = 9, MimeType = "text/plain", IsDirectory = false, IsDeleted = false,
                    OwnerId = "owner-1", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
                }
            ]);

        _storageProvider.ReadAsync(Arg.Any<string>())
            .Returns(_ => new MemoryStream("payload-1"u8.ToArray()));
    }

    public void Dispose()
    {
        try { File.Delete(_file1); } catch { /* 清理失败不影响结论 */ }
        try { File.Delete(_file2); } catch { /* 同上 */ }
    }

    private ShareService CreateService() => new(
        _shareRepository,
        _fileRepository,
        _storageProvider,
        Substitute.For<IAuthService>(),
        NullLogger<ShareService>.Instance);

    [Fact]
    public async Task 已取消的令牌_分享下载应拒绝()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.DownloadByShareAsync(_shareLink.Token, null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// 精确锁定「打包循环内」的取消：令牌在取到分享记录之后才被取消，
    /// 此时入口检查已通过，只有循环内检查或 CopyToAsync 的令牌能拦住打包。
    /// 若取消被逐项兜底吃掉，方法会正常返回一个 ZIP。
    /// </summary>
    [Fact]
    public async Task 取到条目后取消_应停止打包而非继续打完()
    {
        using var cts = new CancellationTokenSource();

        // 模拟「客户端在分享记录已取出、开始打包前断开」
        _shareRepository.GetByTokenAsync(_shareLink.Token, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return _shareLink;
            });

        var service = CreateService();

        var act = async () => await service.DownloadByShareAsync(_shareLink.Token, null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();

        // 反向断言：取消后不应继续读取任何文件内容
        await _storageProvider.DidNotReceive().ReadAsync(Arg.Any<string>());
    }
}