using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// QuotaRepository 集成测试
/// 测试用户配额数据的持久化和缓存行为
/// </summary>
public class QuotaRepositoryTests : RepositoryTestBase
{
    private readonly QuotaRepository _repository;

    public QuotaRepositoryTests()
    {
        _repository = new QuotaRepository(PalormPool, Cache, CreateLogger<QuotaRepository>());
    }

    #region GetByUserIdAsync 测试

    [Fact]
    public async Task GetByUserIdAsync_存在的配额_应返回配额()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 2 * GB,
            UnlimitedStorage = false
        };
        await _repository.CreateAsync(quota);

        // Act
        var result = await _repository.GetByUserIdAsync(user.Id);

        // Assert
        result.Should().NotBeNull();
        result!.UserId.Should().Be(user.Id);
        result.StorageLimit.Should().Be(100 * GB);
        result.StorageUsed.Should().Be(10 * GB);
    }

    [Fact]
    public async Task GetByUserIdAsync_不存在的配额_应返回null()
    {
        // Act
        var result = await _repository.GetByUserIdAsync("non-existent-user-id");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetByUserIdAsync_第二次调用应从缓存获取()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 2 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        var firstResult = await _repository.GetByUserIdAsync(user.Id);
        var secondResult = await _repository.GetByUserIdAsync(user.Id);

        // Assert
        secondResult.Should().BeEquivalentTo(firstResult);
    }

    #endregion

    #region CreateAsync 测试

    [Fact]
    public async Task CreateAsync_应成功创建配额并持久化()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 50 * GB,
            StorageUsed = 0,
            SingleFileLimit = 1 * GB,
            UnlimitedStorage = false
        };

        // Act
        var createdQuota = await _repository.CreateAsync(quota);

        // Assert
        createdQuota.Should().NotBeNull();
        createdQuota.Id.Should().Be(quota.Id);
        createdQuota.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));

        // 验证持久化
        var retrievedQuota = await _repository.GetByUserIdAsync(user.Id);
        retrievedQuota.Should().NotBeNull();
        retrievedQuota!.StorageLimit.Should().Be(50 * GB);
    }

    #endregion

    #region UpdateAsync 测试

    [Fact]
    public async Task UpdateAsync_应成功更新配额()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 50 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 1 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        quota.StorageLimit = 100 * GB;
        quota.UnlimitedStorage = true;
        await _repository.UpdateAsync(quota);

        // Assert
        var updatedQuota = await _repository.GetByUserIdAsync(user.Id);
        updatedQuota.Should().NotBeNull();
        updatedQuota!.StorageLimit.Should().Be(100 * GB);
        updatedQuota.UnlimitedStorage.Should().BeTrue();
        updatedQuota.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    #endregion

    #region DeleteByUserIdAsync 测试

    [Fact]
    public async Task DeleteByUserIdAsync_存在的配额_应成功删除()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 50 * GB,
            SingleFileLimit = 1 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        var result = await _repository.DeleteByUserIdAsync(user.Id);

        // Assert
        result.Should().BeTrue();
        var deletedQuota = await _repository.GetByUserIdAsync(user.Id);
        deletedQuota.Should().BeNull();
    }

    [Fact]
    public async Task DeleteByUserIdAsync_不存在的配额_应返回false()
    {
        // Act
        var result = await _repository.DeleteByUserIdAsync("non-existent-user-id");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region UpdateStorageUsedAsync 测试

    [Fact]
    public async Task UpdateStorageUsedAsync_应更新存储使用量()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 2 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        await _repository.UpdateStorageUsedAsync(user.Id, 50 * GB);

        // Assert
        var updatedQuota = await _repository.GetByUserIdAsync(user.Id);
        updatedQuota.Should().NotBeNull();
        updatedQuota!.StorageUsed.Should().Be(50 * GB);
        updatedQuota.LastCalculatedAt.Should().NotBeNull();
        updatedQuota.LastCalculatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    #endregion

    #region IncrementStorageUsedAsync 测试

    [Fact]
    public async Task IncrementStorageUsedAsync_应增加存储使用量()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 2 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        await _repository.IncrementStorageUsedAsync(user.Id, 5 * GB);

        // Assert
        var updatedQuota = await _repository.GetByUserIdAsync(user.Id);
        updatedQuota.Should().NotBeNull();
        updatedQuota!.StorageUsed.Should().Be(15 * GB);
    }

    #endregion

    #region DecrementStorageUsedAsync 测试

    [Fact]
    public async Task DecrementStorageUsedAsync_应减少存储使用量()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 2 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        await _repository.DecrementStorageUsedAsync(user.Id, 3 * GB);

        // Assert
        var updatedQuota = await _repository.GetByUserIdAsync(user.Id);
        updatedQuota.Should().NotBeNull();
        updatedQuota!.StorageUsed.Should().Be(7 * GB);
    }

    [Fact]
    public async Task DecrementStorageUsedAsync_减少超过已用量_应设为0()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 5 * GB,
            SingleFileLimit = 2 * GB
        };
        await _repository.CreateAsync(quota);

        // Act
        await _repository.DecrementStorageUsedAsync(user.Id, 10 * GB);

        // Assert
        var updatedQuota = await _repository.GetByUserIdAsync(user.Id);
        updatedQuota.Should().NotBeNull();
        updatedQuota!.StorageUsed.Should().Be(0);
    }

    #endregion

    #region GetNearLimitQuotasAsync 测试

    [Fact]
    public async Task GetNearLimitQuotasAsync_应返回接近限制的配额()
    {
        // Arrange
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var user3 = await CreateTestUserAsync(username: "user3");

        // 用户1: 85% 使用率（接近限制）
        await _repository.CreateAsync(new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user1.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 85 * GB,
            SingleFileLimit = 2 * GB
        });

        // 用户2: 50% 使用率（正常）
        await _repository.CreateAsync(new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user2.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 50 * GB,
            SingleFileLimit = 2 * GB
        });

        // 用户3: 96% 使用率（达到限制，不在 80-95% 范围内）
        await _repository.CreateAsync(new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user3.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 96 * GB,
            SingleFileLimit = 2 * GB
        });

        // Act
        var nearLimitQuotas = await _repository.GetNearLimitQuotasAsync(80);

        // Assert
        nearLimitQuotas.Should().HaveCount(1);
        nearLimitQuotas.Should().Contain(q => q.UserId == user1.Id);
    }

    #endregion

    #region GetAtLimitQuotasAsync 测试

    [Fact]
    public async Task GetAtLimitQuotasAsync_应返回达到限制的配额()
    {
        // Arrange
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");

        // 用户1: 96% 使用率（达到限制）
        await _repository.CreateAsync(new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user1.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 96 * GB,
            SingleFileLimit = 2 * GB
        });

        // 用户2: 50% 使用率（正常）
        await _repository.CreateAsync(new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user2.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 50 * GB,
            SingleFileLimit = 2 * GB
        });

        // Act
        var atLimitQuotas = await _repository.GetAtLimitQuotasAsync(95);

        // Assert
        atLimitQuotas.Should().HaveCount(1);
        atLimitQuotas.Should().Contain(q => q.UserId == user1.Id);
    }

    #endregion

    #region 存储使用历史测试

    [Fact]
    public async Task RecordStorageUsageHistoryAsync_应成功记录历史()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var history = new StorageUsageHistory
        {
            UserId = user.Id,
            StorageUsed = 50 * GB,
            RecordedAt = DateTime.UtcNow.Date
        };

        // Act
        await _repository.RecordStorageUsageHistoryAsync(history);

        // Assert
        var histories = await _repository.GetStorageUsageHistoryAsync(user.Id);
        histories.Should().HaveCount(1);
        histories.First().StorageUsed.Should().Be(50 * GB);
    }

    [Fact]
    public async Task GetStorageUsageHistoryAsync_应返回指定天数内的历史()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        
        // 添加多条历史记录（从昨天开始往前40天）
        for (int i = 1; i <= 40; i++)
        {
            await _repository.RecordStorageUsageHistoryAsync(new StorageUsageHistory
            {
                UserId = user.Id,
                StorageUsed = i * GB,
                RecordedAt = DateTime.UtcNow.Date.AddDays(-i)
            });
        }

        // Act - 获取最近30天的历史（不包含今天，因为今天没有记录）
        var histories = await _repository.GetStorageUsageHistoryAsync(user.Id, 30);

        // Assert - 应该返回30条记录（第1天到第30天）
        histories.Should().HaveCount(30);
        histories.Should().BeInAscendingOrder(h => h.RecordedAt);
    }

    [Fact]
    public async Task CleanupOldHistoryAsync_应删除过期历史()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        
        // 添加旧历史记录（100天前）
        await _repository.RecordStorageUsageHistoryAsync(new StorageUsageHistory
        {
            UserId = user.Id,
            StorageUsed = 10 * GB,
            RecordedAt = DateTime.UtcNow.Date.AddDays(-100)
        });

        // 添加新历史记录（今天）
        await _repository.RecordStorageUsageHistoryAsync(new StorageUsageHistory
        {
            UserId = user.Id,
            StorageUsed = 20 * GB,
            RecordedAt = DateTime.UtcNow.Date
        });

        // Act
        var deletedCount = await _repository.CleanupOldHistoryAsync(90);

        // Assert
        deletedCount.Should().Be(1);
        var remainingHistories = await _repository.GetStorageUsageHistoryAsync(user.Id, 365);
        remainingHistories.Should().HaveCount(1);
        remainingHistories.First().StorageUsed.Should().Be(20 * GB);
    }

    #endregion

    #region 配置持久化正确性测试 (Property 20)

    [Fact]
    public async Task 配额配置_创建后重新查询应保持一致()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var originalQuota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 75 * GB,
            StorageUsed = 25 * GB,
            SingleFileLimit = 3 * GB,
            FileCountLimit = 10000,
            UnlimitedStorage = false
        };

        // Act
        await _repository.CreateAsync(originalQuota);
        
        // 清除缓存，强制从数据库读取
        Cache.Remove($"repo:quota:user:{user.Id}");
        
        var retrievedQuota = await _repository.GetByUserIdAsync(user.Id);

        // Assert
        retrievedQuota.Should().NotBeNull();
        retrievedQuota!.StorageLimit.Should().Be(originalQuota.StorageLimit);
        retrievedQuota.StorageUsed.Should().Be(originalQuota.StorageUsed);
        retrievedQuota.SingleFileLimit.Should().Be(originalQuota.SingleFileLimit);
        retrievedQuota.FileCountLimit.Should().Be(originalQuota.FileCountLimit);
        retrievedQuota.UnlimitedStorage.Should().Be(originalQuota.UnlimitedStorage);
    }

    [Fact]
    public async Task 配额配置_更新后重新查询应反映变更()
    {
        // Arrange
        var user = await CreateTestUserAsync();
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = 50 * GB,
            StorageUsed = 10 * GB,
            SingleFileLimit = 1 * GB,
            UnlimitedStorage = false
        };
        await _repository.CreateAsync(quota);

        // Act
        quota.StorageLimit = 200 * GB;
        quota.SingleFileLimit = 5 * GB;
        quota.UnlimitedStorage = true;
        await _repository.UpdateAsync(quota);

        // 清除缓存，强制从数据库读取
        Cache.Remove($"repo:quota:user:{user.Id}");

        var retrievedQuota = await _repository.GetByUserIdAsync(user.Id);

        // Assert
        retrievedQuota.Should().NotBeNull();
        retrievedQuota!.StorageLimit.Should().Be(200 * GB);
        retrievedQuota.SingleFileLimit.Should().Be(5 * GB);
        retrievedQuota.UnlimitedStorage.Should().BeTrue();
    }

    [Fact]
    public async Task TryReserveStorage_并发预留不得超过总配额()
    {
        var user = await CreateTestUserAsync();
        await _repository.CreateAsync(new UserQuota
        {
            UserId = user.Id,
            StorageLimit = 100 * GB,
            StorageUsed = 10 * GB
        });

        (await _repository.TryReserveStorageAsync(user.Id, 60 * GB)).Should().BeTrue();
        (await _repository.TryReserveStorageAsync(user.Id, 40 * GB)).Should().BeFalse("已用 10GB 加预留 60GB 后仅剩 30GB");

        await _repository.ReleaseStorageReservationAsync(user.Id, 60 * GB);
        (await _repository.TryReserveStorageAsync(user.Id, 40 * GB)).Should().BeTrue();
    }

    #endregion
}
