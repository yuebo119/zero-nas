using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 配额仓储实现（PalORM）
/// 提供用户配额数据的持久化操作，支持缓存
/// </summary>
public class QuotaRepository(
    PalSessionPool pool,
    IMemoryCache cache,
    ILogger<QuotaRepository> logger) : IQuotaRepository
{
    private readonly PalSessionPool _pool = pool;
    private readonly IMemoryCache _cache = cache;
    private readonly ILogger<QuotaRepository> _logger = logger;

    // 缓存键前缀
    private const string QuotaByUserIdCacheKeyPrefix = "repo:quota:user:";

    // 缓存过期时间
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    public async Task<UserQuota?> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var cacheKey = $"{QuotaByUserIdCacheKeyPrefix}{userId}";

        if (_cache.TryGetValue(cacheKey, out UserQuota? cachedQuota))
        {
            _logger.LogTrace("从缓存获取用户配额: UserId={UserId}", userId);
            return cachedQuota;
        }

        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<UserQuota>().Where($"UserId = {userId}").ToListAsync(ct);
        var quota = rows.FirstOrDefault();

        if (quota != null)
        {
            _cache.Set(cacheKey, quota, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取用户配额: UserId={UserId}, Found={Found}", userId, quota != null);
        return quota;
    }

    public async Task<UserQuota?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<UserQuota>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<UserQuota> CreateAsync(UserQuota quota, CancellationToken ct = default)
    {
        quota.CreatedAt = DateTime.UtcNow;
        quota.UpdatedAt = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(quota, ct);

        InvalidateCache(quota.UserId);
        _logger.LogInformation("创建用户配额: UserId={UserId}, StorageLimit={StorageLimit}",
            quota.UserId, quota.StorageLimit);

        return quota;
    }

    public async Task UpdateAsync(UserQuota quota, CancellationToken ct = default)
    {
        quota.UpdatedAt = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(quota, ct);

        InvalidateCache(quota.UserId);
        _logger.LogInformation("更新用户配额: UserId={UserId}", quota.UserId);
    }

    public async Task<bool> DeleteByUserIdAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var count = await db.ExecuteAsync($"DELETE FROM UserQuotas WHERE UserId = {userId}", ct);

        if (count == 0)
        {
            _logger.LogWarning("删除用户配额失败，配额不存在: UserId={UserId}", userId);
            return false;
        }

        InvalidateCache(userId);
        _logger.LogInformation("删除用户配额: UserId={UserId}", userId);
        return true;
    }

    public async Task<int> AdjustStorageUsedAsync(string userId, long deltaBytes, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // 单条原子 SQL：读-改-写拆成两条会被并发上传丢更新（配额可被超支）。
        // SQLite 的 MAX(a, b) 两参数形式把负增量结果钳制在 0 以上。
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(FormattableStringFactory.Create(
            "UPDATE UserQuotas SET StorageUsed = MAX(0, StorageUsed + {0}), " +
            "LastCalculatedAt = {1}, UpdatedAt = {1} WHERE UserId = {2}",
            deltaBytes, now, userId), ct);

        InvalidateCache(userId);
        return affected;
    }

    public async Task<bool> TryReserveStorageAsync(string userId, long bytes, CancellationToken ct = default)
    {
        if (bytes <= 0) return true;
        var now = DateTime.UtcNow;
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(FormattableStringFactory.Create(
            "UPDATE UserQuotas SET ReservedBytes = COALESCE(ReservedBytes, 0) + {0}, UpdatedAt = {1} "
            + "WHERE UserId = {2} AND (UnlimitedStorage = 1 OR StorageLimit < 0 "
            + "OR COALESCE(StorageUsed, 0) + COALESCE(ReservedBytes, 0) + {0} <= StorageLimit)",
            bytes, now, userId), ct);
        InvalidateCache(userId);
        return affected > 0;
    }

    public async Task ReleaseStorageReservationAsync(string userId, long bytes, CancellationToken ct = default)
    {
        if (bytes <= 0) return;
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "UPDATE UserQuotas SET ReservedBytes = MAX(0, COALESCE(ReservedBytes, 0) - {0}), UpdatedAt = {1} WHERE UserId = {2}",
            bytes, DateTime.UtcNow, userId), ct);
        InvalidateCache(userId);
    }

    public async Task<bool> ExistsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.CountAsync<UserQuota>($"UserId = {userId}", ct) > 0;
    }

    public async Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            $"UPDATE UserQuotas SET StorageUsed = {storageUsed}, LastCalculatedAt = {now}, UpdatedAt = {now} WHERE UserId = {userId}",
            ct);

        if (affected == 0)
        {
            _logger.LogWarning("更新存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        InvalidateCache(userId);
        _logger.LogDebug("更新存储使用量: UserId={UserId}, StorageUsed={StorageUsed}", userId, storageUsed);
    }

    public async Task IncrementStorageUsedAsync(string userId, long bytes, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            $"UPDATE UserQuotas SET StorageUsed = StorageUsed + {bytes}, UpdatedAt = {DateTime.UtcNow} WHERE UserId = {userId}",
            ct);

        if (affected == 0)
        {
            _logger.LogWarning("增加存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        InvalidateCache(userId);
        _logger.LogDebug("增加存储使用量: UserId={UserId}, Bytes={Bytes}", userId, bytes);
    }

    public async Task DecrementStorageUsedAsync(string userId, long bytes, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var affected = await db.ExecuteAsync(
            $"UPDATE UserQuotas SET StorageUsed = MAX(0, StorageUsed - {bytes}), UpdatedAt = {DateTime.UtcNow} WHERE UserId = {userId}",
            ct);

        if (affected == 0)
        {
            _logger.LogWarning("减少存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        InvalidateCache(userId);
        _logger.LogDebug("减少存储使用量: UserId={UserId}, Bytes={Bytes}", userId, bytes);
    }

    public async Task<IEnumerable<UserQuota>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<UserQuota>().ToListAsync(ct);
    }

    public async Task<IEnumerable<UserQuota>> GetNearLimitQuotasAsync(double thresholdPercent, CancellationToken ct = default)
    {
        var upperThreshold = 95.0;

        await using var db = await _pool.RentAsync(ct);
        return await db.From<UserQuota>()
            .Where($"UnlimitedStorage = {false} AND StorageLimit > 0")
            .Where($"CAST(StorageUsed AS REAL) / StorageLimit * 100 >= {thresholdPercent}")
            .Where($"CAST(StorageUsed AS REAL) / StorageLimit * 100 < {upperThreshold}")
            .ToListAsync(ct);
    }

    public async Task<IEnumerable<UserQuota>> GetAtLimitQuotasAsync(double thresholdPercent, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<UserQuota>()
            .Where($"UnlimitedStorage = {false} AND StorageLimit > 0")
            .Where($"CAST(StorageUsed AS REAL) / StorageLimit * 100 >= {thresholdPercent}")
            .ToListAsync(ct);
    }

    public async Task RecordStorageUsageHistoryAsync(StorageUsageHistory history, CancellationToken ct = default)
    {
        history.Id = Guid.NewGuid().ToString();
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(history, ct);

        _logger.LogDebug("记录存储使用历史: UserId={UserId}, Date={Date}, StorageUsed={StorageUsed}",
            history.UserId, history.RecordedAt, history.StorageUsed);
    }

    public async Task RecordStorageUsageHistoriesAsync(IEnumerable<StorageUsageHistory> histories, CancellationToken ct = default)
    {
        var historyList = histories.ToList();
        foreach (var history in historyList)
        {
            history.Id = Guid.NewGuid().ToString();
        }

        await using var db = await _pool.RentAsync(ct);
        // 第二参数为批量大小（非 CancellationToken）
        await db.BulkInsertAsync(historyList, 500, ct);

        _logger.LogInformation("批量记录存储使用历史: Count={Count}", historyList.Count);
    }

    public async Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, int days = 30, CancellationToken ct = default)
    {
        var startDate = DateTime.UtcNow.Date.AddDays(-days);

        await using var db = await _pool.RentAsync(ct);
        return await db.From<StorageUsageHistory>()
            .Where($"UserId = {userId} AND RecordedAt >= {startDate}")
            .OrderBy(h => h.RecordedAt)
            .ToListAsync(ct);
    }

    public async Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<StorageUsageHistory>()
            .Where($"UserId = {userId} AND RecordedAt >= {startDate} AND RecordedAt < {endDate}")
            .OrderBy(h => h.RecordedAt)
            .ToListAsync(ct);
    }

    public async Task AddStorageUsageHistoryAsync(string userId, long storageUsed, DateTime recordedAt, CancellationToken ct = default)
    {
        var history = new StorageUsageHistory
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            StorageUsed = storageUsed,
            RecordedAt = recordedAt.Date
        };

        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(history, ct);

        _logger.LogDebug("添加存储使用历史: UserId={UserId}, Date={Date}, StorageUsed={StorageUsed}",
            userId, recordedAt.Date, storageUsed);
    }

    public async Task<int> DeleteStorageUsageHistoryBeforeDateAsync(DateTime beforeDate, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var deletedCount = await db.ExecuteAsync(
            $"DELETE FROM StorageUsageHistories WHERE RecordedAt < {beforeDate}", ct);

        if (deletedCount > 0)
        {
            _logger.LogInformation("删除存储使用历史: Count={Count}, BeforeDate={BeforeDate}",
                deletedCount, beforeDate);
        }

        return deletedCount;
    }

    public async Task<int> CleanupOldHistoryAsync(int retentionDays = 90, CancellationToken ct = default)
    {
        var cutoffDate = DateTime.UtcNow.Date.AddDays(-retentionDays);
        return await DeleteStorageUsageHistoryBeforeDateAsync(cutoffDate);
    }

    #region 私有方法

    private void InvalidateCache(string userId)
    {
        var cacheKey = $"{QuotaByUserIdCacheKeyPrefix}{userId}";
        _cache.Remove(cacheKey);
        _logger.LogDebug("用户配额缓存已清除: UserId={UserId}", userId);
    }

    #endregion
}
