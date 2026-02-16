using Nexus.Core.Entities;
using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 下载任务数据仓储接口
/// </summary>
public interface IDownloadRepository
{
    Task<List<DownloadTask>> GetByOwnerAsync(string userId);
    Task<List<DownloadTask>> GetByOwnerAsync(string userId, DownloadStatus? status);
    Task<DownloadTask?> GetByIdAndOwnerAsync(string taskId, string userId);
    Task<DownloadTask?> GetByIdAsync(string taskId);
    Task AddAsync(DownloadTask task);
    Task UpdateAsync(DownloadTask task);
    Task DeleteAsync(DownloadTask task);
}
