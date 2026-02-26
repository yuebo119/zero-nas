using Nexus.Core.Entities;

namespace Nexus.Core.DTOs;

/// <summary>
/// 获取文件列表请求
/// </summary>
public record GetFilesRequest(
    string? FolderId = null,
    string? Search = null,
    string? Type = null,
    string SortBy = "name",
    string SortOrder = "asc",
    int Page = 1,
    int PageSize = 20
);

/// <summary>
/// 文件项 DTO
/// </summary>
public record FileItemDto(
    string Id,
    string Name,
    string Type,
    string? MimeType,
    long Size,
    string? Extension,
    string? ParentId,
    string Path,
    string? ThumbnailUrl,
    bool IsShared,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    UserBriefDto? CreatedBy
)
{
    /// <summary>
    /// 从实体创建 DTO
    /// </summary>
    public static FileItemDto FromEntity(FileItem item, string? thumbnailBaseUrl = null, bool isShared = false) => new(
        item.Id,
        item.Name,
        item.IsDirectory ? "folder" : "file",
        item.MimeType,
        item.Size,
        item.Extension,
        item.ParentId,
        item.Path,
        !item.IsDirectory && thumbnailBaseUrl != null && item.MimeType != null && item.MimeType.StartsWith("image/")
            ? $"{thumbnailBaseUrl}/{item.Id}/thumbnail"
            : null,
        isShared,
        item.CreatedAt,
        item.UpdatedAt,
        item.Owner != null ? new UserBriefDto(item.Owner.Id, item.Owner.Username, item.Owner.Avatar) : null
    );
}

/// <summary>
/// 分片上传请求
/// </summary>
public record ChunkUploadRequest(
    /// <summary>
    /// 文件唯一标识（用于关联分片）
    /// </summary>
    string FileId,
    
    /// <summary>
    /// 分片索引（从 0 开始）
    /// </summary>
    int ChunkIndex,
    
    /// <summary>
    /// 总分片数
    /// </summary>
    int TotalChunks,
    
    /// <summary>
    /// 分片数据流
    /// </summary>
    Stream ChunkData,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string FileName,
    
    /// <summary>
    /// 文件总大小
    /// </summary>
    long TotalSize,
    
    /// <summary>
    /// 目标文件夹 ID（可选）
    /// </summary>
    string? FolderId = null
);

/// <summary>
/// 分片上传结果
/// </summary>
public record ChunkUploadResult(
    /// <summary>
    /// 文件唯一标识
    /// </summary>
    string FileId,
    
    /// <summary>
    /// 已上传的分片索引
    /// </summary>
    int ChunkIndex,
    
    /// <summary>
    /// 是否已上传所有分片
    /// </summary>
    bool IsComplete,
    
    /// <summary>
    /// 已上传的分片数量
    /// </summary>
    int UploadedChunks,
    
    /// <summary>
    /// 总分片数
    /// </summary>
    int TotalChunks
);

/// <summary>
/// 合并分片请求
/// </summary>
public record MergeChunksRequest(
    /// <summary>
    /// 文件唯一标识
    /// </summary>
    string FileId,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string FileName,
    
    /// <summary>
    /// 目标文件夹 ID（可选）
    /// </summary>
    string? FolderId = null
);

/// <summary>
/// 文件下载结果
/// </summary>
public record FileDownloadResult(
    /// <summary>
    /// 文件流
    /// </summary>
    Stream Stream,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string FileName,
    
    /// <summary>
    /// MIME 类型
    /// </summary>
    string ContentType,
    
    /// <summary>
    /// 文件大小
    /// </summary>
    long Size
);

/// <summary>
/// 用户简要信息 DTO
/// </summary>
public record UserBriefDto(
    string Id,
    string Username,
    string? Avatar
);

/// <summary>
/// 面包屑 DTO
/// </summary>
public record BreadcrumbDto(
    string Id,
    string Name
);

/// <summary>
/// 文件列表响应
/// </summary>
public record FileListResponse(
    IEnumerable<FileItemDto> Items,
    IEnumerable<BreadcrumbDto> Breadcrumbs,
    PaginationDto Pagination
);

/// <summary>
/// 创建分享请求
/// </summary>
public record CreateShareRequest(
    string FileId,
    DateTime? ExpiresAt = null,
    string? Password = null,
    int? MaxDownloads = null
);

