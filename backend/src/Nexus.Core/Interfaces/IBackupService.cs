using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 备份服务接口。
/// ownerId 语义：null 表示管理员（整棵存储根 + 全量计划）；
/// 非空表示委托角色，只能访问自己创建的计划与其记录，路径也收窄到自己的用户子树。
/// </summary>
public interface IBackupService
{
    // 备份计划管理
    Task<PagedResult<BackupPlanDto>> GetPlansAsync(
        int page = 1, int pageSize = 20, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupPlanDto?> GetPlanByIdAsync(
        string id, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> CreatePlanAsync(
        CreateBackupPlanRequest request, string userId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> UpdatePlanAsync(
        string id, UpdateBackupPlanRequest request, string? ownerId = null, CancellationToken cancellationToken = default);
    Task DeletePlanAsync(
        string id, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupPlanDto> TogglePlanAsync(
        string id, bool enabled, string? ownerId = null, CancellationToken cancellationToken = default);

    // 备份执行
    Task<BackupHistoryDto> RunBackupAsync(
        string planId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task CancelBackupAsync(string historyId, CancellationToken cancellationToken = default);

    // 备份历史
    Task<PagedResult<BackupHistoryDto>> GetHistoryAsync(
        string? planId = null, int page = 1, int pageSize = 20, string? ownerId = null,
        CancellationToken cancellationToken = default);
    Task<BackupHistoryDto?> GetHistoryByIdAsync(
        string id, string? ownerId = null, CancellationToken cancellationToken = default);
    Task DeleteHistoryAsync(
        string id, bool deleteFiles = false, string? ownerId = null, CancellationToken cancellationToken = default);

    // 备份版本（需求: 5.1, 5.3, 5.4, 5.5）
    Task<List<BackupVersionDto>> GetVersionsAsync(
        string planId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupVersionDto?> GetVersionByIdAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<BackupFileTreeDto> GetVersionFilesAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task DeleteVersionAsync(
        string versionId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<VersionComparisonDto> CompareVersionsAsync(
        string versionId1, string versionId2, string? ownerId = null, CancellationToken cancellationToken = default);

    // 恢复
    Task<RestoreProgressDto> RestoreAsync(
        RestoreRequest request, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<RestoreProgressDto?> GetRestoreProgressAsync(string taskId, string? ownerId = null, CancellationToken cancellationToken = default);
    Task CancelRestoreAsync(string taskId, string? ownerId = null, CancellationToken cancellationToken = default);

    // 统计
    Task<BackupStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);

    // 清理
    Task CleanupOldBackupsAsync(CancellationToken cancellationToken = default);
}