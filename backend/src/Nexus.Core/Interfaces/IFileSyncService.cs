using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 文件同步服务接口
/// 负责将物理文件系统与数据库元数据进行同步
/// </summary>
public interface IFileSyncService
{
    /// <summary>
    /// 启动文件同步任务
    /// </summary>
    /// <param name="request">同步请求参数</param>
    /// <returns>同步任务启动响应</returns>
    Task<SyncStartResponse> StartSyncAsync(SyncRequest request);

    /// <summary>
    /// 获取同步任务状态
    /// </summary>
    /// <param name="taskId">同步任务 ID</param>
    /// <returns>同步状态响应</returns>
    Task<SyncStatusResponse> GetSyncStatusAsync(string taskId);
}
