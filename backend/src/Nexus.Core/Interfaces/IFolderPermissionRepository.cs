using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 文件夹权限仓储接口
/// 提供文件夹权限数据的持久化操作
/// </summary>
public interface IFolderPermissionRepository
{
    /// <summary>
    /// 根据 ID 获取文件夹权限
    /// </summary>
    /// <param name="id">权限 ID</param>
    /// <returns>文件夹权限，不存在时返回 null</returns>
    Task<FolderPermission?> GetByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 获取文件夹的所有权限
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>权限列表</returns>
    Task<IEnumerable<FolderPermission>> GetByFolderIdAsync(string folderId, CancellationToken ct = default);
    /// <summary>
    /// 获取用户在指定文件夹的权限
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>文件夹权限，不存在时返回 null</returns>
    Task<FolderPermission?> GetByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default);

    /// <summary>
    /// 批量按文件夹集合取权限记录（一次查询，供批量授权/撤销避免 N+1）
    /// </summary>
    Task<List<FolderPermission>> GetByFolderIdsAsync(IEnumerable<string> folderIds, CancellationToken ct = default);

    /// <summary>
    /// 批量按 (文件夹, 用户) 对删除权限记录（一次语句，返回删除行数）
    /// </summary>
    Task<int> DeleteByPairsAsync(IEnumerable<(string FolderId, string UserId)> pairs, CancellationToken ct = default);
    /// <summary>
    /// 获取用户的所有文件夹权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>权限列表</returns>
    Task<IEnumerable<FolderPermission>> GetByUserIdAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 创建文件夹权限
    /// </summary>
    /// <param name="permission">权限实体</param>
    /// <returns>创建的权限</returns>
    Task<FolderPermission> CreateAsync(FolderPermission permission, CancellationToken ct = default);
    /// <summary>
    /// 更新文件夹权限
    /// </summary>
    /// <param name="permission">权限实体</param>
    Task UpdateAsync(FolderPermission permission, CancellationToken ct = default);
    /// <summary>
    /// 删除文件夹权限
    /// </summary>
    /// <param name="id">权限 ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 删除文件夹的所有权限
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>删除的权限数量</returns>
    Task<int> DeleteByFolderIdAsync(string folderId, CancellationToken ct = default);
    /// <summary>
    /// 删除用户在指定文件夹的权限
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteByFolderAndUserAsync(string folderId, string userId, CancellationToken ct = default);
    /// <summary>
    /// 删除用户的所有文件夹权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>删除的权限数量</returns>
    Task<int> DeleteByUserIdAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 检查权限是否存在
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>是否存在</returns>
    Task<bool> ExistsAsync(string folderId, string userId, CancellationToken ct = default);
    /// <summary>
    /// 批量创建文件夹权限
    /// </summary>
    /// <param name="permissions">权限列表</param>
    Task CreateBatchAsync(IEnumerable<FolderPermission> permissions, CancellationToken ct = default);
    /// <summary>
    /// 批量更新文件夹权限
    /// </summary>
    /// <param name="permissions">权限列表</param>
    Task UpdateBatchAsync(IEnumerable<FolderPermission> permissions, CancellationToken ct = default);
    /// <summary>
    /// 批量删除文件夹权限
    /// </summary>
    /// <param name="ids">权限 ID 列表</param>
    /// <returns>删除的权限数量</returns>
    Task<int> DeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default);
    /// <summary>
    /// 获取授予指定用户权限的所有记录
    /// </summary>
    /// <param name="grantedBy">授权者用户 ID</param>
    /// <returns>权限列表</returns>
    Task<IEnumerable<FolderPermission>> GetByGrantorAsync(string grantedBy, CancellationToken ct = default);
    /// <summary>
    /// 获取文件夹权限统计
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>权限统计信息</returns>
    Task<FolderPermissionStats> GetFolderPermissionStatsAsync(string folderId, CancellationToken ct = default);
}

/// <summary>
/// 文件夹权限统计信息
/// </summary>
public record FolderPermissionStats(
    string FolderId,
    int TotalPermissions,
    int ReadOnlyCount,
    int ReadWriteCount,
    int FullAccessCount,
    int AdminCount
);
