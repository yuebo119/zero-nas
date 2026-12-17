using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security;
using System.Security.Cryptography;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;

namespace Nexus.Core.Services;

/// <summary>
/// 文件服务实现
/// 提供文件的 CRUD、上传、下载、分片上传等功能
/// </summary>
public class FileService : IFileService
{
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<FileService> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider;
    private readonly IFullTextSearchService? _fullTextSearchService;
    private readonly IQuotaService? _quotaService;
    private readonly FileAccessPolicy? _accessPolicy;

    // 每用户一把配额锁：把"读用量→比较→写盘→记记录"串行化。
    // SQLite 单实例部署下这就足以消除并发超额；多实例需换成 DB 原子预留。
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> QuotaLocks = new();

    // 分片临时目录
    private static readonly string ChunkTempDir = Path.Combine(Path.GetTempPath(), "nexus-chunks");
    
    // 默认缩略图 URL 基础路径
    private const string ThumbnailBaseUrl = "/api/v1/files";

    public FileService(
        IFileRepository fileRepository,
        IUserRepository userRepository,
        IStorageProvider storageProvider,
        ICurrentUserService currentUserService,
        ISettingsService settingsService,
        ILogger<FileService> logger,
        IFullTextSearchService? fullTextSearchService = null,
        IQuotaService? quotaService = null,
        IPermissionService? permissionService = null,
        IFolderPermissionRepository? folderPermissionRepository = null)
    {
        _fileRepository = fileRepository;
        _userRepository = userRepository;
        _storageProvider = storageProvider;
        _currentUserService = currentUserService;
        _settingsService = settingsService;
        _logger = logger;
        _fullTextSearchService = fullTextSearchService;
        _quotaService = quotaService;
        _accessPolicy = permissionService != null && folderPermissionRepository != null
            ? new FileAccessPolicy(fileRepository, permissionService, userRepository, folderPermissionRepository)
            : null;
        _contentTypeProvider = new FileExtensionContentTypeProvider();
        
        // 确保分片临时目录存在
        Directory.CreateDirectory(ChunkTempDir);
    }

    #region 文件列表查询

    /// <summary>
    /// 获取文件列表（支持分页、排序、筛选）
    /// </summary>
    public async Task<FileListResponse> GetFilesAsync(GetFilesRequest request, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("获取文件列表: UserId={UserId}, FolderId={FolderId}, Search={Search}", 
            currentUser.Id, request.FolderId, request.Search);

        // 验证排序字段
        var validSortFields = new[] { "name", "size", "createdAt", "updatedAt" };
        var sortBy = validSortFields.Contains(request.SortBy.ToLowerInvariant()) 
            ? request.SortBy.ToLowerInvariant() 
            : "name";
        var sortOrder = request.SortOrder.ToLowerInvariant() == "desc" ? "desc" : "asc";

        if (_accessPolicy != null)
        {
            var candidates = new List<FileItem>();
            string breadcrumbOwner = currentUser.Id;
            if (string.IsNullOrEmpty(request.FolderId))
            {
                candidates.AddRange((await _fileRepository.GetAllByOwnerAsync(currentUser.Id, includeDeleted: false))
                    .Where(f => f.ParentId == null));
                candidates.AddRange(await _accessPolicy.GetSharedRootsAsync(currentUser.Id, ct));
            }
            else
            {
                var folder = await _accessPolicy.RequireByIdAsync(currentUser.Id, request.FolderId, ResourcePermission.Read, ct)
                    ?? throw new FileNotFoundException("文件夹不存在");
                breadcrumbOwner = folder.OwnerId;
                candidates.AddRange(await _fileRepository.GetChildrenAsync(folder.Id, folder.OwnerId));
            }

            var visible = new List<FileItem>();
            foreach (var candidate in candidates.Where(f => !f.IsDeleted))
            {
                if (!string.IsNullOrWhiteSpace(request.Search)
                    && !candidate.Name.Contains(request.Search, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(request.Type)
                    && !string.Equals(request.Type, candidate.IsDirectory ? "folder" : "file", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (await _accessPolicy.CanReadAsync(currentUser.Id, candidate, ct))
                {
                    visible.Add(candidate);
                }
            }

            visible = sortOrder == "desc"
                ? visible.OrderByDescending(f => SortValue(f, sortBy)).ToList()
                : visible.OrderBy(f => SortValue(f, sortBy)).ToList();
            var page = Math.Max(1, request.Page);
            var pageSize = Math.Clamp(request.PageSize, 1, 200);
            var visibleItems = visible.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            var breadcrumbCandidates = await _fileRepository.GetBreadcrumbsAsync(request.FolderId, breadcrumbOwner);
            var readableBreadcrumbs = new List<BreadcrumbDto>();
            foreach (var breadcrumb in breadcrumbCandidates)
            {
                var crumbFile = await _fileRepository.GetByIdAsync(breadcrumb.Id);
                if (crumbFile != null && await _accessPolicy.CanReadAsync(currentUser.Id, crumbFile, ct))
                {
                    readableBreadcrumbs.Add(new BreadcrumbDto(breadcrumb.Id, breadcrumb.Name));
                }
            }
            return new FileListResponse(
                visibleItems.Select(item => FileItemDto.FromEntity(item, ThumbnailBaseUrl)).ToList(),
                readableBreadcrumbs,
                PaginationDto.Create(page, pageSize, visible.Count));
        }

        // 查询文件列表
        var (items, total) = await _fileRepository.GetFilesAsync(
            currentUser.Id,
            request.FolderId,
            request.Search,
            request.Type,
            sortBy,
            sortOrder,
            request.Page,
            request.PageSize,
            ct: ct);

        // 获取面包屑（限定当前用户，避免他人 folderId 泄露目录名）
        var breadcrumbs = await _fileRepository.GetBreadcrumbsAsync(request.FolderId, currentUser.Id);
        var breadcrumbDtos = breadcrumbs.Select(b => new BreadcrumbDto(b.Id, b.Name));

        // 转换为 DTO
        var itemDtos = items.Select(item => FileItemDto.FromEntity(item, ThumbnailBaseUrl));
        var pagination = PaginationDto.Create(request.Page, request.PageSize, total);

        _logger.LogInformation("获取文件列表成功: UserId={UserId}, Total={Total}", currentUser.Id, total);

        return new FileListResponse(itemDtos, breadcrumbDtos, pagination);
    }

    /// <summary>
    /// 根据 ID 获取文件
    /// </summary>
    public async Task<FileItemDto?> GetFileByIdAsync(string fileId, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        var file = await _fileRepository.GetByIdWithDetailsAsync(fileId);
        if (file == null)
        {
            return null;
        }
        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Read, ct);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            return null;
        }

        return FileItemDto.FromEntity(file, ThumbnailBaseUrl);
    }

    #endregion


    #region 文件上传

    /// <summary>
    /// 校验扩展名是否在系统设置的上传白名单内（storage.allowed_file_types）。
    /// 语义为 opt-in：管理员从未在设置里保存过该列表时不限制（保持存量行为），
    /// 保存后按列表强制；列表为空数组表示禁止所有带扩展名文件。
    /// </summary>
    private async Task ValidateAllowedExtensionAsync(string fileName)
    {
        var allowed = await _settingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null);
        if (allowed == null)
        {
            return;
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension))
        {
            return;
        }

        var normalized = allowed
            .Select(e => e.Trim().ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Select(e => e.StartsWith('.') ? e : $".{e}")
            .ToHashSet();

        if (!normalized.Contains(extension))
        {
            throw new ArgumentException(
                $"不允许上传该类型文件（{extension}）。允许的类型：{string.Join("、", normalized.OrderBy(e => e, StringComparer.Ordinal))}");
        }
    }

    /// <summary>
    /// 上传文件（普通上传，适用于小文件）
    /// </summary>
    public async Task<FileItemDto> UploadAsync(Stream stream, string fileName, string? folderId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        var gate = QuotaLocks.GetOrAdd(currentUser.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        var reserved = false;
        try
        {
            if (_quotaService != null)
            {
                reserved = await _quotaService.TryReserveStorageAsync(currentUser.Id, stream.Length);
                if (!reserved)
                {
                    throw new QuotaExceededException("存储空间不足");
                }
            }
            return await UploadCoreAsync(stream, fileName, folderId, reserved);
        }
        finally
        {
            if (reserved && _quotaService != null)
            {
                await _quotaService.ReleaseStorageReservationAsync(currentUser.Id, stream.Length);
            }
            gate.Release();
        }
    }

    private async Task<FileItemDto> UploadCoreAsync(Stream stream, string fileName, string? folderId, bool storageReserved = false)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("开始上传文件: FileName={FileName}, FolderId={FolderId}, UserId={UserId}", 
            fileName, folderId, currentUser.Id);

        // 清理文件名
        var sanitizedFileName = PathHelper.SanitizeFileName(fileName);
        if (string.IsNullOrWhiteSpace(sanitizedFileName))
        {
            throw new ArgumentException("无效的文件名", nameof(fileName));
        }

        // 校验扩展名白名单（系统设置 storage.allowed_file_types，未配置时不限制）
        await ValidateAllowedExtensionAsync(sanitizedFileName);

        // 验证父文件夹
        await ValidateParentFolderAsync(folderId, currentUser.Id);

        // 检查存储配额
        var fileSize = stream.Length;
        await CheckSingleFileLimitAsync(currentUser.Id, fileSize);
        if (!storageReserved)
        {
            await CheckStorageQuotaAsync(currentUser, fileSize);
        }

        // 生成唯一文件名（避免冲突）
        var uniqueFileName = await GenerateUniqueFileNameAsync(sanitizedFileName, folderId, currentUser.Id);
        
        // 构建虚拟路径
        var virtualPath = await BuildVirtualPathAsync(uniqueFileName, folderId);
        
        // 转换为物理路径（用户根：{配置根}/users/{userId}）
        var physicalPath = await ToPhysicalPathAsync(virtualPath, currentUser.Id);
        physicalPath = await DownloadPathPolicy.ResolveUniquePathAsync(
            physicalPath,
            (candidate, ct) => _fileRepository.ExistsByPhysicalPathAsync(candidate, currentUser.Id, ct));
        uniqueFileName = Path.GetFileName(physicalPath);
        virtualPath = await BuildVirtualPathAsync(uniqueFileName, folderId);

        // 跨用户物理路径碰撞防护：先确认该路径未被其他用户占用，
        // 否则 SaveAsync(FileMode.Create) 会直接覆盖他人文件内容。
        await EnsurePhysicalPathExclusiveAsync(currentUser.Id, physicalPath, includeDescendants: false);

        // 保存文件到磁盘
        await _storageProvider.SaveAsync(physicalPath, stream);

        // 获取 MIME 类型
        var extension = Path.GetExtension(sanitizedFileName).ToLowerInvariant();
        if (!_contentTypeProvider.TryGetContentType(sanitizedFileName, out var mimeType))
        {
            mimeType = "application/octet-stream";
        }

        // 创建文件记录（带重试逻辑处理并发冲突）
        const int maxRetries = 3;
        FileItem? fileItem = null;
        
        for (var retry = 0; retry < maxRetries; retry++)
        {
            try
            {
                // 如果是重试，需要重新生成文件名
                if (retry > 0)
                {
                    uniqueFileName = GenerateTimestampedFileName(sanitizedFileName);
                    virtualPath = await BuildVirtualPathAsync(uniqueFileName, folderId);
                    var newPhysicalPath = await ToPhysicalPathAsync(virtualPath, currentUser.Id);
                    
                    // 重命名物理文件
                    if (physicalPath != newPhysicalPath)
                    {
                        await _storageProvider.MoveAsync(physicalPath, newPhysicalPath);
                        physicalPath = newPhysicalPath;
                    }
                    
                    _logger.LogDebug("并发冲突，重试上传: Retry={Retry}, NewFileName={NewFileName}", 
                        retry, uniqueFileName);
                }

                fileItem = new FileItem
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = uniqueFileName,
                    Path = virtualPath,
                    PhysicalPath = physicalPath,
                    Size = fileSize,
                    MimeType = mimeType,
                    Extension = extension,
                    IsDirectory = false,
                    ParentId = folderId,
                    OwnerId = currentUser.Id,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await _fileRepository.CreateAsync(fileItem);
                _fullTextSearchService?.IndexFile(fileItem);
                break; // 成功，退出重试循环
            }
            catch (Exception ex) 
                when (ex.InnerException?.Message.Contains("UNIQUE constraint failed") == true ||
                      ex.Message.Contains("UNIQUE constraint failed"))
            {
                if (retry == maxRetries - 1)
                {
                    // 最后一次重试也失败，删除物理文件并抛出异常
                    try { await _storageProvider.DeleteAsync(physicalPath); } catch { }
                    throw new InvalidOperationException("文件上传失败：无法生成唯一文件名", ex);
                }
                // 继续重试
            }
        }

        if (fileItem == null)
        {
            throw new InvalidOperationException("文件上传失败");
        }

        // 更新用户存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("文件上传成功: FileId={FileId}, FileName={FileName}, Size={Size}", 
            fileItem.Id, fileItem.Name, fileItem.Size);