/// <summary>
/// 创建批量分享请求（多文件打包为 ZIP）
/// </summary>
public record CreateBatchShareRequest(
    List<string> FileIds,
    DateTime? ExpiresAt = null,
    string? Password = null,
    int? MaxDownloads = null
);

/// <summary>
/// 分享链接 DTO
/// </summary>
public record ShareLinkDto(
    string Id,
    string Token,
    string Url,
    DateTime? ExpiresAt,
    bool HasPassword,
    int? MaxDownloads,
    int AccessCount,
    DateTime CreatedAt,
    string? FileName = null,
    string? FileType = null,
    long? FileSize = null,
    bool IsBatch = false
);

/// <summary>
/// 分享信息 DTO（用于访问分享链接时返回）
/// </summary>
public record ShareInfoDto(
    string Token,
    string FileName,
    string FileType,
    long FileSize,
    string? MimeType,
    bool RequiresPassword,
    DateTime? ExpiresAt,
    bool IsExpired,
    bool IsMaxDownloadsReached,
    bool IsBatch = false,
    List<ShareFileItemDto>? Files = null
);

/// <summary>
/// 分享文件项 DTO（用于批量分享时显示文件列表）
/// </summary>
public record ShareFileItemDto(
    string Id,
    string Name,
    string Type,
    long Size,
    string? MimeType
);

/// <summary>
/// 更新分享请求
/// </summary>
public record UpdateShareRequest(
    DateTime? ExpiresAt = null,
    string? Password = null,
    int? MaxDownloads = null,
    bool? RemovePassword = null
);

/// <summary>
/// 验证分享密码请求
/// </summary>
public record ValidateSharePasswordRequest(
    string Password
);

/// <summary>
/// 分享链接详情 DTO（包含文件信息）
/// </summary>
public record ShareLinkDetailDto(
    string Id,
    string Token,
    string Url,
    DateTime? ExpiresAt,
    bool HasPassword,
    int? MaxDownloads,
    int AccessCount,
    DateTime CreatedAt,
    FileItemDto File
);


/// <summary>
/// 文件预览结果
/// </summary>
public record FilePreviewResult(
    /// <summary>
    /// 文件流
    /// </summary>
    Stream Stream,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string FileName,
    
    /// <summary>
    /// MIME 类型
    /// </summary>
    string ContentType,
    
    /// <summary>
    /// 文件大小
    /// </summary>
    long Size,
    
    /// <summary>
    /// 是否支持 Range 请求
    /// </summary>
    bool SupportsRangeRequests = true
);

/// <summary>
/// 缩略图结果
/// </summary>
public record ThumbnailResult(
    /// <summary>
    /// 缩略图流
    /// </summary>
    Stream Stream,
    
    /// <summary>
    /// MIME 类型
    /// </summary>
    string ContentType,
    
    /// <summary>
    /// 缩略图大小
    /// </summary>
    long Size
);


#region 批量操作 DTOs

/// <summary>
/// 批量下载请求
/// </summary>
public record BatchDownloadRequest(
    /// <summary>
    /// 要下载的文件 ID 列表
    /// </summary>
    List<string> FileIds
);

/// <summary>
/// 批量删除请求
/// </summary>
public record BatchDeleteRequest(
    /// <summary>
    /// 要删除的文件 ID 列表
    /// </summary>
    List<string> FileIds,
    
    /// <summary>
    /// 是否永久删除（默认移动到回收站）
    /// </summary>
    bool Permanent = false
);

/// <summary>
/// 批量移动请求
/// </summary>
public record BatchMoveRequest(
    /// <summary>
    /// 要移动的文件 ID 列表
    /// </summary>
    List<string> FileIds,
    
    /// <summary>
    /// 目标文件夹 ID（为空表示根目录）
    /// </summary>
    string? TargetFolderId = null
);

/// <summary>
/// 批量复制请求
/// </summary>
public record BatchCopyRequest(
    /// <summary>
    /// 要复制的文件 ID 列表
    /// </summary>
    List<string> FileIds,
    
    /// <summary>
    /// 目标文件夹 ID（为空表示根目录）
    /// </summary>
    string? TargetFolderId = null
);

