using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 备份服务接口
/// </summary>
public interface IBackupService
{
    // 备份计划管理
    Task<PagedResult<BackupPlanDto>> GetPlansAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);
    Task<BackupPlanDto?> GetPlanByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> CreatePlanAsync(CreateBackupPlanRequest request, string userId, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> UpdatePlanAsync(string id, UpdateBackupPlanRequest request, CancellationToken cancellationToken = default);
    Task DeletePlanAsync(string id, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> TogglePlanAsync(string id, bool enabled, CancellationToken cancellationToken = default);
    
    // 备份执行
    Task<BackupHistoryDto> RunBackupAsync(string planId, CancellationToken cancellationToken = default);
    Task CancelBackupAsync(string historyId, CancellationToken cancellationToken = default);
    
    // 备份历史
    Task<PagedResult<BackupHistoryDto>> GetHistoryAsync(string? planId = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);
    Task<BackupHistoryDto?> GetHistoryByIdAsync(string id, CancellationToken cancellationToken = default);
    Task DeleteHistoryAsync(string id, bool deleteFiles = false, CancellationToken cancellationToken = default);
    
    // 备份版本（需求: 5.1, 5.3, 5.4, 5.5）
    Task<List<BackupVersionDto>> GetVersionsAsync(string planId, CancellationToken cancellationToken = default);
    Task<BackupVersionDto?> GetVersionByIdAsync(string versionId, CancellationToken cancellationToken = default);
    Task<BackupFileTreeDto> GetVersionFilesAsync(string versionId, CancellationToken cancellationToken = default);
    Task DeleteVersionAsync(string versionId, CancellationToken cancellationToken = default);
    Task<VersionComparisonDto> CompareVersionsAsync(string versionId1, string versionId2, CancellationToken cancellationToken = default);
    
    // 恢复
    Task<RestoreProgressDto> RestoreAsync(RestoreRequest request, CancellationToken cancellationToken = default);
    Task<RestoreProgressDto?> GetRestoreProgressAsync(string taskId, CancellationToken cancellationToken = default);
    Task CancelRestoreAsync(string taskId, CancellationToken cancellationToken = default);
    
    // 统计
    Task<BackupStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
    
    // 清理
    Task CleanupOldBackupsAsync(CancellationToken cancellationToken = default);
}
