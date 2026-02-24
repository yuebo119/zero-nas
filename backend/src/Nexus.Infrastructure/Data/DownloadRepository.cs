using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 下载任务数据仓储实现
/// </summary>
public class DownloadRepository : IDownloadRepository
{
    private readonly ISqlSugarClient _db;

    public DownloadRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<DownloadTask>()
            .Where(t => t.OwnerId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(500)
            .ToListAsync();
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId, DownloadStatus? status, CancellationToken ct = default)
    {
        var query = _db.Queryable<DownloadTask>()
            .Where(t => t.OwnerId == userId);

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        return await query
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<DownloadTask?> GetByIdAndOwnerAsync(string taskId, string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<DownloadTask>()
            .FirstAsync(t => t.Id == taskId && t.OwnerId == userId);
    }

    public async Task<DownloadTask?> GetByIdAsync(string taskId, CancellationToken ct = default)
    {
        return await _db.Queryable<DownloadTask>()
            .InSingleAsync(taskId);
    }

    public async Task AddAsync(DownloadTask task, CancellationToken ct = default)
    {
        await _db.Insertable(task).ExecuteCommandAsync();
    }

    public async Task UpdateAsync(DownloadTask task, CancellationToken ct = default)
    {
        await _db.Updateable(task).ExecuteCommandAsync();
    }

    public async Task UpdateProgressAsync(string taskId, long downloadedSize, long totalSize, CancellationToken ct = default)
    {
        await _db.Updateable<DownloadTask>()
            .SetColumns(t => t.DownloadedSize == downloadedSize)
            .SetColumns(t => t.TotalSize == totalSize)
            .SetColumns(t => t.UpdatedAt == DateTime.UtcNow)
            .Where(t => t.Id == taskId)
            .ExecuteCommandAsync();
    }

    public async Task DeleteAsync(DownloadTask task, CancellationToken ct = default)
    {
        await _db.Deleteable(task).ExecuteCommandAsync();
    }
}