        return FileItemDto.FromEntity(fileItem, ThumbnailBaseUrl);
    }

    /// <summary>
    /// 上传分片（适用于大文件）
    /// </summary>
    public async Task<ChunkUploadResult> UploadChunkAsync(ChunkUploadRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("上传分片: FileId={FileId}, ChunkIndex={ChunkIndex}/{TotalChunks}", 
            request.FileId, request.ChunkIndex, request.TotalChunks);

        // 验证参数
        if (request.ChunkIndex < 0 || request.ChunkIndex >= request.TotalChunks)
        {
            throw new ArgumentException("无效的分片索引");
        }

        // 路径遍历防护：FileId 不允许含路径分隔符或 ..
        if (string.IsNullOrWhiteSpace(request.FileId) ||
            request.FileId.Contains("..") ||
            request.FileId.Contains('/') ||
            request.FileId.Contains('\\') ||
            request.FileId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("无效的文件标识");
        }

        if (request.ChunkIndex == 0)
        {
            await ValidateParentFolderAsync(request.FolderId, currentUser.Id);
        }

        // 首个分片一次预留整个文件的临时空间，合并时释放并转入实际占用。
        if (request.ChunkIndex == 0 && _quotaService != null)
        {
            if (!await ChunkQuotaReservations.TryReserveAsync(request.FileId, currentUser.Id, request.TotalSize, _quotaService))
            {
                throw new QuotaExceededException("存储空间不足");
            }
        }

        var chunkDir = Path.Combine(ChunkTempDir, currentUser.Id, request.FileId);
        try
        {
        // 创建分片目录
        Directory.CreateDirectory(chunkDir);

        // 保存分片
        var chunkPath = Path.Combine(chunkDir, $"{request.ChunkIndex:D6}");
        await using (var fileStream = new FileStream(chunkPath, FileMode.Create, FileAccess.Write))
        {
            await request.ChunkData.CopyToAsync(fileStream);
        }

        // 保存元数据（仅在第一个分片时）
        if (request.ChunkIndex == 0)
        {
            var metadataPath = Path.Combine(chunkDir, "metadata.json");
            var metadata = System.Text.Json.JsonSerializer.Serialize(new
            {
                request.FileName,
                request.TotalChunks,
                request.TotalSize,
                request.FolderId,
                UserId = currentUser.Id,
                CreatedAt = DateTime.UtcNow
            });
            await File.WriteAllTextAsync(metadataPath, metadata);
        }
        }
        catch
        {
            if (request.ChunkIndex == 0 && _quotaService != null)
            {
                await ChunkQuotaReservations.ReleaseAsync(request.FileId, currentUser.Id, _quotaService);
            }
            throw;
        }

        // 统计已上传的分片数
        var uploadedChunks = Directory.GetFiles(chunkDir, "??????").Length;
        var isComplete = uploadedChunks == request.TotalChunks;

        _logger.LogDebug("分片上传完成: FileId={FileId}, Uploaded={Uploaded}/{Total}", 
            request.FileId, uploadedChunks, request.TotalChunks);

        return new ChunkUploadResult(
            request.FileId,
            request.ChunkIndex,
            isComplete,
            uploadedChunks,
            request.TotalChunks);
    }

    /// <summary>
    /// 合并分片
    /// </summary>
    public async Task<FileItemDto> MergeChunksAsync(MergeChunksRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        var gate = QuotaLocks.GetOrAdd(currentUser.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            return await MergeChunksCoreAsync(request, currentUser);
        }
        finally
        {
            if (_quotaService != null)
            {
                await ChunkQuotaReservations.ReleaseAsync(request.FileId, currentUser.Id, _quotaService);
            }
            gate.Release();
        }
    }

    private async Task<FileItemDto> MergeChunksCoreAsync(MergeChunksRequest request, User currentUser)
    {
        // 与 UploadChunk 相同的 FileId 校验：合并会用 FileId 拼目录并递归删除，
        // 不校验即可读写/删除他人分片目录。
        if (string.IsNullOrWhiteSpace(request.FileId)
            || request.FileId.Contains("..")
            || request.FileId.Contains('/')
            || request.FileId.Contains('\\')
            || request.FileId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("无效的文件标识");
        }


        // 校验扩展名白名单（与普通上传同一规则，分片上传不能在合并时才放行）
        await ValidateAllowedExtensionAsync(request.FileName);
        
        _logger.LogDebug("开始合并分片: FileId={FileId}, FileName={FileName}", 
            request.FileId, request.FileName);

        var chunkDir = Path.Combine(ChunkTempDir, currentUser.Id, request.FileId);
        if (!Directory.Exists(chunkDir))
        {
            throw new FileNotFoundException("分片数据不存在");
        }

        // 读取元数据
        var metadataPath = Path.Combine(chunkDir, "metadata.json");
        if (!File.Exists(metadataPath))
        {
            throw new FileNotFoundException("分片元数据不存在");
        }

        var metadataJson = await File.ReadAllTextAsync(metadataPath);
        using var metadata = System.Text.Json.JsonDocument.Parse(metadataJson);
        var totalChunks = metadata.RootElement.GetProperty("TotalChunks").GetInt32();
        var totalSize = metadata.RootElement.GetProperty("TotalSize").GetInt64();

        // 合并前确保临时分片预留仍有效；已有预留会复用，失败重试则重新预留。
        await CheckSingleFileLimitAsync(currentUser.Id, totalSize);
        if (_quotaService != null && !await ChunkQuotaReservations.TryReserveAsync(request.FileId, currentUser.Id, totalSize, _quotaService))
        {
            throw new QuotaExceededException("存储空间不足");
        }
        var folderId = metadata.RootElement.TryGetProperty("FolderId", out var folderIdProp) 
            ? folderIdProp.GetString() 
            : request.FolderId;

        // 验证所有分片都已上传
        var chunkFiles = Directory.GetFiles(chunkDir, "??????").OrderBy(f => f).ToArray();
        if (chunkFiles.Length != totalChunks)
        {
            throw new InvalidOperationException($"分片不完整: 期望 {totalChunks} 个，实际 {chunkFiles.Length} 个");
        }

        // 清理文件名
        var sanitizedFileName = PathHelper.SanitizeFileName(request.FileName);
        
        // 验证父文件夹
        await ValidateParentFolderAsync(folderId, currentUser.Id);

        // 生成唯一文件名
        var uniqueFileName = await GenerateUniqueFileNameAsync(sanitizedFileName, folderId, currentUser.Id);
        
        // 构建路径
        var virtualPath = await BuildVirtualPathAsync(uniqueFileName, folderId);
        var physicalPath = await ToPhysicalPathAsync(virtualPath, currentUser.Id);
        physicalPath = await DownloadPathPolicy.ResolveUniquePathAsync(
            physicalPath,
            (candidate, ct) => _fileRepository.ExistsByPhysicalPathAsync(candidate, currentUser.Id, ct));
        uniqueFileName = Path.GetFileName(physicalPath);
        virtualPath = await BuildVirtualPathAsync(uniqueFileName, folderId);

        // 确保目录存在
        PathHelper.EnsureDirectoryExists(physicalPath);

        // 合并分片
        await using (var destStream = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write))
        {
            foreach (var chunkFile in chunkFiles)
            {
                await using var chunkStream = new FileStream(chunkFile, FileMode.Open, FileAccess.Read);
                await chunkStream.CopyToAsync(destStream);
            }
        }

        // 验证文件大小
        var actualSize = new FileInfo(physicalPath).Length;
        if (actualSize != totalSize)
        {
            // 删除不完整的文件
            File.Delete(physicalPath);
            throw new InvalidOperationException($"文件大小不匹配: 期望 {totalSize}，实际 {actualSize}");
        }

        // 获取 MIME 类型
        var extension = Path.GetExtension(sanitizedFileName).ToLowerInvariant();
        if (!_contentTypeProvider.TryGetContentType(sanitizedFileName, out var mimeType))
        {
            mimeType = "application/octet-stream";
        }

        // 创建文件记录
        var fileItem = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = uniqueFileName,
            Path = virtualPath,
            PhysicalPath = physicalPath,
            Size = totalSize,
            MimeType = mimeType,
            Extension = extension,
            IsDirectory = false,
            ParentId = folderId,
            OwnerId = currentUser.Id,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _fileRepository.CreateAsync(fileItem);

        // 清理分片临时文件
        try
        {
            Directory.Delete(chunkDir, recursive: true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "清理分片临时文件失败: {ChunkDir}", chunkDir);
        }

        // 更新用户存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("分片合并成功: FileId={FileId}, FileName={FileName}, Size={Size}", 
            fileItem.Id, fileItem.Name, fileItem.Size);

        return FileItemDto.FromEntity(fileItem, ThumbnailBaseUrl);
    }

    #endregion


    #region 文件下载

    /// <summary>
    /// 下载文件
    /// </summary>
    public async Task<FileDownloadResult> DownloadAsync(string fileId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("下载文件: FileId={FileId}, UserId={UserId}", fileId, currentUser.Id);

        var file = await _fileRepository.GetByIdAsync(fileId) ?? throw new FileNotFoundException("文件不存在");

        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Read);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权访问此文件");
        }

        // 不能下载文件夹
        if (file.IsDirectory)
        {
            throw new InvalidOperationException("不能下载文件夹");
        }

        // 检查文件是否在回收站
        if (file.IsDeleted)
        {
            throw new InvalidOperationException("文件已被删除");
        }

        // 读取文件流
        var stream = await _storageProvider.ReadAsync(file.PhysicalPath);
        var contentType = file.MimeType ?? "application/octet-stream";

        // 冷热统计触点：更新最后访问时间，失败不影响下载本身
        try
        {
            await _fileRepository.TouchAccessAsync(fileId, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "更新最后访问时间失败: {FileId}", fileId);
        }

        _logger.LogInformation("文件下载开始: FileId={FileId}, FileName={FileName}", fileId, file.Name);

        return new FileDownloadResult(stream, file.Name, contentType, file.Size);
    }

    #endregion

    #region 文件夹操作

    /// <summary>
    /// 创建文件夹
    /// </summary>
    public async Task<FileItemDto> CreateFolderAsync(string name, string? parentId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("创建文件夹: Name={Name}, ParentId={ParentId}, UserId={UserId}", 
            name, parentId, currentUser.Id);

        // 清理文件夹名
        var sanitizedName = PathHelper.SanitizeFileName(name);
        if (string.IsNullOrWhiteSpace(sanitizedName))
        {
            throw new ArgumentException("无效的文件夹名称", nameof(name));
        }

        // 验证父文件夹
        await ValidateParentFolderAsync(parentId, currentUser.Id);

        // 检查名称是否已存在
        if (await _fileRepository.ExistsByNameInParentAsync(sanitizedName, parentId, currentUser.Id))
        {
            throw new InvalidOperationException($"文件夹 '{sanitizedName}' 已存在");
        }

        // 构建路径
        var virtualPath = await BuildVirtualPathAsync(sanitizedName, parentId);
        var physicalPath = await ToPhysicalPathAsync(virtualPath, currentUser.Id);

        // 跨用户碰撞防护：Directory.CreateDirectory 对已存在目录幂等，
        // 若该物理目录已属他人，两人的记录会指向同一棵目录树（删除互踩）。
        await EnsurePhysicalPathExclusiveAsync(currentUser.Id, physicalPath, includeDescendants: false);

        _logger.LogDebug("创建物理目录: VirtualPath={VirtualPath}, PhysicalPath={PhysicalPath}", 
            virtualPath, physicalPath);

        // 创建物理目录
        Directory.CreateDirectory(physicalPath);

        // 创建文件夹记录
        var folder = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = sanitizedName,
            Path = virtualPath,
            PhysicalPath = physicalPath,
            Size = 0,
            IsDirectory = true,
            ParentId = parentId,
            OwnerId = currentUser.Id,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        try
        {
            await _fileRepository.CreateAsync(folder);
        }
        catch (Exception ex) when (ex.InnerException?.Message.Contains("UNIQUE constraint failed") == true
            || ex.Message.Contains("UNIQUE constraint failed"))
        {
            // 唯一索引兜底：并发创建同名目录时后到者拿到明确错误
            throw new InvalidOperationException($"文件夹 '{sanitizedName}' 已存在", ex);
        }

        _logger.LogInformation("文件夹创建成功: FolderId={FolderId}, Name={Name}, PhysicalPath={PhysicalPath}", 
            folder.Id, folder.Name, folder.PhysicalPath);

        return FileItemDto.FromEntity(folder, ThumbnailBaseUrl);
    }

    #endregion

    #region 重命名

    /// <summary>
    /// 重命名文件/文件夹
    /// </summary>
    public async Task<FileItemDto> RenameAsync(string fileId, string newName)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("重命名: FileId={FileId}, NewName={NewName}", fileId, newName);

        // 清理新名称
        var sanitizedName = PathHelper.SanitizeFileName(newName);
        if (string.IsNullOrWhiteSpace(sanitizedName))
        {
            throw new ArgumentException("无效的名称", nameof(newName));
        }

        // 获取文件
        var file = await _fileRepository.GetByIdAsync(fileId) ?? throw new FileNotFoundException("文件不存在");

        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Write);
            await _accessPolicy.RequireSubtreeAsync(currentUser.Id, file, ResourcePermission.Write);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权操作此文件");
        }

        // 检查是否在回收站
        if (file.IsDeleted)
        {
            throw new InvalidOperationException("不能重命名回收站中的文件");
        }

        // 重命名同样受扩展名白名单约束：否则先上传允许类型，再改名成 .exe/.html 即绕过策略。
        if (!file.IsDirectory)
        {
            await ValidateAllowedExtensionAsync(sanitizedName);
        }

        // 如果名称相同，直接返回
        if (file.Name == sanitizedName)
        {
            return FileItemDto.FromEntity(file, ThumbnailBaseUrl);
        }

        // 检查新名称是否已存在
        if (await _fileRepository.ExistsByNameInParentAsync(sanitizedName, file.ParentId, currentUser.Id, fileId))
        {
            throw new InvalidOperationException($"'{sanitizedName}' 已存在");
        }

        // 构建新路径
        var parentPath = file.ParentId != null 
            ? (await _fileRepository.GetByIdAsync(file.ParentId))?.Path ?? ""
            : "";
        var newVirtualPath = string.IsNullOrEmpty(parentPath) 
            ? sanitizedName 
            : $"{parentPath}/{sanitizedName}";
        var newPhysicalPath = await ToPhysicalPathAsync(newVirtualPath, file.OwnerId);

        // 目标路径归属校验：重命名/移动同样会覆盖物理文件，必须与上传走同一守卫。
        await EnsurePhysicalPathExclusiveAsync(currentUser.Id, newPhysicalPath, includeDescendants: file.IsDirectory);
        EnsurePhysicalTargetAvailable(file.PhysicalPath, newPhysicalPath);

        // 移动物理文件/目录
        await _storageProvider.MoveAsync(file.PhysicalPath, newPhysicalPath);

        // 更新数据库记录
        var oldPath = file.Path;
        file.Name = sanitizedName;
        file.Path = newVirtualPath;
        file.PhysicalPath = newPhysicalPath;
        file.UpdatedAt = DateTime.UtcNow;

        await _fileRepository.UpdateAsync(file);

        // 如果是文件夹，需要更新所有子项的路径
        if (file.IsDirectory)
        {
            await UpdateChildrenPathsAsync(file.Id, oldPath, newVirtualPath, file.OwnerId);
        }

        _logger.LogInformation("重命名成功: FileId={FileId}, OldName -> NewName", fileId);

        return FileItemDto.FromEntity(file, ThumbnailBaseUrl);
    }

    #endregion


    #region 移动和复制

    /// <summary>
    /// 移动文件/文件夹
    /// </summary>
    public async Task MoveAsync(string[] itemIds, string? targetFolderId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("移动文件: ItemIds={ItemIds}, TargetFolderId={TargetFolderId}", 
            string.Join(",", itemIds), targetFolderId);

        if (itemIds.Length == 0)
        {
            return;
        }

        // 验证目标文件夹
        await ValidateParentFolderAsync(targetFolderId, currentUser.Id);

        // 获取目标文件夹路径
        var targetPath = "";
        if (targetFolderId != null)
        {
            var targetFolder = await _fileRepository.GetByIdAsync(targetFolderId);
            if (targetFolder == null || !targetFolder.IsDirectory)
            {
                throw new InvalidOperationException("目标文件夹不存在");
            }
            targetPath = targetFolder.Path;
        }

        // 批量获取所有文件，避免 N+1 查询
        var allItems = await _fileRepository.GetByIdsAsync(itemIds);
        var itemMap = allItems.ToDictionary(i => i.Id);

        foreach (var itemId in itemIds)
        {
            if (!itemMap.TryGetValue(itemId, out var item))
            {
                _logger.LogWarning("跳过无效文件: {ItemId}", itemId);
                continue;
            }
            if (_accessPolicy != null)
            {
                await _accessPolicy.RequireAsync(currentUser.Id, item, ResourcePermission.Write | ResourcePermission.Delete);
                await _accessPolicy.RequireSubtreeAsync(currentUser.Id, item, ResourcePermission.Write | ResourcePermission.Delete);
            }
            else if (item.OwnerId != currentUser.Id)
            {
                _logger.LogWarning("跳过无权限文件: {ItemId}", itemId);
                continue;
            }

            // 不能移动到自身或其子目录
            if (item.IsDirectory && targetFolderId != null)
            {
                var targetAncestors = await _fileRepository.GetBreadcrumbsAsync(targetFolderId, item.OwnerId);
                if (targetAncestors.Any(a => a.Id == itemId))
                {
                    throw new InvalidOperationException("不能将文件夹移动到其子目录中");
                }
            }

            // 检查目标位置是否已存在同名文件，如果存在则自动重命名
            var newName = item.Name;
            if (await _fileRepository.ExistsByNameInParentAsync(newName, targetFolderId, currentUser.Id))
            {
                newName = await GetUniqueNameAsync(item.Name, targetFolderId, currentUser.Id, item.IsDirectory);
                _logger.LogDebug("目标位置已存在同名文件，自动重命名为: {NewName}", newName);
            }

            // 构建新路径
            var newVirtualPath = string.IsNullOrEmpty(targetPath) 
                ? newName 
                : $"{targetPath}/{newName}";
            var newPhysicalPath = await ToPhysicalPathAsync(newVirtualPath, item.OwnerId);

            // 目标路径归属校验（移动会覆盖目标物理文件/目录）
            await EnsurePhysicalPathExclusiveAsync(currentUser.Id, newPhysicalPath, includeDescendants: item.IsDirectory);
            EnsurePhysicalTargetAvailable(item.PhysicalPath, newPhysicalPath);

            // 移动物理文件
            await _storageProvider.MoveAsync(item.PhysicalPath, newPhysicalPath);

            // 更新数据库
            var oldPath = item.Path;
            item.Name = newName; // 更新文件名（可能已重命名）
            item.ParentId = targetFolderId;
            item.Path = newVirtualPath;
            item.PhysicalPath = newPhysicalPath;
            item.UpdatedAt = DateTime.UtcNow;

            await _fileRepository.UpdateAsync(item);

            // 如果是文件夹，更新子项路径
            if (item.IsDirectory)
            {
                await UpdateChildrenPathsAsync(item.Id, oldPath, newVirtualPath, item.OwnerId);
            }
        }

        _logger.LogInformation("文件移动成功: Count={Count}", itemIds.Length);
    }

    /// <summary>
    /// 复制文件/文件夹
    /// </summary>
    public async Task CopyAsync(string[] itemIds, string? targetFolderId, IProgress<double>? progress = null)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("复制文件: ItemIds={ItemIds}, TargetFolderId={TargetFolderId}", 
            string.Join(",", itemIds), targetFolderId);

        if (itemIds.Length == 0)
        {
            return;
        }

        // 验证目标文件夹
        await ValidateParentFolderAsync(targetFolderId, currentUser.Id);

        // 批量获取所有文件，避免 N+1 查询
        var allItems = await _fileRepository.GetByIdsAsync(itemIds);
        var validItems = new List<FileItem>();
        foreach (var item in allItems)
        {
            if (_accessPolicy != null)
            {
                await _accessPolicy.RequireAsync(currentUser.Id, item, ResourcePermission.Read);
                await _accessPolicy.RequireSubtreeAsync(currentUser.Id, item, ResourcePermission.Read);
                validItems.Add(item);
            }
            else if (item.OwnerId == currentUser.Id)
            {
                validItems.Add(item);
            }
        }

        // 计算总大小（用于进度报告）
        long totalSize = 0;
        long copiedSize = 0;
        foreach (var item in validItems)
        {
            totalSize += await CalculateItemSizeAsync(item);
        }

        var reserved = _quotaService != null && await _quotaService.TryReserveStorageAsync(currentUser.Id, totalSize);
        if (_quotaService != null && !reserved)
        {
            throw new QuotaExceededException("存储空间不足");
        }
        try
        {
        // 获取目标文件夹路径
        var targetPath = "";
        if (targetFolderId != null)
        {
            var targetFolder = await _fileRepository.GetByIdAsync(targetFolderId);
            if (targetFolder != null)
            {
                targetPath = targetFolder.Path;
            }
        }

        foreach (var item in validItems)
        {

            // 复制单个项目
            var itemProgress = new Progress<double>(p =>
            {
                if (progress != null && totalSize > 0)
                {
                    var overallProgress = (copiedSize + (item.Size * p / 100)) / totalSize * 100;
                    progress.Report(overallProgress);
                }
            });

            await CopyItemAsync(item, targetFolderId, targetPath, currentUser.Id, itemProgress);
            copiedSize += item.Size;
        }

        // 更新存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("文件复制成功: Count={Count}", itemIds.Length);
        }
        finally
        {
            if (reserved && _quotaService != null)
            {
                await _quotaService.ReleaseStorageReservationAsync(currentUser.Id, totalSize);
            }
        }
    }

    /// <summary>
    /// 复制单个文件/文件夹
    /// </summary>
    private async Task CopyItemAsync(FileItem item, string? targetFolderId, string targetPath, 
        string userId, IProgress<double>? progress = null)
    {
        // 生成唯一名称
        var newName = await GenerateUniqueFileNameAsync(item.Name, targetFolderId, userId);
        var newVirtualPath = string.IsNullOrEmpty(targetPath) 
            ? newName 
            : $"{targetPath}/{newName}";
        var newPhysicalPath = await ToPhysicalPathAsync(newVirtualPath, userId);

        // 目标路径归属校验（复制同样会写盘；目录还会递归写入子项）
        await EnsurePhysicalPathExclusiveAsync(userId, newPhysicalPath, includeDescendants: item.IsDirectory);

        if (item.IsDirectory)
        {
            // 创建目录
            Directory.CreateDirectory(newPhysicalPath);

            // 创建数据库记录
            var newFolder = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = newName,
                Path = newVirtualPath,
                PhysicalPath = newPhysicalPath,
                Size = 0,
                IsDirectory = true,
                ParentId = targetFolderId,
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _fileRepository.CreateAsync(newFolder);

            // 递归复制直接子项（每层只查直接子项，递归自然处理深层）
            var children = await _fileRepository.GetChildrenAsync(item.Id, item.OwnerId);
            foreach (var child in children)
            {
                await CopyItemAsync(child, newFolder.Id, newVirtualPath, userId, null);
            }
        }
        else
        {
            // 复制文件
            await _storageProvider.CopyAsync(item.PhysicalPath, newPhysicalPath, progress);

            // 创建数据库记录
            var newFile = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = newName,
                Path = newVirtualPath,
                PhysicalPath = newPhysicalPath,
                Size = item.Size,
                MimeType = item.MimeType,
                Extension = item.Extension,
                IsDirectory = false,
                ParentId = targetFolderId,
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _fileRepository.CreateAsync(newFile);
        }
    }

    #endregion

    #region 删除和回收站

    /// <summary>
    /// 删除文件/文件夹
    /// </summary>
    public async Task DeleteAsync(string fileId, bool permanent = false)
    {
        await DeleteManyAsync([fileId], permanent);
    }

    /// <summary>
    /// 批量删除文件/文件夹
    /// </summary>
    public async Task DeleteManyAsync(string[] fileIds, bool permanent = false)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("删除文件: FileIds={FileIds}, Permanent={Permanent}", 
            string.Join(",", fileIds), permanent);

        // 批量获取所有文件，避免 N+1 查询；去重并只处理最上层，避免父项先删后子项再次移动物理路径。
        var allFiles = await _fileRepository.GetByIdsAsync(fileIds.Distinct(StringComparer.Ordinal).ToArray());
        var fileMap = allFiles.ToDictionary(f => f.Id);
        var distinctIds = await FilterTopLevelIdsAsync(fileIds, fileMap);
        var originallyDeleted = allFiles.Where(f => f.IsDeleted).Select(f => f.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var fileId in distinctIds)
        {
            if (!fileMap.TryGetValue(fileId, out var file))
            {
                _logger.LogWarning("跳过无效文件: {FileId}", fileId);
                continue;
            }
            if (_accessPolicy != null)
            {
                await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Delete);
                await _accessPolicy.RequireSubtreeAsync(currentUser.Id, file, ResourcePermission.Delete);
            }
            else if (file.OwnerId != currentUser.Id)
            {
                _logger.LogWarning("跳过无权限文件: {FileId}", fileId);
                continue;
            }

            if (permanent || originallyDeleted.Contains(fileId))
            {
                // 永久删除
                await PermanentDeleteAsync(file);
            }
            else if (!file.IsDeleted)
            {
                // 父目录先被软删除时，其后代已由父项统一标记，不能再次移动物理路径。
                await MoveToRecycleBinAsync(file);
            }
        }

        // 更新存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("文件删除成功: Count={Count}, Permanent={Permanent}", 
            distinctIds.Count, permanent);
    }

    private async Task<List<string>> FilterTopLevelIdsAsync(
        IEnumerable<string> fileIds, IReadOnlyDictionary<string, FileItem> fileMap)
    {
        var selected = fileIds.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var id in selected)
        {
            if (!fileMap.TryGetValue(id, out var file))
            {
                result.Add(id);
                continue;
            }

            var parentId = file.ParentId;
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var hasSelectedAncestor = false;
            while (!string.IsNullOrEmpty(parentId) && visited.Add(parentId))
            {
                if (selected.Contains(parentId))
                {
                    hasSelectedAncestor = true;
                    break;
                }

                if (fileMap.TryGetValue(parentId, out var cachedParent))
                {
                    parentId = cachedParent.ParentId;
                }
                else
                {
                    // 中间节点未被选中时也要继续向上查，不能因预加载列表缺少它而漏掉祖先。
                    parentId = (await _fileRepository.GetByIdAsync(parentId))?.ParentId;
                }
            }

            if (!hasSelectedAncestor)
            {
                result.Add(id);
            }
        }
        return result;
    }

    /// <summary>
    /// 移动到回收站
    /// </summary>
    private async Task MoveToRecycleBinAsync(FileItem file)
    {
        // 移动物理文件到系统回收站
        await _storageProvider.MoveToRecycleBinAsync(file.PhysicalPath);

        // 标记为已删除
        file.IsDeleted = true;
        file.DeletedAt = DateTime.UtcNow;
        file.UpdatedAt = DateTime.UtcNow;

        await _fileRepository.UpdateAsync(file);

        // 如果是文件夹，标记所有子项
        if (file.IsDirectory)
        {
            var children = await _fileRepository.GetAllChildrenAsync(file.Id);
            foreach (var child in children)
            {
                child.IsDeleted = true;
                child.DeletedAt = DateTime.UtcNow;
                child.UpdatedAt = DateTime.UtcNow;
            }
            await _fileRepository.UpdateManyAsync(children);
        }

        _logger.LogInformation("文件已移动到回收站: FileId={FileId}", file.Id);
    }

    /// <summary>
    /// 永久删除
    /// </summary>
    private async Task PermanentDeleteAsync(FileItem file)
    {
        if (file.IsDeleted)
        {
            await EnsureNoDeletedAncestorAsync(file);
        }

        // 收集本次要删的全部 ID（自身 + 文件夹后代），先级联清子表再删文件行——
        // 顺序反了子表按 FileId 就找不到记录了
        var ids = new List<string> { file.Id };
        if (file.IsDirectory)
        {
            var children = await _fileRepository.GetAllChildrenAsync(file.Id);
            ids.AddRange(children.Select(c => c.Id));
        }

        // 归属守卫必须在级联清理之前：目录递归删除会连带删掉路径下的全部内容，
        // 若他人记录指向该路径之下要直接拒绝。此前先级联清子表再守卫，
        // 守卫触发时分享/相册/AI 关联已经被删且无法恢复。
        await EnsurePhysicalPathExclusiveAsync(file.OwnerId, file.PhysicalPath, includeDescendants: true);

        // 先删物理内容再清关联：删除失败时保留数据库记录，用户仍可重试或恢复。
        if (file.IsDeleted)
        {
            try
            {
                await _storageProvider.DeleteFromRecycleBinAsync(file.PhysicalPath);
            }
            catch (FileNotFoundException)
            {
                _logger.LogWarning("回收站中已无对应项目，继续清理数据库记录: {Path}", file.PhysicalPath);
            }
        }
        else if (File.Exists(file.PhysicalPath) || Directory.Exists(file.PhysicalPath))
        {
            await _storageProvider.DeleteAsync(file.PhysicalPath);
        }

        await _fileRepository.DeleteCascadeByFileIdsAsync(ids);

        // 删除数据库记录（自身 + 后代行）
        await _fileRepository.DeleteManyAsync(ids);

        _logger.LogInformation("文件已永久删除: FileId={FileId}, 含子项={Count}", file.Id, ids.Count);
    }

    private async Task EnsureNoDeletedAncestorAsync(FileItem file)
    {
        var parentId = file.ParentId;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (!string.IsNullOrEmpty(parentId) && visited.Add(parentId))
        {
            var parent = await _fileRepository.GetByIdAsync(parentId);
            if (parent == null)
            {
                break;
            }
            if (parent.IsDeleted)
            {
                throw new InvalidOperationException("该文件位于已删除目录内，请通过父目录统一恢复或删除");
            }
            parentId = parent.ParentId;
        }
    }

    /// <summary>
    /// 获取回收站文件列表
    /// </summary>
    public async Task<PagedResult<FileItemDto>> GetRecycledFilesAsync(int page = 1, int pageSize = 20)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        var (items, total) = await _fileRepository.GetRecycledFilesAsync(currentUser.Id, page, pageSize);
        var itemDtos = items.Select(item => FileItemDto.FromEntity(item, ThumbnailBaseUrl));
        var pagination = PaginationDto.Create(page, pageSize, total);

        return new PagedResult<FileItemDto>(itemDtos, pagination);
    }

    /// <summary>
    /// 从回收站恢复文件
    /// </summary>
    public async Task<FileItemDto> RestoreFromRecycleBinAsync(string fileId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("从回收站恢复: FileId={FileId}", fileId);

        var file = await _fileRepository.GetByIdAsync(fileId);
        if (file == null)
        {
            throw new FileNotFoundException("文件不存在");
        }
        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Write);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            throw new FileNotFoundException("文件不存在");
        }

        if (!file.IsDeleted)
        {
            throw new InvalidOperationException("文件不在回收站中");
        }

        // 同名冲突预检：删除后同名位置可能已被新上传占用，此时恢复会覆盖新文件内容，
        // 且 DB 唯一索引随后必然冲突（物理已覆盖、记录仍为已删除）。必须在动磁盘前拒绝。
        if (await _fileRepository.ExistsByNameInParentAsync(file.Name, file.ParentId, file.OwnerId, excludeId: file.Id))
        {
            throw new FileRestoreConflictException(file.Name);
        }

        // 从系统回收站恢复
        await _storageProvider.RestoreFromRecycleBinAsync(file.PhysicalPath);

        // 更新数据库记录
        file.IsDeleted = false;
        file.DeletedAt = null;
        file.UpdatedAt = DateTime.UtcNow;

        await _fileRepository.UpdateAsync(file);

        // 如果是文件夹，恢复所有子项
        if (file.IsDirectory)
        {
            var children = await _fileRepository.GetAllChildrenAsync(file.Id);
            foreach (var child in children)
            {
                child.IsDeleted = false;
                child.DeletedAt = null;
                child.UpdatedAt = DateTime.UtcNow;
            }
            await _fileRepository.UpdateManyAsync(children);
        }

        _logger.LogInformation("文件已从回收站恢复: FileId={FileId}", fileId);

        return FileItemDto.FromEntity(file, ThumbnailBaseUrl);
    }

    /// <summary>
    /// 清空回收站
    /// </summary>
    public async Task EmptyRecycleBinAsync()
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("清空回收站: UserId={UserId}", currentUser.Id);

        var (items, _) = await _fileRepository.GetRecycledFilesAsync(currentUser.Id, 1, int.MaxValue);
        
        foreach (var item in items)
        {
            await PermanentDeleteAsync(item);
        }

        // 更新存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("回收站已清空: UserId={UserId}", currentUser.Id);
    }

    /// <summary>
    /// 系统级保留期清理：永久删除超过保留期的回收站项。
    /// 配额口径保持“活跃文件”，删除即释放配额；这个任务解决的是磁盘侧只增不减
    /// （回收站的物理文件既不占配额也无上限增长）。单条失败只跳过并记录，
    /// 不影响其余条目，用户仍可手动清空。
    /// </summary>
    public async Task<int> CleanupExpiredRecycleBinAsync(CancellationToken ct = default)
    {
        var retentionDays = await _settingsService.GetSettingAsync(
            SystemSettingKeys.RecycleBinRetentionDays, 30);

        if (retentionDays <= 0)
        {
            _logger.LogDebug("回收站自动清理已关闭（retentionDays={Days}）", retentionDays);
            return 0;
        }

        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
        var expired = await _fileRepository.GetExpiredRecycledAsync(cutoff, 500, ct);

        var deleted = 0;

        foreach (var item in expired)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var ids = new List<string> { item.Id };
                if (item.IsDirectory)
                {
                    var children = await _fileRepository.GetAllChildrenAsync(item.Id);
                    ids.AddRange(children.Select(c => c.Id));
                }

                try
                {
                    await _storageProvider.DeleteFromRecycleBinAsync(item.PhysicalPath);
                }
                catch (FileNotFoundException)
                {
                    _logger.LogWarning("回收站中已无对应项目，继续清理数据库记录: {Path}", item.PhysicalPath);
                }

                await _fileRepository.DeleteCascadeByFileIdsAsync(ids, ct);
                await _fileRepository.DeleteManyAsync(ids);
                deleted++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "清理过期回收站项失败: {FileId}", item.Id);
            }
        }

        if (deleted > 0)
        {
            _logger.LogInformation("回收站保留期清理完成：删除 {Count} 项（保留 {Days} 天）", deleted, retentionDays);
        }

        return deleted;
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 获取当前用户或抛出异常
    /// </summary>
    private async Task<User> GetCurrentUserOrThrowAsync()
    {
        var userId = _currentUserService.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedAccessException("用户未登录");
        }

        var user = await _userRepository.GetByIdAsync(userId) ?? throw new UnauthorizedAccessException("用户不存在");
        return user;
    }

    /// <summary>
    /// 验证父文件夹
    /// </summary>
    private async Task ValidateParentFolderAsync(string? parentId, string userId)
    {
        if (parentId == null)
        {
            return; // 根目录
        }

        var parent = await _fileRepository.GetByIdAsync(parentId) ?? throw new FileNotFoundException("父文件夹不存在");
        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(userId, parent, ResourcePermission.Write);
        }
        else if (parent.OwnerId != userId)
        {
            throw new UnauthorizedAccessException("无权访问此文件夹");
        }

        if (!parent.IsDirectory)
        {
            throw new InvalidOperationException("目标不是文件夹");
        }

        if (parent.IsDeleted)
        {
            throw new InvalidOperationException("目标文件夹已被删除");
        }
    }

    /// <summary>
    /// 检查单文件大小上限（角色配额 SingleFileLimit；负数表示不限）。
    /// 此前该限制只在预检查端点执行，实际写入路径完全绕过。
    /// </summary>
    private async Task CheckSingleFileLimitAsync(string userId, long fileSize)
    {
        if (_quotaService == null)
        {
            return;
        }

        var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);
        if (!result.IsAllowed)
        {
            throw new QuotaExceededException(
                result.ErrorMessage ?? $"文件大小超过限制（上限 {result.MaxAllowedSize} 字节）");
        }
    }

    /// <summary>
    /// 检查存储配额
    /// </summary>
    private async Task CheckStorageQuotaAsync(User user, long additionalSize)
    {
        // 配额管理 API 修改的是 UserQuotas，实际写入必须通过 QuotaService 读取同一事实源，
        // 不能继续使用 Users.StorageQuota 的旧副本。
        if (_quotaService != null)
        {
            var result = await _quotaService.CheckStorageQuotaAsync(user.Id, additionalSize);
            if (!result.IsAllowed)
            {
                throw new QuotaExceededException(result.ErrorMessage ?? "存储空间不足");
            }
            return;
        }

        // 负数配额表示无限存储（管理员与自定义无限配额用户），与 QuotaService 语义保持一致
        if (user.StorageQuota < 0)
        {
            return;
        }

        var currentUsed = await _fileRepository.CalculateStorageUsedAsync(user.Id);
        if (currentUsed + additionalSize > user.StorageQuota)
        {
            throw new QuotaExceededException("存储空间不足");
        }
    }

    /// <summary>
    /// 生成唯一文件名
    /// </summary>
    private async Task<string> GenerateUniqueFileNameAsync(string fileName, string? parentId, string userId)
    {
        return await GetUniqueNameAsync(fileName, parentId, userId, false);
    }

    /// <summary>
    /// 获取唯一名称（支持文件和文件夹）
    /// </summary>
    private async Task<string> GetUniqueNameAsync(string name, string? parentId, string userId, bool isDirectory)
    {
        string baseName, extension;
        
        if (isDirectory)
        {
            // 文件夹没有扩展名
            baseName = name;
            extension = "";
        }
        else
        {
            baseName = Path.GetFileNameWithoutExtension(name);
            extension = Path.GetExtension(name);
        }
        
        var newName = name;
        var counter = 1;
        const int maxAttempts = 100;

        while (await _fileRepository.ExistsByNameInParentAsync(newName, parentId, userId))
        {
            if (counter >= maxAttempts)
            {
                // 达到最大尝试次数，使用时间戳确保唯一性
                var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
                var random = Guid.NewGuid().ToString("N")[..6];
                newName = isDirectory 
                    ? $"{baseName}_{timestamp}_{random}"
                    : $"{baseName}_{timestamp}_{random}{extension}";
                break;
            }
            newName = isDirectory 
                ? $"{baseName} ({counter})"
                : $"{baseName} ({counter}){extension}";
            counter++;
        }

        return newName;
    }

    /// <summary>
    /// 生成带时间戳的唯一文件名（用于并发冲突时）
    /// </summary>
    private static string GenerateTimestampedFileName(string fileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        var random = Guid.NewGuid().ToString("N")[..6]; // 添加随机后缀确保唯一性
        return $"{baseName}_{timestamp}_{random}{extension}";
    }

    /// <summary>
    /// 构建虚拟路径
    /// </summary>
    private async Task<string> BuildVirtualPathAsync(string fileName, string? parentId)
    {
        if (parentId == null)
        {
            return fileName;
        }

        var parent = await _fileRepository.GetByIdAsync(parentId);
        if (parent == null)
        {
            return fileName;
        }

        return $"{parent.Path}/{fileName}";
    }

    /// <summary>
    /// 获取用户物理根（配置根 / users / {userId}）
    /// </summary>
    private async Task<string> GetUserRootDirectoryAsync(string userId)
    {
        var rootDirConfig = await _settingsService.GetRootDirectoryAsync();
        return PathHelper.ResolveUserRoot(rootDirConfig.Path, userId);
    }

    /// <summary>
    /// 将虚拟路径转换为物理路径（用户物理根，含遍历检查）
    /// </summary>
    private async Task<string> ToPhysicalPathAsync(string virtualPath, string userId)
    {
        var userRoot = await GetUserRootDirectoryAsync(userId);
        return PathHelper.CombineUnderUserRoot(userRoot, virtualPath);
    }

    /// <summary>
    /// 更新子项路径（子项与父项同属 owner，物理路径统一按 owner 的用户根重算）
    /// </summary>
    private async Task UpdateChildrenPathsAsync(string folderId, string oldPath, string newPath, string ownerId)
    {
        var children = await _fileRepository.GetAllChildrenAsync(folderId);
        var userRoot = await GetUserRootDirectoryAsync(ownerId);
        
        foreach (var child in children)
        {
            // 只替换路径前缀；全局 Replace 会把 docs/docs/a.txt 错改成 archive/archive/a.txt。
            var prefix = oldPath + "/";
            if (!child.Path.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"子项路径不属于父目录: {child.Path}");
            }
            child.Path = newPath + child.Path[oldPath.Length..];
            
            // 更新物理路径（owner 的用户根）
            child.PhysicalPath = PathHelper.CombineUnderUserRoot(userRoot, child.Path);
            child.UpdatedAt = DateTime.UtcNow;
        }

        await _fileRepository.UpdateManyAsync(children);
    }

    /// <summary>
    /// 计算项目大小（包括子项）
    /// </summary>
    private async Task<long> CalculateItemSizeAsync(FileItem item)
    {
        if (!item.IsDirectory)
        {
            return item.Size;
        }

        var children = await _fileRepository.GetAllChildrenAsync(item.Id);
        return children.Sum(c => c.Size);
    }

    /// <summary>
    /// 跨用户物理路径碰撞防护。
    ///
    /// 存储根为全局共享目录，而 DB 唯一性检查按 OwnerId 进行，于是用户 B 可以
    /// 用与 A 相同的虚拟路径指向 A 的物理文件：上传直接覆盖 A 的内容，
    /// 删除（目录为递归删除）会连带删掉 A 整棵目录。
    /// 这里在写入/删除前确认该物理路径及其子路径没有其他所有者的记录。
    /// </summary>
    private static void EnsurePhysicalTargetAvailable(string sourcePath, string targetPath)
    {
        if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (File.Exists(targetPath) || Directory.Exists(targetPath))
        {
            throw new InvalidOperationException("目标物理路径已存在，拒绝覆盖");
        }
    }

    private async Task EnsurePhysicalPathExclusiveAsync(
        string userId, string physicalPath, bool includeDescendants, CancellationToken ct = default)
    {
        if (await _fileRepository.ExistsForeignPhysicalPathAsync(userId, physicalPath, ct))
        {
            throw new InvalidOperationException("目标路径已被其他用户占用");
        }

        if (includeDescendants
            && await _fileRepository.ExistsForeignUnderPhysicalPathAsync(userId, physicalPath, ct))
        {
            throw new InvalidOperationException("目标路径下存在其他用户的文件");
        }
    }

    /// <summary>
    /// 更新用户存储使用量
    /// </summary>
    private async Task UpdateStorageUsedAsync(string userId)
    {
        var used = await _fileRepository.CalculateStorageUsedAsync(userId);
        var user = await _userRepository.GetByIdAsync(userId);
        if (user != null)
        {
            user.StorageUsed = used;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);
        }

        // UserQuotas 是配额检查的事实源；文件变更后必须同步重算并失效缓存。
        if (_quotaService != null)
        {
            await _quotaService.RecalculateStorageUsedAsync(userId);
        }
    }

    #endregion

    private static object SortValue(FileItem file, string sortBy) => sortBy.ToLowerInvariant() switch
    {
        "size" => file.Size,
        "createdat" => file.CreatedAt,
        "updatedat" => file.UpdatedAt,
        _ => file.Name
    };

    #region 文件预览

    /// <summary>
    /// 支持预览的 MIME 类型
    /// </summary>
    private static readonly HashSet<string> PreviewableMimeTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        // 图片
        "image/jpeg", "image/png", "image/gif", "image/webp", "image/svg+xml", "image/bmp",
        // 视频
        "video/mp4", "video/webm", "video/ogg", "video/quicktime",
        // 音频
        "audio/mpeg", "audio/ogg", "audio/wav", "audio/webm",
        // 文档
        "application/pdf",
        // 文本
        "text/plain", "text/html", "text/css", "text/javascript", "text/markdown",
        "application/json", "application/xml", "text/xml"
    ];

    /// <summary>
    /// 支持缩略图的 MIME 类型
    /// </summary>
    private static readonly HashSet<string> ThumbnailableMimeTypes =
    [
with(StringComparer.OrdinalIgnoreCase),         "image/jpeg", "image/png", "image/gif", "image/webp", "image/bmp"
    ];

    /// <summary>
    /// 获取文件预览流
    /// </summary>
    public async Task<FilePreviewResult> GetPreviewAsync(string fileId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("获取文件预览: FileId={FileId}, UserId={UserId}", fileId, currentUser.Id);

        var file = await _fileRepository.GetByIdAsync(fileId);
        if (file == null)
        {
            _logger.LogWarning("文件预览失败: 文件记录不存在, FileId={FileId}", fileId);
            throw new FileNotFoundException("文件不存在");
        }

        _logger.LogDebug("文件预览: 找到文件记录, Name={Name}, PhysicalPath={PhysicalPath}", 
            file.Name, file.PhysicalPath);

        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Read);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权访问此文件");
        }

        // 不能预览文件夹
        if (file.IsDirectory)
        {
            throw new InvalidOperationException("不能预览文件夹");
        }

        // 检查文件是否在回收站
        if (file.IsDeleted)
        {
            throw new InvalidOperationException("文件已被删除");
        }

        // 检查物理文件是否存在
        if (!File.Exists(file.PhysicalPath))
        {
            _logger.LogWarning("文件预览失败: 物理文件不存在, FileId={FileId}, PhysicalPath={PhysicalPath}", 
                fileId, file.PhysicalPath);
            throw new FileNotFoundException($"物理文件不存在: {file.PhysicalPath}");
        }

        // 检查文件是否支持预览
        var mimeType = file.MimeType ?? "application/octet-stream";
        if (!IsPreviewable(mimeType))
        {
            throw new InvalidOperationException($"不支持预览此类型的文件: {mimeType}");
        }

        // 读取文件流
        var stream = await _storageProvider.ReadAsync(file.PhysicalPath);

        _logger.LogInformation("文件预览开始: FileId={FileId}, FileName={FileName}, MimeType={MimeType}", 
            fileId, file.Name, mimeType);

        return new FilePreviewResult(stream, file.Name, mimeType, file.Size, SupportsRangeRequests: true);
    }

    /// <summary>
    /// 获取文件缩略图
    /// </summary>
    public async Task<ThumbnailResult> GetThumbnailAsync(string fileId, int width = 200, int height = 200, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("获取文件缩略图: FileId={FileId}, Width={Width}, Height={Height}, UserId={UserId}", 
            fileId, width, height, currentUser.Id);

        var file = await _fileRepository.GetByIdAsync(fileId);
        if (file == null)
        {
            _logger.LogWarning("缩略图请求失败 - 文件不存在: FileId={FileId}", fileId);
            throw new FileNotFoundException("文件不存在");
        }
        
        _logger.LogDebug("找到文件: FileId={FileId}, OwnerId={OwnerId}, PhysicalPath={PhysicalPath}", 
            file.Id, file.OwnerId, file.PhysicalPath);

        if (_accessPolicy != null)
        {
            await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Read);
        }
        else if (file.OwnerId != currentUser.Id)
        {
            _logger.LogWarning("缩略图请求失败 - 权限不足: FileId={FileId}, FileOwnerId={FileOwnerId}, CurrentUserId={CurrentUserId}",
                fileId, file.OwnerId, currentUser.Id);
            throw new UnauthorizedAccessException("无权访问此文件");
        }

        // 不能获取文件夹的缩略图
        if (file.IsDirectory)
        {
            throw new InvalidOperationException("文件夹没有缩略图");
        }

        // 检查文件是否在回收站
        if (file.IsDeleted)
        {
            throw new InvalidOperationException("文件已被删除");
        }

        // 检查文件是否支持缩略图
        var mimeType = file.MimeType ?? "application/octet-stream";
        var isVideo = IsVideoMime(mimeType);
        if (!IsThumbnailable(mimeType) && !isVideo)
        {
            throw new InvalidOperationException($"不支持生成此类型文件的缩略图: {mimeType}");
        }

        // 尺寸档位归一化：任意 width/height 都会生成独立缓存文件，
        // 50..800 自由组合最多可打出数十万份变体；收敛到固定档位既保住清晰度，
        // 又把单文件缓存上限压到固定数量级。
        (width, height) = NormalizeThumbnailDimensions(width, height);

        // 检查是否已有缓存的缩略图
        var thumbnailPath = GetThumbnailCachePath(file.Id, width, height);

        // 视频缩略图走独立缓存策略：有 ffmpeg 时生成真实首帧并缓存标准路径；
        // 缺 ffmpeg（或抽帧失败）时只缓存到独立的 .placeholder.jpg，避免占位图
        // 在安装 ffmpeg 后继续命中，导致真实封面永远不生成。
        if (isVideo)
        {
            return await GetVideoThumbnailAsync(file, width, height, thumbnailPath, ct);
        }

        var gate = ThumbnailGates.GetOrAdd(thumbnailPath, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            // 同一张图被网格里多张卡片并发请求时，只让第一个请求解码，
            // 其余请求等锁后直接命中刚写入的缓存，避免重复解码大图。
            if (File.Exists(thumbnailPath))
            {
                var cachedStream = new FileStream(thumbnailPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var cachedSize = new FileInfo(thumbnailPath).Length;
                return new ThumbnailResult(cachedStream, "image/jpeg", cachedSize);
            }

            // 生成缩略图（缓存未命中才会走到这里，解码大图可能耗时数百毫秒）
            var (thumbnailStream, isFallback) = await GenerateThumbnailAsync(file.PhysicalPath, width, height, ct);

            // 兜底分支返回的是未经解码的原图字节：此时若仍声明 image/jpeg，
            // 响应又带着 X-Content-Type-Options: nosniff，浏览器会拒绝渲染
            // （实测：不可解码的 PNG 被标为 image/jpeg，body 却是 PNG 签名）。
            var contentType = isFallback
                ? (file.MimeType ?? "application/octet-stream")
                : "image/jpeg";

            // 兜底结果不写缓存：缓存文件固定按 .jpg 命名、命中分支固定声明 image/jpeg，
            // 把原图字节写进去会让「缓存命中」这条旁路重现同一个 MIME 错标问题。
            if (!isFallback)
            {
                await CacheThumbnailAsync(thumbnailPath, thumbnailStream, ct);
            }

            thumbnailStream.Position = 0;

            _logger.LogInformation("缩略图生成完成: FileId={FileId}, Size={Width}x{Height}, Fallback={Fallback}",
                fileId, width, height, isFallback);

            return new ThumbnailResult(thumbnailStream, contentType, thumbnailStream.Length);
        }
        finally
        {
            gate.Release();
            // 无等待者时回收锁对象；极少数与释放竞态的情况只会多生成一次，不影响正确性
            if (gate.CurrentCount == 1)
            {
                ThumbnailGates.TryRemove(new KeyValuePair<string, SemaphoreSlim>(thumbnailPath, gate));
            }
        }
    }

    /// <summary>
    /// 检查文件是否支持预览
    /// </summary>
    private static bool IsPreviewable(string mimeType)
    {
        return PreviewableMimeTypes.Contains(mimeType);
    }

    /// <summary>
    /// 检查文件是否支持缩略图
    /// </summary>
    private static bool IsThumbnailable(string mimeType)
    {
        return ThumbnailableMimeTypes.Contains(mimeType);
    }

    /// <summary>
    /// 视频 MIME：没有 ffmpeg 时生成占位封面（而不是让视频卡片缩略图接口 500）
    /// </summary>
    private static readonly HashSet<string> VideoMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "video/mp4", "video/webm", "video/ogg", "video/quicktime",
        "video/x-msvideo", "video/x-matroska", "video/x-ms-wmv"
    };

    private static bool IsVideoMime(string mimeType) => VideoMimeTypes.Contains(mimeType);

    /// <summary>
    /// 视频封面：有 ffmpeg 时优先抽帧（第 1 秒，失败再试第 0 秒）并缓存到标准路径；
    /// 无 ffmpeg 或抽帧失败时生成占位封面，单独缓存到 .placeholder.jpg（安装后自动失效）。
    /// </summary>
    private async Task<ThumbnailResult> GetVideoThumbnailAsync(
        FileItem file, int width, int height, string posterCachePath, CancellationToken ct)
    {
        var ffmpegPath = FfmpegLocator.ResolveExecutablePath();
        if (ffmpegPath != null)
        {
            var poster = await TryGetOrGeneratePosterAsync(file, width, height, posterCachePath, ffmpegPath, ct);
            if (poster != null)
            {
                return poster;
            }
        }

        var placeholderPath = GetVideoPlaceholderCachePath(file.Id, width, height);
        var gate = ThumbnailGates.GetOrAdd(placeholderPath, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (File.Exists(placeholderPath))
            {
                var cachedStream = new FileStream(placeholderPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var cachedSize = new FileInfo(placeholderPath).Length;
                return new ThumbnailResult(cachedStream, "image/jpeg", cachedSize, IsPlaceholder: true);
            }

            var placeholder = await GenerateVideoPlaceholderAsync(width, height, ct);
            await CacheThumbnailAsync(placeholderPath, placeholder, ct);
            placeholder.Position = 0;

            _logger.LogInformation("视频占位封面生成完成: FileId={FileId}, Size={Width}x{Height}",
                file.Id, width, height);

            return new ThumbnailResult(placeholder, "image/jpeg", placeholder.Length, IsPlaceholder: true);
        }
        finally
        {
            gate.Release();
            if (gate.CurrentCount == 1)
            {
                ThumbnailGates.TryRemove(new KeyValuePair<string, SemaphoreSlim>(placeholderPath, gate));
            }
        }
    }

    private async Task<ThumbnailResult?> TryGetOrGeneratePosterAsync(
        FileItem file, int width, int height, string posterCachePath, string ffmpegPath, CancellationToken ct)
    {
        var gate = ThumbnailGates.GetOrAdd(posterCachePath, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (File.Exists(posterCachePath))
            {
                var cachedStream = new FileStream(posterCachePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var cachedSize = new FileInfo(posterCachePath).Length;
                return new ThumbnailResult(cachedStream, "image/jpeg", cachedSize);
            }

            MemoryStream? poster = null;
            foreach (var seek in new[] { "1", "0" })
            {
                poster = await TryExtractVideoFrameAsync(ffmpegPath, file.PhysicalPath, width, seek, ct);
                if (poster != null)
                {
                    break;
                }
            }
            if (poster == null)
            {
                return null;
            }

            await CacheThumbnailAsync(posterCachePath, poster, ct);
            poster.Position = 0;

            _logger.LogInformation("视频封面生成完成: FileId={FileId}, Size={Width}x{Height}",
                file.Id, width, height);

            return new ThumbnailResult(poster, "image/jpeg", poster.Length);
        }
        finally
        {
            gate.Release();
            if (gate.CurrentCount == 1)
            {
                ThumbnailGates.TryRemove(new KeyValuePair<string, SemaphoreSlim>(posterCachePath, gate));
            }
        }
    }

    private static string GetVideoPlaceholderCachePath(string fileId, int width, int height)
    {
        var cacheDir = PathHelper.ThumbnailCacheDirectory;
        Directory.CreateDirectory(cacheDir);
        return Path.Combine(cacheDir, $"{fileId}_{width}x{height}.placeholder.jpg");
    }

    private async Task<MemoryStream?> TryExtractVideoFrameAsync(
        string ffmpegPath, string sourcePath, int width, string seek, CancellationToken ct)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"nexus-poster-{Guid.NewGuid():N}.jpg");
        try
        {
            var startInfo = new ProcessStartInfo(ffmpegPath)
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            // ArgumentList 逐参数传递，避免路径/参数拼接注入
            startInfo.ArgumentList.Add("-y");
            startInfo.ArgumentList.Add("-loglevel");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-ss");
            startInfo.ArgumentList.Add(seek);
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add(sourcePath);
            startInfo.ArgumentList.Add("-frames:v");
            startInfo.ArgumentList.Add("1");
            startInfo.ArgumentList.Add("-vf");
            startInfo.ArgumentList.Add($"scale={width}:-2");
            startInfo.ArgumentList.Add("-q:v");
            startInfo.ArgumentList.Add("5");
            startInfo.ArgumentList.Add(tempFile);

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return null;
            }

            // 并发读走 stderr 防止管道写满阻塞子进程
            var stderrTask = process.StandardError.ReadToEndAsync(ct);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* 进程可能已退出 */ }
                if (ct.IsCancellationRequested) throw;
                return null;
            }

            await stderrTask;
            if (process.ExitCode != 0 || !File.Exists(tempFile) || new FileInfo(tempFile).Length == 0)
            {
                return null;
            }

            var bytes = await File.ReadAllBytesAsync(tempFile, ct);
            return new MemoryStream(bytes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "使用 ffmpeg 提取视频封面失败: {SourcePath}", sourcePath);
            return null;
        }
        finally
        {
            try
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
            catch
            {
                // 临时文件清理失败忽略
            }
        }
    }

    private static async Task<MemoryStream> GenerateVideoPlaceholderAsync(int width, int height, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var image = new Image<Rgba32>(width, height);

        // 深色渐变底 + 中央播放三角
        var playSize = Math.Max(8, Math.Min(width, height) / 4);
        var centerX = width / 2;
        var centerY = height / 2;
        var left = centerX - playSize / 2;

        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var dy = Math.Abs(y - centerY);
                var triangleLimit = dy <= playSize ? left + (playSize - dy) : -1;
                for (var x = 0; x < row.Length; x++)
                {
                    if (x >= left && x <= triangleLimit)
                    {
                        row[x] = new Rgba32(226, 232, 240, 255);
                    }
                    else
                    {
                        var t = (x + y) / (double)Math.Max(1, accessor.Width + accessor.Height);
                        row[x] = new Rgba32((byte)(17 + 17 * t), (byte)(24 + 22 * t), (byte)(39 + 26 * t), 255);
                    }
                }
            }
        });

        var output = new MemoryStream();
        await image.SaveAsync(output, new JpegEncoder { Quality = 82 }, ct);
        output.Position = 0;
        return output;
    }

    /// <summary>
    /// 缩略图支持的标准尺寸档位（像素）。请求尺寸按最近档位归一化，
    /// 缓存键从 751×751 自由组合收敛到 13×13 固定集合。
    /// </summary>
    private static readonly int[] ThumbnailDimensionBuckets = [50, 64, 80, 100, 128, 160, 200, 256, 320, 400, 480, 640, 800];

    /// <summary>
    /// 缩略图缓存并发闸门：同一缓存键同时只允许一个请求生成。
    /// </summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ThumbnailGates = new();

    /// <summary>
    /// 把任意请求尺寸归一化为最近的标准档位（保持 50..800 边界钳制）。
    /// </summary>
    private static (int Width, int Height) NormalizeThumbnailDimensions(int width, int height)
    {
        static int Snap(int value)
        {
            var clamped = Math.Clamp(value, 50, 800);
            var best = ThumbnailDimensionBuckets[0];
            var bestDistance = Math.Abs(clamped - best);
            foreach (var bucket in ThumbnailDimensionBuckets)
            {
                var distance = Math.Abs(clamped - bucket);
                if (distance < bestDistance)
                {
                    best = bucket;
                    bestDistance = distance;
                }
            }
            return best;
        }

        return (Snap(width), Snap(height));
    }

    /// <summary>
    /// 获取缩略图缓存路径
    /// </summary>
    private static string GetThumbnailCachePath(string fileId, int width, int height)
    {
        var cacheDir = PathHelper.ThumbnailCacheDirectory;
        Directory.CreateDirectory(cacheDir);
        return Path.Combine(cacheDir, $"{fileId}_{width}x{height}.jpg");
    }

    /// <summary>
    /// 生成缩略图（使用 ImageSharp）
    /// </summary>
    /// <returns>
    /// 缩略图流与「是否走了兜底」。兜底返回的是原图字节，
    /// 调用方需要据此改用文件真实 MIME，而不是一律声明 image/jpeg。
    /// </returns>
    private async Task<(MemoryStream Stream, bool IsFallback)> GenerateThumbnailAsync(
        string sourcePath, int width, int height, CancellationToken ct)
    {
        // 取消检查放在 try 之外：下面的兜底分支会「失败就返回整张原图」，
        // 一旦把取消也当成失败，客户端断开反而会触发读入整张原图的更重操作。
        ct.ThrowIfCancellationRequested();

        var outputStream = new MemoryStream();

        try
        {
            // 使用 ImageSharp 生成缩略图（解码与编码都接受取消令牌）
            using var image = await SixLabors.ImageSharp.Image.LoadAsync(sourcePath, ct);
            
            // 计算缩放比例，保持宽高比
            var ratioX = (double)width / image.Width;
            var ratioY = (double)height / image.Height;
            var ratio = Math.Min(ratioX, ratioY);

            var newWidth = (int)(image.Width * ratio);
            var newHeight = (int)(image.Height * ratio);

            // 调整图片大小
            image.Mutate(x => x.Resize(newWidth, newHeight));

            // 保存为 JPEG 格式
            var encoder = new JpegEncoder
            {
                Quality = 85
            };
            await image.SaveAsync(outputStream, encoder, ct);
            outputStream.Position = 0;
        }
        catch (OperationCanceledException)
        {
            // 取消不是「解码失败」，不能走返回原图的后备方案
            outputStream.Dispose();
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "使用 ImageSharp 生成缩略图失败，返回原始图片");

            // 后备方案：直接返回原始图片流（调用方按原图 MIME 响应）
            outputStream.Dispose();
            outputStream = new MemoryStream();

            await using var fallbackStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await fallbackStream.CopyToAsync(outputStream, ct);
            outputStream.Position = 0;
            return (outputStream, true);
        }

        return (outputStream, false);
    }

    /// <summary>
    /// 缓存缩略图
    /// </summary>
    private static async Task CacheThumbnailAsync(string cachePath, Stream thumbnailStream, CancellationToken ct = default)
    {
        var tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var directory = Path.GetDirectoryName(cachePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // 先写同目录临时文件再原子重命名：并发读者永远看不到半截缩略图
            await using (var fileStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                thumbnailStream.Position = 0;
                await thumbnailStream.CopyToAsync(fileStream, ct);
            }
            File.Move(tempPath, cachePath, overwrite: true);
        }
        catch (OperationCanceledException)
        {
            // 取消直接上抛；缓存写入本身失败仍不影响主流程
            TryDeleteTempFile(tempPath);
            throw;
        }
        catch (Exception)
        {
            // 缓存失败不影响主流程
            TryDeleteTempFile(tempPath);
        }
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 清理失败忽略
        }
    }

    #endregion

    #region 批量操作

    /// <summary>
    /// 批量下载文件（打包为 ZIP）
    /// </summary>
    public async Task<BatchDownloadResult> BatchDownloadAsync(List<string> fileIds)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("批量下载文件: FileIds={FileIds}, UserId={UserId}", 
            string.Join(",", fileIds), currentUser.Id);

        if (fileIds == null || fileIds.Count == 0)
        {
            throw new ArgumentException("请选择要下载的文件");
        }

        // 只选了一个文件且不是文件夹：直接返回原文件，保留原始文件名与扩展名。
        // 打包成 ZIP 会让用户下载到 nexus-download-<时间戳>.zip，
        // 与文件列表里显示的文件名不一致，也丢掉了源文件的扩展名。
        var selected = await _fileRepository.GetByIdsAsync(fileIds);
        var owned = new List<FileItem>();
        foreach (var file in selected.Where(f => !f.IsDeleted))
        {
            if (_accessPolicy != null)
            {
                if (await _accessPolicy.CanReadAsync(currentUser.Id, file))
                {
                    owned.Add(file);
                }
            }
            else if (file.OwnerId == currentUser.Id)
            {
                owned.Add(file);
            }
        }

        if (owned.Count == 1 && !owned[0].IsDirectory)
        {
            var single = owned[0];
            var singleStream = await _storageProvider.ReadAsync(single.PhysicalPath);

            _logger.LogInformation("批量下载（单文件）直接返回: FileName={FileName}", single.Name);

            return new BatchDownloadResult(
                singleStream,
                single.Name,
                single.MimeType ?? "application/octet-stream",
                single.Size);
        }

        // 创建内存流用于 ZIP 文件
        var zipStream = new MemoryStream();
        
        using (var archive = new System.IO.Compression.ZipArchive(zipStream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var processedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            
            var allFiles = selected;
            var fileMap = allFiles.ToDictionary(f => f.Id);

            foreach (var fileId in fileIds)
            {
                try
                {
                    if (!fileMap.TryGetValue(fileId, out var file))
                    {
                        _logger.LogWarning("跳过无效文件: {FileId}", fileId);
                        continue;
                    }
                    if (_accessPolicy != null)
                    {
                        await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Read);
                    }
                    else if (file.OwnerId != currentUser.Id)
                    {
                        _logger.LogWarning("跳过无权限文件: {FileId}", fileId);
                        continue;
                    }

                    if (file.IsDeleted)
                    {
                        _logger.LogWarning("跳过已删除的文件: {FileId}", fileId);
                        continue;
                    }

                    if (file.IsDirectory)
                    {
                        // 递归添加文件夹内容
                        await AddFolderToZipAsync(archive, file, file.Name, processedPaths, currentUser.Id);
                    }
                    else
                    {
                        // 添加单个文件
                        await AddFileToZipAsync(archive, file, file.Name, processedPaths);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "添加文件到 ZIP 失败: {FileId}", fileId);
                }
            }
        }

        zipStream.Position = 0;

        // ZIP 外壳名：单文件夹用文件夹名；多项目用「首个项目名 + 等N项」，
        // 比 nexus-download-<时间戳>.zip 更容易认出这批文件是什么。
        var zipFileName = owned.Count == 1
            ? $"{PathHelper.SanitizeFileName(owned[0].Name)}.zip"
            : $"{PathHelper.SanitizeFileName(owned[0].Name)} 等{owned.Count}项.zip";

        _logger.LogInformation("批量下载 ZIP 创建成功: FileName={FileName}, Size={Size}", 
            zipFileName, zipStream.Length);

        return new BatchDownloadResult(zipStream, zipFileName, "application/zip", zipStream.Length);
    }

    /// <summary>
    /// 将文件夹递归添加到 ZIP
    /// </summary>
    private async Task AddFolderToZipAsync(
        System.IO.Compression.ZipArchive archive, 
        FileItem folder, 
        string basePath,
        HashSet<string> processedPaths,
        string userId)
    {
        // 获取文件夹下的所有子项
        var children = await _fileRepository.GetChildrenAsync(folder.Id, folder.OwnerId);
        
        foreach (var child in children)
        {
            if (child.IsDeleted) continue;
            
            var entryPath = $"{basePath}/{child.Name}";
            
            if (child.IsDirectory)
            {
                // 递归处理子文件夹
                await AddFolderToZipAsync(archive, child, entryPath, processedPaths, userId);
            }
            else
            {
                // 添加文件
                await AddFileToZipAsync(archive, child, entryPath, processedPaths);
            }
        }
    }

    /// <summary>
    /// 将单个文件添加到 ZIP
    /// </summary>
    private async Task AddFileToZipAsync(
        System.IO.Compression.ZipArchive archive, 
        FileItem file, 
        string entryPath,
        HashSet<string> processedPaths)
    {
        // 避免重复添加
        if (processedPaths.Contains(entryPath))
        {
            return;
        }
        processedPaths.Add(entryPath);

        // 检查物理文件是否存在
        if (!File.Exists(file.PhysicalPath))
        {
            _logger.LogWarning("物理文件不存在: {PhysicalPath}", file.PhysicalPath);
            return;
        }

        // 创建 ZIP 条目
        var entry = archive.CreateEntry(entryPath, System.IO.Compression.CompressionLevel.Optimal);
        
        await using var entryStream = entry.Open();
        await using var fileStream = new FileStream(file.PhysicalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        await fileStream.CopyToAsync(entryStream);
    }

    /// <summary>
    /// 批量删除文件/文件夹
    /// </summary>
    public async Task<BatchOperationResult> BatchDeleteAsync(List<string> fileIds, bool permanent = false)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("批量删除文件: FileIds={FileIds}, Permanent={Permanent}, UserId={UserId}", 
            string.Join(",", fileIds), permanent, currentUser.Id);

        if (fileIds == null || fileIds.Count == 0)
        {
            throw new ArgumentException("请选择要删除的文件");
        }

        // 批量预加载所有文件（消除 N+1），只处理最上层并固定原始删除状态。
        var allFiles = await _fileRepository.GetByIdsAsync(fileIds.Distinct(StringComparer.Ordinal).ToList());
        var fileMap = allFiles.ToDictionary(f => f.Id);
        var distinctIds = await FilterTopLevelIdsAsync(fileIds, fileMap);
        var originallyDeleted = allFiles.Where(f => f.IsDeleted).Select(f => f.Id).ToHashSet(StringComparer.Ordinal);

        var successCount = 0;
        var errors = new List<BatchOperationError>();

        foreach (var fileId in distinctIds)
        {
            try
            {
                if (!fileMap.TryGetValue(fileId, out var file))
                {
                    errors.Add(new BatchOperationError(fileId, null, "FILE_NOT_FOUND", "文件不存在"));
                    continue;
                }

                if (_accessPolicy != null)
                {
                    await _accessPolicy.RequireAsync(currentUser.Id, file, ResourcePermission.Delete);
                    await _accessPolicy.RequireSubtreeAsync(currentUser.Id, file, ResourcePermission.Delete);
                }
                else if (file.OwnerId != currentUser.Id)
                {
                    errors.Add(new BatchOperationError(fileId, file.Name, "ACCESS_DENIED", "无权操作此文件"));
                    continue;
                }

                if (permanent || originallyDeleted.Contains(fileId))
                {
                    // 永久删除
                    await PermanentDeleteAsync(file);
                }
                else if (!file.IsDeleted)
                {
                    // 父目录先被软删除时，其后代已由父项统一标记，不能再次移动物理路径。
                    await MoveToRecycleBinAsync(file);
                }

                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "删除文件失败: {FileId}", fileId);
                fileMap.TryGetValue(fileId, out var failedFile);
                errors.Add(new BatchOperationError(fileId, failedFile?.Name, "DELETE_FAILED", ex.Message));
            }
        }

        // 更新存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        var message = permanent ? "批量永久删除完成" : "批量删除完成（已移动到回收站）";
        _logger.LogInformation("{Message}: Success={Success}, Failed={Failed}", 
            message, successCount, errors.Count);

        return new BatchOperationResult(successCount, errors.Count, errors);
    }

    /// <summary>
    /// 批量移动文件/文件夹
    /// </summary>
    public async Task<BatchOperationResult> BatchMoveAsync(List<string> fileIds, string? targetFolderId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("批量移动文件: FileIds={FileIds}, TargetFolderId={TargetFolderId}, UserId={UserId}", 
            string.Join(",", fileIds), targetFolderId, currentUser.Id);

        if (fileIds == null || fileIds.Count == 0)
        {
            throw new ArgumentException("请选择要移动的文件");
        }

        // 验证目标文件夹
        await ValidateParentFolderAsync(targetFolderId, currentUser.Id);

        // 获取目标文件夹路径
        var targetPath = "";
        if (targetFolderId != null)
        {
            var targetFolder = await _fileRepository.GetByIdAsync(targetFolderId);
            if (targetFolder == null || !targetFolder.IsDirectory)
            {
                throw new InvalidOperationException("目标文件夹不存在");
            }
            targetPath = targetFolder.Path;
        }

        // 批量预加载所有文件（消除 N+1）
        var allFiles = await _fileRepository.GetByIdsAsync(fileIds);
        var fileMap = allFiles.ToDictionary(f => f.Id);

        var successCount = 0;
        var errors = new List<BatchOperationError>();

        foreach (var fileId in fileIds)
        {
            try
            {
                if (!fileMap.TryGetValue(fileId, out var item))
                {
                    errors.Add(new BatchOperationError(fileId, null, "FILE_NOT_FOUND", "文件不存在"));
                    continue;
                }

                if (_accessPolicy != null)
                {
                    await _accessPolicy.RequireAsync(currentUser.Id, item, ResourcePermission.Write | ResourcePermission.Delete);
                    await _accessPolicy.RequireSubtreeAsync(currentUser.Id, item, ResourcePermission.Write | ResourcePermission.Delete);
                }
                else if (item.OwnerId != currentUser.Id)
                {
                    errors.Add(new BatchOperationError(fileId, item.Name, "ACCESS_DENIED", "无权操作此文件"));
                    continue;
                }

                if (item.IsDeleted)
                {
                    errors.Add(new BatchOperationError(fileId, item.Name, "FILE_DELETED", "文件已被删除"));
                    continue;
                }

                // 不能移动到自身或其子目录
                if (item.IsDirectory && targetFolderId != null)
                {
                    var targetAncestors = await _fileRepository.GetBreadcrumbsAsync(targetFolderId, item.OwnerId);
                    if (targetAncestors.Any(a => a.Id == fileId))
                    {
                        errors.Add(new BatchOperationError(fileId, item.Name, "INVALID_TARGET", "不能将文件夹移动到其子目录中"));
                        continue;
                    }
                }

                // 检查目标位置是否已存在同名文件
                if (await _fileRepository.ExistsByNameInParentAsync(item.Name, targetFolderId, currentUser.Id))
                {
                    errors.Add(new BatchOperationError(fileId, item.Name, "NAME_EXISTS", $"目标位置已存在 '{item.Name}'"));
                    continue;
                }

                // 构建新路径
                var newVirtualPath = string.IsNullOrEmpty(targetPath) 
                    ? item.Name 
                    : $"{targetPath}/{item.Name}";
                var newPhysicalPath = await ToPhysicalPathAsync(newVirtualPath, currentUser.Id);

                // 目标路径归属校验（与普通移动同一规则）
                await EnsurePhysicalPathExclusiveAsync(currentUser.Id, newPhysicalPath, includeDescendants: item.IsDirectory);

                // 移动物理文件
                await _storageProvider.MoveAsync(item.PhysicalPath, newPhysicalPath);

                // 更新数据库
                var oldPath = item.Path;
                item.ParentId = targetFolderId;
                item.Path = newVirtualPath;
                item.PhysicalPath = newPhysicalPath;
                item.UpdatedAt = DateTime.UtcNow;

                await _fileRepository.UpdateAsync(item);

                // 如果是文件夹，更新子项路径
                if (item.IsDirectory)
                {
                    await UpdateChildrenPathsAsync(item.Id, oldPath, newVirtualPath, currentUser.Id);
                }

                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "移动文件失败: {FileId}", fileId);
                fileMap.TryGetValue(fileId, out var failedFile);
                errors.Add(new BatchOperationError(fileId, failedFile?.Name, "MOVE_FAILED", ex.Message));
            }
        }

        _logger.LogInformation("批量移动完成: Success={Success}, Failed={Failed}", 
            successCount, errors.Count);

        return new BatchOperationResult(successCount, errors.Count, errors);
    }

    /// <summary>
    /// 批量复制文件/文件夹
    /// </summary>
    public async Task<BatchOperationResult> BatchCopyAsync(List<string> fileIds, string? targetFolderId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("批量复制文件: FileIds={FileIds}, TargetFolderId={TargetFolderId}, UserId={UserId}", 
            string.Join(",", fileIds), targetFolderId, currentUser.Id);

        if (fileIds == null || fileIds.Count == 0)
        {
            throw new ArgumentException("请选择要复制的文件");
        }

        // 验证目标文件夹
        await ValidateParentFolderAsync(targetFolderId, currentUser.Id);

        // 批量预加载所有文件（消除 N+1）
        var allFiles = await _fileRepository.GetByIdsAsync(fileIds);
        var fileMap = allFiles.ToDictionary(f => f.Id);

        // 计算总大小并检查配额
        long totalSize = 0;
        foreach (var file in allFiles.Where(f => !f.IsDeleted))
        {
            if (_accessPolicy != null)
            {
                if (await _accessPolicy.CanReadAsync(currentUser.Id, file))
                {
                    totalSize += await CalculateItemSizeAsync(file);
                }
            }
            else if (file.OwnerId == currentUser.Id)
            {
                totalSize += await CalculateItemSizeAsync(file);
            }
        }
        var reserved = _quotaService != null && await _quotaService.TryReserveStorageAsync(currentUser.Id, totalSize);
        if (_quotaService != null && !reserved)
        {
            throw new QuotaExceededException("存储空间不足");
        }
        try
        {
        // 获取目标文件夹路径
        var targetPath = "";
        if (targetFolderId != null)
        {
            var targetFolder = await _fileRepository.GetByIdAsync(targetFolderId);
            if (targetFolder != null)
            {
                targetPath = targetFolder.Path;
            }
        }

        var successCount = 0;
        var errors = new List<BatchOperationError>();

        foreach (var fileId in fileIds)
        {
            try
            {
                if (!fileMap.TryGetValue(fileId, out var item))
                {
                    errors.Add(new BatchOperationError(fileId, null, "FILE_NOT_FOUND", "文件不存在"));
                    continue;
                }

                if (_accessPolicy != null)
                {
                    await _accessPolicy.RequireAsync(currentUser.Id, item, ResourcePermission.Read);
                    await _accessPolicy.RequireSubtreeAsync(currentUser.Id, item, ResourcePermission.Read);
                }
                else if (item.OwnerId != currentUser.Id)
                {
                    errors.Add(new BatchOperationError(fileId, item.Name, "ACCESS_DENIED", "无权操作此文件"));
                    continue;
                }

                if (item.IsDeleted)
                {
                    errors.Add(new BatchOperationError(fileId, item.Name, "FILE_DELETED", "文件已被删除"));
                    continue;
                }

                // 复制单个项目
                await CopyItemAsync(item, targetFolderId, targetPath, currentUser.Id, null);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "复制文件失败: {FileId}", fileId);
                fileMap.TryGetValue(fileId, out var failedFile);
                errors.Add(new BatchOperationError(fileId, failedFile?.Name, "COPY_FAILED", ex.Message));
            }
        }

        // 更新存储使用量
        await UpdateStorageUsedAsync(currentUser.Id);

        _logger.LogInformation("批量复制完成: Success={Success}, Failed={Failed}", 
            successCount, errors.Count);

        return new BatchOperationResult(successCount, errors.Count, errors);
        }
        finally
        {
            if (reserved && _quotaService != null)
            {
                await _quotaService.ReleaseStorageReservationAsync(currentUser.Id, totalSize);
            }
        }
    }

    #endregion
}
