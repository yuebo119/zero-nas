// Nexus.Core/Interfaces/IDownloadService.cs
// 下载服务接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 下载服务接口
/// </summary>
public interface IDownloadService
{
    /// <summary>
    /// 获取下载统计概览
    /// </summary>
    Task<DownloadStatsDto> GetStatsAsync(string userId);
    
    /// <summary>
    /// 获取所有下载任务
    /// </summary>
    Task<PagedResult<DownloadTaskDto>> GetTasksAsync(string userId, DownloadStatus? status = null, int page = 1, int pageSize = 20);
    
    /// <summary>
    /// 获取下载任务详情
    /// </summary>
    Task<DownloadTaskDto?> GetTaskAsync(string taskId, string userId);
    
    /// <summary>
    /// 创建下载任务
    /// </summary>
    Task<DownloadOperationResult> CreateTaskAsync(CreateDownloadRequest request, string userId);
    
    /// <summary>
    /// 暂停下载任务
    /// </summary>
    Task<DownloadOperationResult> PauseTaskAsync(string taskId, string userId);
    
    /// <summary>
    /// 恢复下载任务
    /// </summary>
    Task<DownloadOperationResult> ResumeTaskAsync(string taskId, string userId);
    
    /// <summary>
    /// 取消下载任务
    /// </summary>
    Task<DownloadOperationResult> CancelTaskAsync(string taskId, string userId);
    
    /// <summary>
    /// 删除下载任务
    /// </summary>
    /// <param name="deleteFile">是否同时删除已下载的文件</param>
    Task<DownloadOperationResult> DeleteTaskAsync(string taskId, string userId, bool deleteFile = false);
    
    /// <summary>
    /// 重试失败的下载任务
    /// </summary>
    Task<DownloadOperationResult> RetryTaskAsync(string taskId, string userId);
}
