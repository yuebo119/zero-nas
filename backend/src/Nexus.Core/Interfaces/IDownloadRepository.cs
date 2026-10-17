using Nexus.Core.Entities;
using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 下载任务数据仓储接口
/// </summary>
public interface IDownloadRepository
{
    Task<List<DownloadTask>> GetByOwnerAsync(string userId, CancellationToken ct = default);
    Task<List<DownloadTask>> GetByOwnerAsync(string userId, DownloadStatus? status, CancellationToken ct = default);
    Task<(List<DownloadTask> Items, int Total)> GetByOwnerPagedAsync(string userId, DownloadStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<DownloadTask?> GetByIdAndOwnerAsync(string taskId, string userId, CancellationToken ct = default);
    Task<DownloadTask?> GetByIdAsync(string taskId, CancellationToken ct = default);
    Task AddAsync(DownloadTask task, CancellationToken ct = default);
    Task UpdateAsync(DownloadTask task, CancellationToken ct = default);
    Task UpdateProgressAsync(string taskId, long downloadedSize, long totalSize, CancellationToken ct = default);
    Task DeleteAsync(DownloadTask task, CancellationToken ct = default);
}
