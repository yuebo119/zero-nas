using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 下载任务数据仓储实现（PalORM）
/// </summary>
public class DownloadRepository : IDownloadRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool;

    public DownloadRepository(DataSessionPool<SqliteProvider> pool)
    {
        _pool = pool;
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<DownloadTask>()
            .Where($"OwnerId = {userId}")
            .OrderByDescending(t => t.CreatedAt)
            .Take(500)
            .ToListAsync(ct);
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId, DownloadStatus? status, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var query = db.From<DownloadTask>().Where($"OwnerId = {userId}");
        if (status.HasValue)
        {
            query = query.Where($"Status = {(int)status.Value}");
        }
        return await query.OrderByDescending(t => t.CreatedAt).ToListAsync(ct);
    }

    public async Task<DownloadTask?> GetByIdAndOwnerAsync(string taskId, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<DownloadTask>()
            .Where($"Id = {taskId} AND OwnerId = {userId}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<DownloadTask?> GetByIdAsync(string taskId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.GetAsync<DownloadTask>(taskId, ct);
    }

    public async Task AddAsync(DownloadTask task, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(task, ct);
    }

    public async Task UpdateAsync(DownloadTask task, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(task, ct);
    }

    public async Task UpdateProgressAsync(string taskId, long downloadedSize, long totalSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            $"UPDATE DownloadTasks SET DownloadedSize = {downloadedSize}, TotalSize = {totalSize}, UpdatedAt = {DateTime.UtcNow} WHERE Id = {taskId}",
            ct);
    }

    public async Task DeleteAsync(DownloadTask task, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<DownloadTask>(task.Id, ct);
    }
}
