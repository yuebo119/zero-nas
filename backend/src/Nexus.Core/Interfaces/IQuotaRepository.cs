using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 配额仓储接口
/// 提供用户配额数据的持久化操作
/// </summary>
public interface IQuotaRepository
{
    /// <summary>
    /// 根据用户 ID 获取配额
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户配额，不存在时返回 null</returns>
    Task<UserQuota?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取配额
    /// </summary>
    /// <param name="id">配额 ID</param>
    /// <returns>用户配额，不存在时返回 null</returns>
    Task<UserQuota?> GetByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 创建用户配额
    /// </summary>
    /// <param name="quota">配额实体</param>
    /// <returns>创建的配额</returns>
    Task<UserQuota> CreateAsync(UserQuota quota, CancellationToken ct = default);
    /// <summary>
    /// 更新用户配额
    /// </summary>
    /// <param name="quota">配额实体</param>
    Task UpdateAsync(UserQuota quota, CancellationToken ct = default);
    /// <summary>
    /// 删除用户配额
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteByUserIdAsync(string userId, CancellationToken ct = default);

    /// <summary>
    /// 原子增减已用存储（单条 SQL，并发上传不丢更新；delta 为负时钳制在 0 以上）
    /// </summary>
    Task<int> AdjustStorageUsedAsync(string userId, long deltaBytes, CancellationToken ct = default);

    /// <summary>
    /// 原子预留存储空间；只有已用与预留总和加上本次请求仍不超限时才成功。
    /// </summary>
    Task<bool> TryReserveStorageAsync(string userId, long bytes, CancellationToken ct = default);

    /// <summary>
    /// 释放原子预留，失败或取消时调用。
    /// </summary>
    Task ReleaseStorageReservationAsync(string userId, long bytes, CancellationToken ct = default);
    /// <summary>
    /// 检查用户是否有配额记录
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>是否存在</returns>
    Task<bool> ExistsAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 更新存储使用量
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="storageUsed">新的存储使用量</param>
    Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken ct = default);
    /// <summary>
    /// 增加存储使用量
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">增加的字节数</param>
    Task IncrementStorageUsedAsync(string userId, long bytes, CancellationToken ct = default);
    /// <summary>
    /// 减少存储使用量
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">减少的字节数</param>
    Task DecrementStorageUsedAsync(string userId, long bytes, CancellationToken ct = default);
    /// <summary>
    /// 获取所有配额记录
    /// </summary>
    /// <returns>配额列表</returns>
    Task<IEnumerable<UserQuota>> GetAllAsync(CancellationToken ct = default);
    /// <summary>
    /// 获取接近配额限制的用户配额列表
    /// </summary>
    /// <param name="thresholdPercent">阈值百分比（如 80 表示 80%）</param>
    /// <returns>配额列表</returns>
    Task<IEnumerable<UserQuota>> GetNearLimitQuotasAsync(double thresholdPercent, CancellationToken ct = default);
    /// <summary>
    /// 获取达到配额限制的用户配额列表
    /// </summary>
    /// <param name="thresholdPercent">阈值百分比（如 95 表示 95%）</param>
    /// <returns>配额列表</returns>
    Task<IEnumerable<UserQuota>> GetAtLimitQuotasAsync(double thresholdPercent, CancellationToken ct = default);
    /// <summary>
    /// 记录存储使用历史
    /// </summary>
    /// <param name="history">历史记录</param>
    Task RecordStorageUsageHistoryAsync(StorageUsageHistory history, CancellationToken ct = default);
    /// <summary>
    /// 批量记录存储使用历史
    /// </summary>
    /// <param name="histories">历史记录列表</param>
    Task RecordStorageUsageHistoriesAsync(IEnumerable<StorageUsageHistory> histories, CancellationToken ct = default);
    /// <summary>
    /// 获取用户存储使用历史
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="days">天数</param>
    /// <returns>历史记录列表</returns>
    Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, int days = 30, CancellationToken ct = default);
    /// <summary>
    /// 获取用户指定时间范围内的存储使用历史
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="startDate">开始日期</param>
    /// <param name="endDate">结束日期</param>
    /// <returns>历史记录列表</returns>
    Task<IEnumerable<StorageUsageHistory>> GetStorageUsageHistoryAsync(string userId, DateTime startDate, DateTime endDate, CancellationToken ct = default);
    /// <summary>
    /// 添加存储使用历史记录
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="storageUsed">存储使用量</param>
    /// <param name="recordedAt">记录日期</param>
    Task AddStorageUsageHistoryAsync(string userId, long storageUsed, DateTime recordedAt, CancellationToken ct = default);
    /// <summary>
    /// 删除指定日期之前的存储使用历史
    /// </summary>
    /// <param name="beforeDate">截止日期</param>
    /// <returns>删除的记录数</returns>
    Task<int> DeleteStorageUsageHistoryBeforeDateAsync(DateTime beforeDate, CancellationToken ct = default);
    /// <summary>
    /// 清理过期的存储使用历史
    /// </summary>
    /// <param name="retentionDays">保留天数</param>
    /// <returns>删除的记录数</returns>
    Task<int> CleanupOldHistoryAsync(int retentionDays = 90, CancellationToken ct = default);
}
