using Microsoft.EntityFrameworkCore;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 下载任务数据仓储实现
/// </summary>
public class DownloadRepository : IDownloadRepository
{
    private readonly AppDbContext _dbContext;

    public DownloadRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId)
    {
        return await _dbContext.Set<DownloadTask>()
            .AsNoTracking()
            .Where(t => t.OwnerId == userId)
            .ToListAsync();
    }

    public async Task<List<DownloadTask>> GetByOwnerAsync(string userId, DownloadStatus? status)
    {
        var query = _dbContext.Set<DownloadTask>()
            .AsNoTracking()
            .Where(t => t.OwnerId == userId);

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        return await query
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<DownloadTask?> GetByIdAndOwnerAsync(string taskId, string userId)
    {
        return await _dbContext.Set<DownloadTask>()
            .FirstOrDefaultAsync(t => t.Id == taskId && t.OwnerId == userId);
    }

    public async Task<DownloadTask?> GetByIdAsync(string taskId)
    {
        return await _dbContext.Set<DownloadTask>().FindAsync(taskId);
    }

    public async Task AddAsync(DownloadTask task)
    {
        _dbContext.Set<DownloadTask>().Add(task);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateAsync(DownloadTask task)
    {
        _dbContext.Set<DownloadTask>().Update(task);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteAsync(DownloadTask task)
    {
        _dbContext.Set<DownloadTask>().Remove(task);
        await _dbContext.SaveChangesAsync();
    }
}
