using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 配额服务接口
/// 提供存储配额的检查、消费和管理
/// </summary>
public interface IQuotaService
{
    #region 配额查询

    /// <summary>
    /// 获取用户的配额信息
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户配额信息</returns>
    Task<UserQuotaDto> GetUserQuotaAsync(string userId);

    /// <summary>
    /// 获取用户存储使用趋势
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="days">统计天数，默认 30 天</param>
    /// <returns>存储使用趋势列表</returns>
    Task<IEnumerable<StorageUsageTrendDto>> GetStorageUsageTrendAsync(string userId, int days = 30);

    /// <summary>
    /// 获取系统配额统计汇总
    /// </summary>
    /// <returns>系统配额统计信息</returns>
    Task<SystemQuotaStatsDto> GetSystemQuotaStatsAsync();

    #endregion

    #region 配额检查

    /// <summary>
    /// 检查用户是否有足够的存储空间
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="requiredBytes">所需字节数</param>
    /// <returns>配额检查结果</returns>
    Task<QuotaCheckResult> CheckStorageQuotaAsync(string userId, long requiredBytes);

    /// <summary>
    /// 原子预留存储空间；多实例并发写入时只有总占用不超限的请求成功。
    /// </summary>
    Task<bool> TryReserveStorageAsync(string userId, long bytes);

    /// <summary>
    /// 释放未完成的存储预留。
    /// </summary>
    Task ReleaseStorageReservationAsync(string userId, long bytes);

    /// <summary>
    /// 检查文件大小是否超过单文件限制
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="fileSize">文件大小（字节）</param>
    /// <returns>配额检查结果</returns>
    Task<QuotaCheckResult> CheckSingleFileLimitAsync(string userId, long fileSize);

    /// <summary>
    /// 预检查上传（同时检查存储配额和单文件限制）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="fileSize">文件大小（字节）</param>
    /// <returns>配额检查结果</returns>
    Task<QuotaCheckResult> PreCheckUploadAsync(string userId, long fileSize);

    /// <summary>
    /// 批量预检查上传
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="files">文件信息列表</param>
    /// <returns>批量预检查结果</returns>
    Task<BatchPreCheckUploadResult> BatchPreCheckUploadAsync(string userId, IEnumerable<PreCheckUploadFileInfo> files);

    #endregion

    #region 配额消费和释放

    /// <summary>
    /// 消费存储空间（上传成功后调用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">消费的字节数</param>
    Task ConsumeStorageAsync(string userId, long bytes);

    /// <summary>
    /// 释放存储空间（删除文件后调用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">释放的字节数</param>
    Task ReleaseStorageAsync(string userId, long bytes);

    /// <summary>
    /// 重新计算用户存储使用量
    /// 遍历用户所有文件，重新计算总使用量
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>重新计算后的存储使用量（字节）</returns>
    Task<long> RecalculateStorageUsedAsync(string userId);

    #endregion

    #region 配额管理

    /// <summary>
    /// 更新用户配额设置
    /// </summary>
    /// <param name="adminId">管理员用户 ID</param>
    /// <param name="userId">目标用户 ID</param>
    /// <param name="request">更新请求</param>
    /// <exception cref="Exceptions.UserNotFoundException">用户不存在时抛出</exception>
    /// <exception cref="Exceptions.PermissionDeniedException">操作者无权限时抛出</exception>
    /// <exception cref="Exceptions.InvalidQuotaValueException">配额值无效时抛出</exception>
    Task UpdateUserQuotaAsync(string adminId, string userId, UpdateUserQuotaRequest request);

    /// <summary>
    /// 初始化用户配额
    /// 根据用户角色创建默认配额记录
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task InitializeUserQuotaAsync(string userId);

    #endregion

    #region 配额警告

    /// <summary>
    /// 检查并发送配额警告通知
    /// 检查所有用户的配额使用情况，发送 80% 和 95% 阈值通知
    /// </summary>
    Task CheckAndNotifyQuotaWarningsAsync();

    /// <summary>
    /// 检查单个用户的配额警告状态
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>是否需要发送警告（true 表示接近或达到限制）</returns>
    Task<(bool IsNearLimit, bool IsAtLimit)> CheckUserQuotaWarningAsync(string userId);

    #endregion
}
