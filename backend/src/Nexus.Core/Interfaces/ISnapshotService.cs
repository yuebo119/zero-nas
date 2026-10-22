using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 目录快照仓储接口
/// </summary>
public interface ISnapshotRepository
{
    Task<Snapshot> CreateAsync(Snapshot snapshot, CancellationToken ct = default);
    Task<Snapshot?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<(List<Snapshot> Items, int Total)> GetPagedAsync(int page, int pageSize, CancellationToken ct = default);
    Task<(List<Snapshot> Items, int Total)> GetPagedByCreatorAsync(int page, int pageSize, string createdBy, CancellationToken ct = default);
    Task<List<Snapshot>> GetBySourcePathAsync(string sourcePath, CancellationToken ct = default);
    Task<List<Snapshot>> GetExpiredAsync(DateTime now, CancellationToken ct = default);
    Task<Snapshot> UpdateAsync(Snapshot snapshot, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<int> GetCountAsync(CancellationToken ct = default);
}

/// <summary>
/// 目录快照服务接口
///
/// 硬链接快照：防误删/防「改名覆盖」型勒索；原地改写不在保护范围内（见实体注释）。
/// </summary>
public interface ISnapshotService
{
    /// <summary>创建快照（同步执行；大目录耗时较久）。非管理员源目录必须位于其存储根内。</summary>
    Task<SnapshotDto> CreateAsync(CreateSnapshotRequest request, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>快照列表（分页；非管理员仅返回自己创建的）</summary>
    Task<PagedResult<SnapshotDto>> GetListAsync(int page, int pageSize, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>快照详情（非管理员访问他人快照返回 null）</summary>
    Task<SnapshotDto?> GetByIdAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>快照文件清单（相对路径 + 大小）</summary>
    Task<List<SnapshotFileDto>> GetFilesAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>从快照恢复（默认恢复到源路径；非管理员目标必须在其存储根内）</summary>
    Task<SnapshotRestoreResultDto> RestoreAsync(string id, RestoreSnapshotRequest request, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>WORM 锁定（锁定期间禁止删除与自动清理；lockDays 为 null 表示永久）</summary>
    Task<SnapshotDto> LockAsync(string id, int? lockDays, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>解锁</summary>
    Task<SnapshotDto> UnlockAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>删除快照（锁定中拒绝）</summary>
    Task DeleteAsync(string id, string userId, bool isAdmin = false, CancellationToken ct = default);

    /// <summary>清理过期快照（保留期内与锁定中的跳过）</summary>
    Task<int> CleanupExpiredAsync(CancellationToken ct = default);
}
