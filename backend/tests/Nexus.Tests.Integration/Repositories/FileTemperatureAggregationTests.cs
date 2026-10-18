using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// FileRepository 冷热聚合集成测试（P2-16 锁定测试）
/// 真实 SQLite 验证 COALESCE(LastAccessAt, CreatedAt) 归桶与参数化安全
/// </summary>
public class FileTemperatureAggregationTests : RepositoryTestBase
{
    private readonly FileRepository _repository;

    public FileTemperatureAggregationTests()
    {
        _repository = new FileRepository(PalormPool);
    }

    [Fact]
    public async Task GetTemperatureAggregatesAsync_应按访问时间分桶()
    {
        var user = await CreateTestUserAsync();
        var now = DateTime.UtcNow;

        await CreateFileAsync(user.Id, "hot.bin", 100, lastAccessAt: now.AddDays(-1));
        await CreateFileAsync(user.Id, "warm.bin", 200, lastAccessAt: now.AddDays(-60));
        await CreateFileAsync(user.Id, "cold.bin", 400, lastAccessAt: now.AddDays(-120));
        // 从未访问：按创建时间归桶（200 天前创建 → Cold）
        await CreateFileAsync(user.Id, "never.bin", 800, lastAccessAt: null, createdAt: now.AddDays(-200));

        var result = await _repository.GetTemperatureAggregatesAsync(
            now.AddDays(-30), now.AddDays(-90), userId: null);

        result.Hot.FileCount.Should().Be(1);
        result.Hot.TotalSize.Should().Be(100);

        result.Warm.FileCount.Should().Be(1);
        result.Warm.TotalSize.Should().Be(200);

        result.Cold.FileCount.Should().Be(2, "90 天以上 + 从未访问按创建时间归入");
        result.Cold.TotalSize.Should().Be(1200);

        result.TotalSize.Should().Be(1500);
    }

    [Fact]
    public async Task GetTemperatureAggregatesAsync_应按用户隔离()
    {
        var user1 = await CreateTestUserAsync();
        var user2 = await CreateTestUserAsync();
        var now = DateTime.UtcNow;

        await CreateFileAsync(user1.Id, "u1-hot.bin", 100, lastAccessAt: now);
        await CreateFileAsync(user2.Id, "u2-hot.bin", 500, lastAccessAt: now);

        var result = await _repository.GetTemperatureAggregatesAsync(
            now.AddDays(-30), now.AddDays(-90), user1.Id);

        result.Hot.FileCount.Should().Be(1);
        result.Hot.TotalSize.Should().Be(100, "只能统计指定用户的文件");
    }

    private async Task CreateFileAsync(
        string ownerId,
        string name,
        long size,
        DateTime? lastAccessAt,
        DateTime? createdAt = null)
    {
        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            Path = "/" + name,
            PhysicalPath = Path.Combine(Path.GetTempPath(), name),
            Size = size,
            Extension = Path.GetExtension(name),
            IsDirectory = false,
            OwnerId = ownerId,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            LastAccessAt = lastAccessAt
        });
    }
}
