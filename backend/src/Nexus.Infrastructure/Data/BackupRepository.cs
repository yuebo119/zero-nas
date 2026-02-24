using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 备份仓储实现
/// </summary>
public class BackupRepository : IBackupRepository
{
    private readonly ISqlSugarClient _db;

    public BackupRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<List<BackupPlan>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
    }

    public async Task<BackupPlan?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>().InSingleAsync(id);
    }

    public async Task<BackupPlan> CreatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        await _db.Insertable(plan).ExecuteCommandAsync();
        return plan;
    }

    public async Task<BackupPlan> UpdatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        await _db.Updateable(plan).ExecuteCommandAsync();
        return plan;
    }

    public async Task DeletePlanAsync(string id, CancellationToken cancellationToken = default)
    {
        await _db.Deleteable<BackupPlan>().In(id).ExecuteCommandAsync();
    }

    public async Task<List<BackupPlan>> GetEnabledPlansAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>()
            .Where(p => p.IsEnabled)
            .ToListAsync();
    }

    public async Task<List<BackupPlan>> GetDuePlansAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>()
            .Where(p => p.IsEnabled && p.NextRunTime <= now)
            .ToListAsync();
    }

    public async Task<List<BackupHistory>> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var query = _db.Queryable<BackupHistory>();

        if (!string.IsNullOrEmpty(planId))
        {
            query = query.Where(h => h.PlanId == planId);
        }

        return await query
            .OrderByDescending(h => h.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<BackupHistory?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>().InSingleAsync(id);
    }

    public async Task<BackupHistory> CreateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        await _db.Insertable(history).ExecuteCommandAsync();
        return history;
    }

    public async Task<BackupHistory> UpdateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        await _db.Updateable(history).ExecuteCommandAsync();
        return history;
    }

    public async Task DeleteHistoryAsync(string id, CancellationToken cancellationToken = default)
    {
        await _db.Deleteable<BackupHistory>().In(id).ExecuteCommandAsync();
    }

    public async Task<int> GetHistoryCountAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>().Where(h => h.PlanId == planId).CountAsync();
    }

    public async Task<List<BackupHistory>> GetHistoryByPlanAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>()
            .Where(h => h.PlanId == planId)
            .OrderByDescending(h => h.VersionNumber)
            .ToListAsync();
    }

    public async Task<BackupHistory?> GetLatestHistoryAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>()
            .Where(h => h.PlanId == planId)
            .OrderByDescending(h => h.StartTime)
            .FirstAsync();
    }

    public async Task<List<BackupHistory>> GetOldHistoriesAsync(string planId, int keepCount, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>()
            .Where(h => h.PlanId == planId && h.Status == "Completed")
            .OrderByDescending(h => h.VersionNumber)
            .Skip(keepCount)
            .ToListAsync();
    }

    public async Task<int> GetTotalPlansCountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>().CountAsync();
    }

    public async Task<int> GetActivePlansCountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupPlan>().Where(p => p.IsEnabled).CountAsync();
    }

    public async Task<int> GetTotalBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>().CountAsync();
    }

    public async Task<long> GetTotalBackupSizeAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>()
            .Where(h => h.Status == "Completed")
            .SumAsync(h => h.TotalSize);
    }

    public async Task<int> GetSuccessfulBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>().Where(h => h.Status == "Completed").CountAsync();
    }

    public async Task<int> GetFailedBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<BackupHistory>().Where(h => h.Status == "Failed").CountAsync();
    }
}
