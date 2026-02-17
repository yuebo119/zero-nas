using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 配额仓储实现
/// 提供用户配额数据的持久化操作，支持缓存
/// </summary>
public class QuotaRepository : IQuotaRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IMemoryCache _cache;
    private readonly ILogger<QuotaRepository> _logger;

    // 缓存键前缀
    private const string QuotaByUserIdCacheKeyPrefix = "repo:quota:user:";

    // 缓存过期时间
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);

    public QuotaRepository(
        AppDbContext dbContext,
        IMemoryCache cache,
        ILogger<QuotaRepository> logger)
    {
        _dbContext = dbContext;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// 根据用户 ID 获取配额
    /// </summary>
    public async Task<UserQuota?> GetByUserIdAsync(string userId)
    {
        var cacheKey = $"{QuotaByUserIdCacheKeyPrefix}{userId}";

        if (_cache.TryGetValue(cacheKey, out UserQuota? cachedQuota))
        {
            _logger.LogDebug("从缓存获取用户配额: UserId={UserId}", userId);
            return cachedQuota;
        }

        var quota = await _dbContext.UserQuotas
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.UserId == userId);

        if (quota != null)
        {
            _cache.Set(cacheKey, quota, CacheExpiration);
        }

        _logger.LogDebug("从数据库获取用户配额: UserId={UserId}, Found={Found}", userId, quota != null);
        return quota;
    }

    /// <summary>
    /// 根据 ID 获取配额
    /// </summary>
    public async Task<UserQuota?> GetByIdAsync(string id)
    {
        return await _dbContext.UserQuotas
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == id);
    }

    /// <summary>
    /// 创建用户配额
    /// </summary>
    public async Task<UserQuota> CreateAsync(UserQuota quota)
    {
        quota.CreatedAt = DateTime.UtcNow;
        quota.UpdatedAt = DateTime.UtcNow;

        _dbContext.UserQuotas.Add(quota);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(quota.UserId);
        _logger.LogInformation("创建用户配额: UserId={UserId}, StorageLimit={StorageLimit}",
            quota.UserId, quota.StorageLimit);

        return quota;
    }

    /// <summary>
    /// 更新用户配额
    /// </summary>
    public async Task UpdateAsync(UserQuota quota)
    {
        quota.UpdatedAt = DateTime.UtcNow;

        _dbContext.UserQuotas.Update(quota);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(quota.UserId);
        _logger.LogInformation("更新用户配额: UserId={UserId}", quota.UserId);
    }

    /// <summary>
    /// 删除用户配额
    /// </summary>
    public async Task<bool> DeleteByUserIdAsync(string userId)
    {
        var quota = await _dbContext.UserQuotas.FirstOrDefaultAsync(q => q.UserId == userId);
        if (quota == null)
        {
            _logger.LogWarning("删除用户配额失败，配额不存在: UserId={UserId}", userId);
            return false;
        }

        _dbContext.UserQuotas.Remove(quota);
        await _dbContext.SaveChangesAsync();

        InvalidateCache(userId);
        _logger.LogInformation("删除用户配额: UserId={UserId}", userId);

        return true;
    }

    /// <summary>
    /// 检查用户是否有配额记录
    /// </summary>
    public async Task<bool> ExistsAsync(string userId)
    {
        return await _dbContext.UserQuotas.AnyAsync(q => q.UserId == userId);
    }

    /// <summary>
    /// 更新存储使用量
    /// </summary>
    public async Task UpdateStorageUsedAsync(string userId, long storageUsed)
    {
        var quota = await _dbContext.UserQuotas.FirstOrDefaultAsync(q => q.UserId == userId);
        if (quota == null)
        {
            _logger.LogWarning("更新存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        quota.StorageUsed = storageUsed;
        quota.LastCalculatedAt = DateTime.UtcNow;
        quota.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        InvalidateCache(userId);

        _logger.LogDebug("更新存储使用量: UserId={UserId}, StorageUsed={StorageUsed}", userId, storageUsed);
    }

    /// <summary>
    /// 增加存储使用量
    /// </summary>
    public async Task IncrementStorageUsedAsync(string userId, long bytes)
    {
        var quota = await _dbContext.UserQuotas.FirstOrDefaultAsync(q => q.UserId == userId);
        if (quota == null)
        {
            _logger.LogWarning("增加存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        quota.StorageUsed += bytes;
        quota.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        InvalidateCache(userId);

        _logger.LogDebug("增加存储使用量: UserId={UserId}, Bytes={Bytes}, NewUsed={NewUsed}",
            userId, bytes, quota.StorageUsed);
    }

    /// <summary>
    /// 减少存储使用量
    /// </summary>
    public async Task DecrementStorageUsedAsync(string userId, long bytes)
    {
        var quota = await _dbContext.UserQuotas.FirstOrDefaultAsync(q => q.UserId == userId);
        if (quota == null)
        {
            _logger.LogWarning("减少存储使用量失败，配额不存在: UserId={UserId}", userId);
            return;
        }

        quota.StorageUsed = Math.Max(0, quota.StorageUsed - bytes);
        quota.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        InvalidateCache(userId);

        _logger.LogDebug("减少存储使用量: UserId={UserId}, Bytes={Bytes}, NewUsed={NewUsed}",
            userId, bytes, quota.StorageUsed);
    }

    /// <summary>
    /// 获取所有配额记录
    /// </summary>
    public async Task<IEnumerable<UserQuota>> GetAllAsync()
    {
        return await _dbContext.UserQuotas
            .AsNoTracking()
            .ToListAsync();
    }

    /// <summary>
    /// 获取接近配额限制的用户配额列表
    /// </summary>
    public async Task<IEnumerable<UserQuota>> GetNearLimitQuotasAsync(double thresholdPercent)
    {
        var upperThreshold = 95.0; // 达到限制的阈值

        var quotas = await _dbContext.UserQuotas
            .AsNoTracking()
            .Where(q => !q.UnlimitedStorage && q.StorageLimit > 0)
            .ToListAsync();

        // UsagePercent 是计算属性，无法在 SQL 中评估，必须在内存中过滤
        return quotas.Where(q => q.UsagePercent >= thresholdPercent && q.UsagePercent < upperThreshold).ToList();
    }

    /// <summary>
    /// 获取达到配额限制的用户配额列表
    /// </summary>
    public async Task<IEnumerable<UserQuota>> GetAtLimitQuotasAsync(double thresholdPercent)
    {
        var quotas = await _dbContext.UserQuotas
            .AsNoTracking()
            .Where(q => !q.UnlimitedStorage && q.StorageLimit > 0)
            .ToListAsync();

        return quotas.Where(q => q.UsagePercent >= thresholdPercent).ToList();
    }

    /// <summary>
    /// 记录存储使用历史
    /// </summary>
    public async Task RecordStorageUsageHistoryAsync(StorageUsageHistory history)
    {
        history.Id = Guid.NewGuid().ToString();
        _dbContext.StorageUsageHistories.Add(history);
        await _dbContext.SaveChangesAsync();

        _logger.LogDebug("记录存储使用历史: UserId={UserId}, Date={Date}, StorageUsed={StorageUsed}",
            history.UserId, history.RecordedAt, history.StorageUsed);
    }

    /// <summary>
    /// 批量记录存储使用历史
    /// </summary>
    public async Task RecordStorageUsageHistoriesAsync(IEnumerable<StorageUsageHistory> histories)
    {
        var historyList = histories.ToList();
        foreach (var history in historyList)
        {
            history.Id = Guid.NewGuid().ToString();
        }

        _dbContext.StorageUsageHistories.AddRange(historyList);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("批量记录存储使用历史: Count={Count}", historyList.Count);
    }

    /// <summary>
    /// 获取用户存储使用历史
    /// </summary>
    public async Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, int days = 30)
    {
        var startDate = DateTime.UtcNow.Date.AddDays(-days);

        return await _dbContext.StorageUsageHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId && h.RecordedAt >= startDate)
            .OrderBy(h => h.RecordedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 获取用户指定时间范围内的存储使用历史
    /// </summary>
    public async Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, DateTime startDate, DateTime endDate)
    {
        return await _dbContext.StorageUsageHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId && h.RecordedAt >= startDate && h.RecordedAt < endDate)
            .OrderBy(h => h.RecordedAt)
            .ToListAsync();
    }

    /// <summary>
    /// 添加存储使用历史记录
    /// </summary>
    public async Task AddStorageUsageHistoryAsync(string userId, long storageUsed, DateTime recordedAt)
    {
        var history = new StorageUsageHistory
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            StorageUsed = storageUsed,
            RecordedAt = recordedAt.Date
        };

        _dbContext.StorageUsageHistories.Add(history);
        await _dbContext.SaveChangesAsync();

        _logger.LogDebug("添加存储使用历史: UserId={UserId}, Date={Date}, StorageUsed={StorageUsed}",
            userId, recordedAt.Date, storageUsed);
    }

    /// <summary>
    /// 删除指定日期之前的存储使用历史
    /// </summary>
    public async Task<int> DeleteStorageUsageHistoryBeforeDateAsync(DateTime beforeDate)
    {
        var deletedCount = await _dbContext.StorageUsageHistories
            .Where(h => h.RecordedAt < beforeDate)
            .ExecuteDeleteAsync();

        if (deletedCount > 0)
        {
            _logger.LogInformation("删除存储使用历史: Count={Count}, BeforeDate={BeforeDate}",
                deletedCount, beforeDate);
        }

        return deletedCount;
    }

    /// <summary>
    /// 清理过期的存储使用历史
    /// </summary>
    public async Task<int> CleanupOldHistoryAsync(int retentionDays = 90)
    {
        var cutoffDate = DateTime.UtcNow.Date.AddDays(-retentionDays);
        return await DeleteStorageUsageHistoryBeforeDateAsync(cutoffDate);
    }

    #region 私有方法

    /// <summary>
    /// 使缓存失效
    /// </summary>
    private void InvalidateCache(string userId)
    {
        var cacheKey = $"{QuotaByUserIdCacheKeyPrefix}{userId}";
        _cache.Remove(cacheKey);
        _logger.LogDebug("用户配额缓存已清除: UserId={UserId}", userId);
    }

    #endregion
}
