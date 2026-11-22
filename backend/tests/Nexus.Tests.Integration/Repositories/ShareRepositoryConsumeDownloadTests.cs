using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// 分享下载配额占用的原子性测试。
/// 缺陷背景：原实现先读 AccessCount 判断上限、再单独 UPDATE 自增，
/// 并发下载会同时通过检查，实际下载次数可超过 MaxDownloads。
/// </summary>
public class ShareRepositoryConsumeDownloadTests : RepositoryTestBase
{
    private readonly ShareRepository _repository;

    public ShareRepositoryConsumeDownloadTests()
    {
        _repository = new ShareRepository(PalormPool);
    }

    private async Task<ShareLink> CreateShareAsync(int? maxDownloads, int accessCount = 0)
    {
        var user = await CreateTestUserAsync();
        var share = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = Guid.NewGuid().ToString("N"),
            FileId = Guid.NewGuid().ToString(),
            CreatedBy = user.Id,
            MaxDownloads = maxDownloads,
            AccessCount = accessCount,
            CreatedAt = DateTime.UtcNow
        };
        await _repository.CreateAsync(share);
        return share;
    }

    [Fact]
    public async Task 未设上限_每次都能占用且计数递增()
    {
        var share = await CreateShareAsync(maxDownloads: null);

        (await _repository.TryConsumeDownloadAsync(share.Id)).Should().BeTrue();
        (await _repository.TryConsumeDownloadAsync(share.Id)).Should().BeTrue();

        var reloaded = await _repository.GetByIdAsync(share.Id);
        reloaded!.AccessCount.Should().Be(2);
    }

    [Fact]
    public async Task 达到上限_占用失败且计数不再增加()
    {
        var share = await CreateShareAsync(maxDownloads: 1);

        (await _repository.TryConsumeDownloadAsync(share.Id)).Should().BeTrue();
        (await _repository.TryConsumeDownloadAsync(share.Id)).Should().BeFalse();

        var reloaded = await _repository.GetByIdAsync(share.Id);
        reloaded!.AccessCount.Should().Be(1);
    }

    [Fact]
    public async Task 并发占用_成功次数恰好等于上限()
    {
        const int limit = 5;
        var share = await CreateShareAsync(maxDownloads: limit);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => _repository.TryConsumeDownloadAsync(share.Id)));

        results.Count(r => r).Should().Be(limit, "并发下成功占用次数不能超过 MaxDownloads");

        var reloaded = await _repository.GetByIdAsync(share.Id);
        reloaded!.AccessCount.Should().Be(limit);
    }

    [Fact]
    public async Task 链接不存在_占用失败()
    {
        (await _repository.TryConsumeDownloadAsync(Guid.NewGuid().ToString())).Should().BeFalse();
    }
}
