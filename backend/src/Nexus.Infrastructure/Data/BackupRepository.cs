using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 备份仓储实现（PalORM）
/// </summary>
public class BackupRepository(DataSessionPool<SqliteProvider> pool) : IBackupRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<List<BackupPlan>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<BackupPlan>()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<BackupPlan> Items, int Total)> GetPlansPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var total = (int)await db.CountAsync<BackupPlan>(FormattableStringFactory.Create("1 = 1"), cancellationToken);
        var items = await db.From<BackupPlan>()
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<BackupPlan?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.GetAsync<BackupPlan>(id, cancellationToken);
    }

    public async Task<BackupPlan> CreatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.InsertAsync(plan, cancellationToken);
        return plan;
    }

    public async Task<BackupPlan> UpdatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.UpdateAsync(plan, cancellationToken);
        return plan;
    }

    public async Task DeletePlanAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        // 连带删执行历史（SQLite 无外键；顺带避免运行中作业完成后给已删计划插新历史）
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "DELETE FROM BackupHistories WHERE PlanId = {0}", id), cancellationToken);
        await db.DeleteAsync<BackupPlan>(id, cancellationToken);
    }

    public async Task<List<BackupPlan>> GetEnabledPlansAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<BackupPlan>().Where($"IsEnabled = {true}").ToListAsync(cancellationToken);
    }

    public async Task<List<BackupPlan>> GetDuePlansAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<BackupPlan>()
            .Where($"IsEnabled = {true} AND NextRunTime <= {now}")
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<BackupHistory> Items, int Total)> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        FormattableString where = string.IsNullOrEmpty(planId)
            ? FormattableStringFactory.Create("1 = 1")
            : FormattableStringFactory.Create("PlanId = {0}", planId);
        var total = (int)await db.CountAsync<BackupHistory>(where, cancellationToken);
        var items = await db.From<BackupHistory>()
            .Where(where)
            .OrderByDescending(h => h.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<BackupHistory?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.GetAsync<BackupHistory>(id, cancellationToken);
    }

    public async Task<BackupHistory> CreateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.InsertAsync(history, cancellationToken);
        return history;
    }

    public async Task<BackupHistory> UpdateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.UpdateAsync(history, cancellationToken);
        return history;
    }

    public async Task DeleteHistoryAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.DeleteAsync<BackupHistory>(id, cancellationToken);
    }

    public async Task<int> GetHistoryCountAsync(string planId, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupHistory>($"PlanId = {planId}", cancellationToken);
    }

    public async Task<List<BackupHistory>> GetHistoryByPlanAsync(string planId, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<BackupHistory>()
            .Where($"PlanId = {planId}")
            .OrderByDescending(h => h.VersionNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupHistory?> GetLatestHistoryAsync(string planId, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        var rows = await db.From<BackupHistory>()
            .Where($"PlanId = {planId}")
            .OrderByDescending(h => h.StartTime)
            .Take(1)
            .ToListAsync(cancellationToken);
        return rows.FirstOrDefault();
    }

    public async Task<List<BackupHistory>> GetOldHistoriesAsync(string planId, int keepCount, CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return await db.From<BackupHistory>()
            .Where($"PlanId = {planId} AND Status = {"Completed"}")
            .OrderByDescending(h => h.VersionNumber)
            .Skip(keepCount)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetTotalPlansCountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupPlan>($"1 = 1", cancellationToken);
    }

    public async Task<int> GetActivePlansCountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupPlan>($"IsEnabled = {true}", cancellationToken);
    }

    public async Task<int> GetTotalBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupHistory>($"1 = 1", cancellationToken);
    }

    public async Task<long> GetTotalBackupSizeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        // SumAsync 收聚合表达式而非表达式树；空表 SUM 为 NULL，用 COALESCE 兜底
        return await db.ScalarAsync<long>(
            $"SELECT COALESCE(SUM(TotalSize), 0) FROM BackupHistories WHERE Status = {"Completed"}",
            false, cancellationToken);
    }

    public async Task<int> GetSuccessfulBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupHistory>($"Status = {"Completed"}", cancellationToken);
    }

    public async Task<int> GetFailedBackupsCountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _pool.RentAsync(cancellationToken);
        return (int)await db.CountAsync<BackupHistory>($"Status = {"Failed"}", cancellationToken);
    }
}
