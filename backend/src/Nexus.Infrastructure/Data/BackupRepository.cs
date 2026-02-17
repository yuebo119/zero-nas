using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 备份仓储实现
/// </summary>
public class BackupRepository : IBackupRepository
{
    private readonly AppDbContext _context;

    public BackupRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<BackupPlan>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupPlan?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans.FindAsync(new object[] { id }, cancellationToken);
    }

    public async Task<BackupPlan> CreatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        _context.BackupPlans.Add(plan);
        await _context.SaveChangesAsync(cancellationToken);
        return plan;
    }

    public async Task<BackupPlan> UpdatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        _context.BackupPlans.Update(plan);
        await _context.SaveChangesAsync(cancellationToken);
        return plan;
    }

    public async Task DeletePlanAsync(string id, CancellationToken cancellationToken = default)
    {
        var plan = await _context.BackupPlans.FindAsync(new object[] { id }, cancellationToken);
        if (plan != null)
        {
            _context.BackupPlans.Remove(plan);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<List<BackupPlan>> GetEnabledPlansAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans
            .AsNoTracking()
            .Where(p => p.IsEnabled)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BackupPlan>> GetDuePlansAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans
            .AsNoTracking()
            .Where(p => p.IsEnabled && p.NextRunTime <= now)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BackupHistory>> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var query = _context.BackupHistories.AsNoTracking().AsQueryable();
        
        if (!string.IsNullOrEmpty(planId))
        {
            query = query.Where(h => h.PlanId == planId);
        }
        
        return await query
            .OrderByDescending(h => h.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupHistory?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories.FindAsync(new object[] { id }, cancellationToken);
    }

    public async Task<BackupHistory> CreateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        _context.BackupHistories.Add(history);
        await _context.SaveChangesAsync(cancellationToken);
        return history;
    }

    public async Task<BackupHistory> UpdateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        _context.BackupHistories.Update(history);
        await _context.SaveChangesAsync(cancellationToken);
        return history;
    }

    public async Task DeleteHistoryAsync(string id, CancellationToken cancellationToken = default)
    {
        var history = await _context.BackupHistories.FindAsync(new object[] { id }, cancellationToken);
        if (history != null)
        {
            _context.BackupHistories.Remove(history);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<int> GetHistoryCountAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories.CountAsync(h => h.PlanId == planId, cancellationToken);
    }

    public async Task<List<BackupHistory>> GetHistoryByPlanAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .AsNoTracking()
            .Where(h => h.PlanId == planId)
            .OrderByDescending(h => h.VersionNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupHistory?> GetLatestHistoryAsync(string planId, CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .AsNoTracking()
            .Where(h => h.PlanId == planId)
            .OrderByDescending(h => h.StartTime)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<BackupHistory>> GetOldHistoriesAsync(string planId, int keepCount, CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .AsNoTracking()
            .Where(h => h.PlanId == planId && h.Status == "Completed")
            .OrderByDescending(h => h.VersionNumber)
            .Skip(keepCount)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetTotalPlansCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans.CountAsync(cancellationToken);
    }

    public async Task<int> GetActivePlansCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupPlans.CountAsync(p => p.IsEnabled, cancellationToken);
    }

    public async Task<int> GetTotalBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories.CountAsync(cancellationToken);
    }

    public async Task<long> GetTotalBackupSizeAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .Where(h => h.Status == "Completed")
            .SumAsync(h => h.TotalSize, cancellationToken);
    }

    public async Task<int> GetSuccessfulBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories.CountAsync(h => h.Status == "Completed", cancellationToken);
    }

    public async Task<int> GetFailedBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories.CountAsync(h => h.Status == "Failed", cancellationToken);
    }
}
