using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 文件服务接口
/// </summary>
public interface IFileService
{
    /// <summary>
    /// 获取文件列表（支持分页、排序、筛选）
    /// </summary>
    Task<FileListResponse> GetFilesAsync(GetFilesRequest request, CancellationToken ct = default);

    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    Task<FileItemDto?> GetFileByIdAsync(string fileId, CancellationToken ct = default);

    /// <summary>
    /// 上传文件（普通上传）
    /// </summary>
    Task<FileItemDto> UploadAsync(Stream stream, string fileName, string? folderId);

    /// <summary>
    /// 上传分片
    /// </summary>
    Task<ChunkUploadResult> UploadChunkAsync(ChunkUploadRequest request);

    /// <summary>
    /// 合并分片
    /// </summary>
    Task<FileItemDto> MergeChunksAsync(MergeChunksRequest request);

    /// <summary>
    /// 下载文件
    /// </summary>
    Task<FileDownloadResult> DownloadAsync(string fileId);

    /// <summary>
    /// 创建文件夹
    /// </summary>
    Task<FileItemDto> CreateFolderAsync(string name, string? parentId);

    /// <summary>
    /// 重命名文件/文件夹
    /// </summary>
    Task<FileItemDto> RenameAsync(string fileId, string newName);

    /// <summary>
    /// 移动文件/文件夹
    /// </summary>
    Task MoveAsync(string[] itemIds, string? targetFolderId);

    /// <summary>
    /// 复制文件/文件夹
    /// </summary>
    Task CopyAsync(string[] itemIds, string? targetFolderId, IProgress<double>? progress = null);

    /// <summary>
    /// 删除文件/文件夹（移动到回收站或永久删除）
    /// </summary>
    Task DeleteAsync(string fileId, bool permanent = false);

    /// <summary>
    /// 批量删除文件/文件夹
    /// </summary>
    Task DeleteManyAsync(string[] fileIds, bool permanent = false);

    /// <summary>
    /// 获取回收站文件列表
    /// </summary>
    Task<PagedResult<FileItemDto>> GetRecycledFilesAsync(int page = 1, int pageSize = 20);

    /// <summary>
    /// 从回收站恢复文件
    /// </summary>
    Task<FileItemDto> RestoreFromRecycleBinAsync(string fileId);

    /// <summary>
    /// 清空回收站
    /// </summary>
    Task EmptyRecycleBinAsync();

    /// <summary>
    /// 系统级清理：永久删除超过保留期的回收站项（后台任务调用，无当前用户上下文）。
    /// 保留天数取系统设置 recycle.retention_days，0 或负数表示不自动清理。
    /// </summary>
    Task<int> CleanupExpiredRecycleBinAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取文件预览流（支持大文件流式传输和 Range 请求）
    /// </summary>
    /// <param name="fileId">文件 ID</param>
    /// <returns>文件预览结果</returns>
    Task<FilePreviewResult> GetPreviewAsync(string fileId);

    /// <summary>
    /// 获取文件缩略图
    /// </summary>
    /// <param name="fileId">文件 ID</param>
    /// <param name="width">缩略图宽度（可选，默认 200）</param>
    /// <param name="height">缩略图高度（可选，默认 200）</param>
    /// <returns>缩略图结果</returns>
    Task<ThumbnailResult> GetThumbnailAsync(string fileId, int width = 200, int height = 200, CancellationToken ct = default);

    #region 批量操作

    /// <summary>
    /// 批量下载文件（打包为 ZIP）
    /// </summary>
    /// <param name="fileIds">文件 ID 列表</param>
    /// <returns>ZIP 文件流结果</returns>
    Task<BatchDownloadResult> BatchDownloadAsync(List<string> fileIds);

    /// <summary>
    /// 批量删除文件/文件夹
    /// </summary>
    /// <param name="fileIds">文件 ID 列表</param>
    /// <param name="permanent">是否永久删除</param>
    /// <returns>批量操作结果</returns>
    Task<BatchOperationResult> BatchDeleteAsync(List<string> fileIds, bool permanent = false);

    /// <summary>
    /// 批量移动文件/文件夹
    /// </summary>
    /// <param name="fileIds">文件 ID 列表</param>
    /// <param name="targetFolderId">目标文件夹 ID</param>
    /// <returns>批量操作结果</returns>
    Task<BatchOperationResult> BatchMoveAsync(List<string> fileIds, string? targetFolderId);

    /// <summary>
    /// 批量复制文件/文件夹
    /// </summary>
    /// <param name="fileIds">文件 ID 列表</param>
    /// <param name="targetFolderId">目标文件夹 ID</param>
    /// <returns>批量操作结果</returns>
    Task<BatchOperationResult> BatchCopyAsync(List<string> fileIds, string? targetFolderId);

    #endregion
}
