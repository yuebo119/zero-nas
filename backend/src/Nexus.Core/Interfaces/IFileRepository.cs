using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 文件仓储接口
/// </summary>
public interface IFileRepository
{
    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    Task<FileItem?> GetByIdAsync(string id, CancellationToken ct = default);

    /// <summary>
    /// 根据 ID 获取文件（包含导航属性）
    /// </summary>
    Task<FileItem?> GetByIdWithDetailsAsync(string id);

    /// <summary>
    /// 根据多个 ID 批量获取文件
    /// </summary>
    Task<List<FileItem>> GetByIdsAsync(IEnumerable<string> ids);

    /// <summary>
    /// 根据路径获取文件
    /// </summary>
    Task<FileItem?> GetByPathAsync(string path, string ownerId);

    /// <summary>
    /// 获取文件列表（分页、排序、筛选）
    /// </summary>
    Task<(IEnumerable<FileItem> Items, int Total)> GetFilesAsync(
        string ownerId,
        string? parentId,
        string? search,
        string? type,
        string sortBy,
        string sortOrder,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken ct = default);

    /// <summary>
    /// 分页获取全部未删除文件（跨用户，全文索引重建用）
    /// </summary>
    Task<(IEnumerable<FileItem> Items, int Total)> GetAllForIndexingAsync(
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// 批量获取文件的 OCR 文字（fileId -> 文字），用于全文索引重建。
    /// 图片没有可读文本内容，OCR 结果是其进入全文检索的唯一途径
    /// </summary>
    Task<Dictionary<string, string>> GetOcrTextsAsync(IEnumerable<string> fileIds, CancellationToken ct = default);

    /// <summary>
    /// 获取文件夹的子项数量
    /// </summary>
    Task<int> GetChildrenCountAsync(string folderId);

    /// <summary>
    /// 获取文件夹的直接子项（不递归）
    /// </summary>
    Task<IEnumerable<FileItem>> GetChildrenAsync(string folderId, string ownerId);

    /// <summary>
    /// 获取文件夹的所有子项（递归）
    /// </summary>
    Task<IEnumerable<FileItem>> GetAllChildrenAsync(string folderId);

    /// <summary>
    /// 获取面包屑路径
    /// </summary>
    Task<IEnumerable<FileItem>> GetBreadcrumbsAsync(string? fileId, string ownerId);

    /// <summary>
    /// 检查路径是否存在
    /// </summary>
    Task<bool> ExistsByPathAsync(string path, string ownerId);

    /// <summary>
    /// 检查物理路径是否已被该用户的活跃记录占用（下载中心落盘前防覆盖）
    /// </summary>
    Task<bool> ExistsByPhysicalPathAsync(string physicalPath, string ownerId, CancellationToken ct = default);

    /// <summary>
    /// 检查名称在父文件夹中是否存在
    /// </summary>
    Task<bool> ExistsByNameInParentAsync(string name, string? parentId, string ownerId, string? excludeId = null);

    /// <summary>
    /// 创建文件/文件夹
    /// </summary>
    Task<FileItem> CreateAsync(FileItem item);

    /// <summary>
    /// 批量创建文件/文件夹
    /// </summary>
    Task<IEnumerable<FileItem>> CreateManyAsync(IEnumerable<FileItem> items);

    /// <summary>
    /// 更新文件/文件夹
    /// </summary>
    Task UpdateAsync(FileItem item);

    /// <summary>
    /// 更新最后访问时间（下载/预览触点，冷热数据统计用）
    /// </summary>
    Task TouchAccessAsync(string fileId, DateTime accessedAt, CancellationToken ct = default);

    /// <summary>
    /// 冷热分布聚合（hotSince 之前为 Warm/Cold，coldBefore 之前为 Cold）
    /// </summary>
    Task<StorageTemperatureResponse> GetTemperatureAggregatesAsync(
        DateTime hotSince, DateTime coldBefore, string? userId, CancellationToken ct = default);

    /// <summary>
    /// 批量更新文件/文件夹
    /// </summary>
    Task UpdateManyAsync(IEnumerable<FileItem> items);

    /// <summary>
    /// 删除文件/文件夹（物理删除）
    /// </summary>
    Task DeleteAsync(string id);

    /// <summary>
    /// 批量删除文件/文件夹（物理删除）
    /// </summary>
    Task DeleteManyAsync(IEnumerable<string> ids);

    /// <summary>
    /// 按文件 ID 级联删除全部子表记录（MediaMetadata/ShareLinks/AlbumPhotos/
    /// Faces/ImageEmbeddings/FolderPermissions 等）。永久删文件前必须调用，
    /// SQLite 无外键声明，不清即留孤儿。
    /// </summary>
    Task DeleteCascadeByFileIdsAsync(IEnumerable<string> ids, CancellationToken ct = default);

    /// <summary>
    /// 获取回收站中的文件
    /// </summary>
    Task<(IEnumerable<FileItem> Items, int Total)> GetRecycledFilesAsync(
        string ownerId,
        int page,
        int pageSize);

    /// <summary>
    /// 获取回收站中删除时间早于 cutoff 的记录（保留期清理任务用）
    /// </summary>
    Task<List<FileItem>> GetExpiredRecycledAsync(
        DateTime cutoff, int limit, CancellationToken ct = default);

    /// <summary>
    /// 计算用户已使用的存储空间
    /// </summary>
    Task<long> CalculateStorageUsedAsync(string ownerId);

    /// <summary>
    /// 获取文件统计信息
    /// </summary>
    Task<FileStats> GetFileStatsAsync();

    /// <summary>
    /// 获取最近的文件
    /// </summary>
    Task<IEnumerable<FileItem>> GetRecentFilesAsync(int count);

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    /// <param name="minSize">最小文件大小（字节）</param>
    /// <param name="limit">返回数量限制</param>
    /// <param name="userId">用户 ID（可选，为空则查询所有用户）</param>
    /// <returns>大文件列表</returns>
    Task<IEnumerable<FileItem>> GetLargeFilesAsync(long minSize, int limit, string? userId = null);

    /// <summary>
    /// 获取所有文件用于重复检测
    /// </summary>
    /// <param name="userId">用户 ID（可选，为空则查询所有用户）</param>
    /// <returns>文件列表（包含 Owner 导航属性）</returns>
    Task<IEnumerable<FileItem>> GetAllFilesForDuplicateCheckAsync(string? userId = null);

    /// <summary>
    /// 获取存储分布统计（按文件类型分组）
    /// </summary>
    /// <returns>各类型文件的存储占用统计</returns>
    Task<Dictionary<string, long>> GetStorageDistributionAsync();

    /// <summary>
    /// 根据物理路径获取文件
    /// </summary>
    /// <param name="physicalPath">文件的物理路径</param>
    /// <returns>文件项，如果不存在则返回 null</returns>
    Task<FileItem?> GetByPhysicalPathAsync(string physicalPath);

    /// <summary>
    /// 是否存在"他人拥有"指向该物理路径的记录（跨用户物理路径碰撞检测）
    /// </summary>
    Task<bool> ExistsForeignPhysicalPathAsync(string ownerId, string physicalPath, CancellationToken ct = default);

    /// <summary>
    /// 是否存在"他人拥有"指向该物理路径之下（含子孙）的记录
    /// </summary>
    Task<bool> ExistsForeignUnderPhysicalPathAsync(string ownerId, string physicalPath, CancellationToken ct = default);

    /// <summary>
    /// 获取用户的所有文件（用于同步）
    /// </summary>
    /// <param name="ownerId">用户 ID</param>
    /// <param name="includeDeleted">是否包含已删除的文件</param>
    /// <returns>文件列表</returns>
    Task<IEnumerable<FileItem>> GetAllByOwnerAsync(string ownerId, bool includeDeleted = false);

    /// <summary>
    /// 删除用户的所有文件记录（使用原生 SQL）
    /// 用于文件同步时的完全重建
    /// </summary>
    /// <param name="ownerId">用户 ID</param>
    Task DeleteAllByOwnerAsync(string ownerId);
}