/// <summary>
/// 批量操作结果
/// </summary>
public record BatchOperationResult(
    /// <summary>
    /// 成功数量
    /// </summary>
    int SuccessCount,
    
    /// <summary>
    /// 失败数量
    /// </summary>
    int FailureCount,
    
    /// <summary>
    /// 错误详情列表
    /// </summary>
    List<BatchOperationError> Errors
);

/// <summary>
/// 批量操作错误详情
/// </summary>
public record BatchOperationError(
    /// <summary>
    /// 文件 ID
    /// </summary>
    string FileId,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string? FileName,
    
    /// <summary>
    /// 错误代码
    /// </summary>
    string ErrorCode,
    
    /// <summary>
    /// 错误消息
    /// </summary>
    string ErrorMessage
);

/// <summary>
/// 批量下载结果（ZIP 文件流）
/// </summary>
public record BatchDownloadResult(
    /// <summary>
    /// ZIP 文件流
    /// </summary>
    Stream Stream,
    
    /// <summary>
    /// 文件名
    /// </summary>
    string FileName,
    
    /// <summary>
    /// MIME 类型
    /// </summary>
    string ContentType,
    
    /// <summary>
    /// 文件大小
    /// </summary>
    long Size
);

#endregion

#region 文件同步 DTOs

/// <summary>
/// 文件同步请求
/// </summary>
public record SyncRequest(
    /// <summary>
    /// 要同步的目录路径（可选，为空则同步根目录）
    /// </summary>
    string? DirectoryPath = null,
    
    /// <summary>
    /// 是否递归同步子目录
    /// </summary>
    bool Recursive = true
);

/// <summary>
/// 文件同步状态响应
/// </summary>
public record SyncStatusResponse(
    /// <summary>
    /// 同步任务 ID
    /// </summary>
    string TaskId,
    
    /// <summary>
    /// 同步状态：pending, running, completed, failed
    /// </summary>
    string Status,
    
    /// <summary>
    /// 总文件数
    /// </summary>
    int TotalFiles,
    
    /// <summary>
    /// 已处理文件数
    /// </summary>
    int ProcessedFiles,
    
    /// <summary>
    /// 新增文件数
    /// </summary>
    int AddedFiles,
    
    /// <summary>
    /// 删除文件数
    /// </summary>
    int RemovedFiles,
    
    /// <summary>
    /// 更新文件数
    /// </summary>
    int UpdatedFiles,
    
    /// <summary>
    /// 错误列表
    /// </summary>
    List<string> Errors,
    
    /// <summary>
    /// 开始时间
    /// </summary>
    DateTime? StartedAt = null,
    
    /// <summary>
    /// 完成时间
    /// </summary>
    DateTime? CompletedAt = null
);

/// <summary>
/// 同步任务启动响应
/// </summary>
public record SyncStartResponse(
    /// <summary>
    /// 同步任务 ID
    /// </summary>
    string TaskId,
    
    /// <summary>
    /// 消息
    /// </summary>
    string Message
);

#endregion

#region 文件操作请求 DTOs

/// <summary>
/// 创建文件夹请求
/// </summary>
public record CreateFolderRequest(
    /// <summary>
    /// 文件夹名称
    /// </summary>
    string Name,
    
    /// <summary>
    /// 父文件夹 ID（为空表示根目录）
    /// </summary>
    string? ParentId = null
);

/// <summary>
/// 重命名请求
/// </summary>
public record RenameRequest(
    /// <summary>
    /// 新名称
    /// </summary>
    string NewName
);

/// <summary>
/// 移动文件请求
/// </summary>
public record MoveFilesRequest(
    /// <summary>
    /// 要移动的文件/文件夹 ID 数组
    /// </summary>
    string[] ItemIds,
    
    /// <summary>
    /// 目标文件夹 ID（为空表示根目录）
    /// </summary>
    string? TargetFolderId = null
);

/// <summary>
/// 复制文件请求
/// </summary>
public record CopyFilesRequest(
    /// <summary>
    /// 要复制的文件/文件夹 ID 数组
    /// </summary>
    string[] ItemIds,
    
    /// <summary>
    /// 目标文件夹 ID（为空表示根目录）
    /// </summary>
    string? TargetFolderId = null
);

#endregion
