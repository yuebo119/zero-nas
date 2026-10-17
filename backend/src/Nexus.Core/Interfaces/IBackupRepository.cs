using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 备份仓储接口
/// </summary>
public interface IBackupRepository
{
    // 备份计划
    Task<List<BackupPlan>> GetPlansAsync(CancellationToken cancellationToken = default);
    Task<(List<BackupPlan> Items, int Total)> GetPlansPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BackupPlan?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<BackupPlan> CreatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default);
    Task<BackupPlan> UpdatePlanAsync(BackupPlan plan, CancellationToken cancellationToken = default);
    Task DeletePlanAsync(string id, CancellationToken cancellationToken = default);
    Task<List<BackupPlan>> GetEnabledPlansAsync(CancellationToken cancellationToken = default);
    Task<List<BackupPlan>> GetDuePlansAsync(DateTime now, CancellationToken cancellationToken = default);
    
    // 备份历史
    Task<(List<BackupHistory> Items, int Total)> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);
    Task<BackupHistory?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<BackupHistory> CreateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default);
    Task<BackupHistory> UpdateHistoryAsync(BackupHistory history, CancellationToken cancellationToken = default);
    Task DeleteHistoryAsync(string id, CancellationToken cancellationToken = default);
    Task<int> GetHistoryCountAsync(string planId, CancellationToken cancellationToken = default);
    Task<List<BackupHistory>> GetHistoryByPlanAsync(string planId, CancellationToken cancellationToken = default);
    Task<BackupHistory?> GetLatestHistoryAsync(string planId, CancellationToken cancellationToken = default);
    Task<List<BackupHistory>> GetOldHistoriesAsync(string planId, int keepCount, CancellationToken cancellationToken = default);
    
    // 统计
    Task<int> GetTotalPlansCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetActivePlansCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetTotalBackupsCountAsync(CancellationToken cancellationToken = default);
    Task<long> GetTotalBackupSizeAsync(CancellationToken cancellationToken = default);
    Task<int> GetSuccessfulBackupsCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetFailedBackupsCountAsync(CancellationToken cancellationToken = default);
}
