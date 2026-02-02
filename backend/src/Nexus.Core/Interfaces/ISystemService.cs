using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 系统服务接口
/// 提供系统状态和统计信息
/// </summary>
public interface ISystemService
{
    /// <summary>
    /// 获取系统状态（CPU、内存、磁盘、网络）
    /// </summary>
    Task<SystemStatusResponse> GetSystemStatusAsync();

    /// <summary>
    /// 获取系统统计信息（用户数、文件数、存储统计）
    /// </summary>
    Task<SystemStatsResponse> GetSystemStatsAsync();

    /// <summary>
    /// 获取存储分布信息（按文件类型统计存储占用）
    /// </summary>
    Task<StorageDistributionResponse> GetStorageDistributionAsync();

    /// <summary>
    /// 获取最近活动列表
    /// </summary>
    /// <param name="limit">返回数量限制</param>
    Task<RecentActivity[]> GetRecentActivitiesAsync(int limit = 10);
}
