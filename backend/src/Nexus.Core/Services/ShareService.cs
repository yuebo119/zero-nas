using System.Security.Cryptography;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 分享服务实现
/// </summary>
public class ShareService : IShareService
{
    private readonly IShareRepository _shareRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly IAuthService _authService;
    private readonly ILogger<ShareService> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider;

    public ShareService(
        IShareRepository shareRepository,
        IFileRepository fileRepository,
        IStorageProvider storageProvider,
        IAuthService authService,
        ILogger<ShareService> logger)
    {
        _shareRepository = shareRepository;
        _fileRepository = fileRepository;
        _storageProvider = storageProvider;
        _authService = authService;
        _logger = logger;
        _contentTypeProvider = new FileExtensionContentTypeProvider();
    }

    /// <summary>
    /// 创建分享链接
    /// </summary>
    public async Task<ShareLinkDto> CreateShareLinkAsync(CreateShareRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("创建分享链接: FileId={FileId}", request.FileId);

        var file = await _fileRepository.GetByIdAsync(request.FileId);
        if (file == null || file.OwnerId != currentUser.Id)
        {
            throw new FileNotFoundException("文件不存在");
        }

        if (file.IsDeleted)
        {
            throw new InvalidOperationException("不能分享回收站中的文件");
        }

        // 生成唯一 Token
        var token = GenerateShareToken();

        // 创建分享链接
        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            FileId = request.FileId,
            Token = token,
            Password = request.Password != null ? HashSharePassword(request.Password) : null,
            ExpiresAt = request.ExpiresAt,
            MaxDownloads = request.MaxDownloads,
            AccessCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        await _shareRepository.CreateAsync(shareLink);

        var url = $"/s/{token}";

        _logger.LogInformation("分享链接创建成功: ShareId={ShareId}, Token={Token}", 
            shareLink.Id, token);

        return new ShareLinkDto(
            shareLink.Id,
            shareLink.Token,
            url,
            shareLink.ExpiresAt,
            shareLink.Password != null,
            shareLink.MaxDownloads,
            shareLink.AccessCount,
            shareLink.CreatedAt);
    }

    /// <summary>
    /// 创建批量分享链接（多文件打包为 ZIP）
    /// </summary>
    public async Task<ShareLinkDto> CreateBatchShareLinkAsync(CreateBatchShareRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("创建批量分享链接: FileIds={FileIds}", string.Join(",", request.FileIds));

        // 验证所有文件
        var files = new List<FileItem>();
        foreach (var fileId in request.FileIds)
        {
            var file = await _fileRepository.GetByIdAsync(fileId);
            if (file == null || file.OwnerId != currentUser.Id)
            {
                throw new FileNotFoundException($"文件不存在: {fileId}");
            }

            if (file.IsDeleted)
            {
                throw new InvalidOperationException($"不能分享回收站中的文件: {file.Name}");
            }

            // 支持文件和文件夹
            files.Add(file);
        }

        // 生成唯一 Token
        var token = GenerateShareToken();

        // 使用第一个文件创建分享链接，但标记为批量分享
        // 将所有文件 ID 存储在 FileId 字段中，用逗号分隔
        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            FileId = string.Join(",", request.FileIds), // 存储多个文件 ID
            Token = token,
            Password = request.Password != null ? HashSharePassword(request.Password) : null,
            ExpiresAt = request.ExpiresAt,
            MaxDownloads = request.MaxDownloads,
            AccessCount = 0,
            CreatedAt = DateTime.UtcNow,
            IsBatch = true // 标记为批量分享
        };

        await _shareRepository.CreateAsync(shareLink);

        var url = $"/s/{token}";

        _logger.LogInformation("批量分享链接创建成功: ShareId={ShareId}, Token={Token}, FileCount={FileCount}", 
            shareLink.Id, token, files.Count);

        return new ShareLinkDto(
            shareLink.Id,
            shareLink.Token,
            url,
            shareLink.ExpiresAt,
            shareLink.Password != null,
            shareLink.MaxDownloads,
            shareLink.AccessCount,
            shareLink.CreatedAt);
    }

    /// <summary>
    /// 通过 Token 获取分享信息
    /// </summary>
    public async Task<ShareInfoDto> GetShareByTokenAsync(string token)
    {
        _logger.LogDebug("获取分享信息: Token={Token}", token);

        var shareLink = await _shareRepository.GetByTokenAsync(token);
        if (shareLink == null)
        {
            throw new ShareNotFoundException(token);
        }

        var isExpired = shareLink.ExpiresAt.HasValue && shareLink.ExpiresAt.Value < DateTime.UtcNow;
        var isMaxDownloadsReached = shareLink.MaxDownloads.HasValue && 
            shareLink.AccessCount >= shareLink.MaxDownloads.Value;

        // 批量分享
        if (shareLink.IsBatch)
        {
            var fileIds = shareLink.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries);
            long totalSize = 0;
            var fileList = new List<ShareFileItemDto>();

            foreach (var fileId in fileIds)
            {
                var file = await _fileRepository.GetByIdAsync(fileId.Trim());
                if (file != null && !file.IsDeleted)
                {
                    // 如果是文件夹，递归计算大小
                    var itemSize = file.IsDirectory 
                        ? await CalculateFolderSizeAsync(file.Id, file.OwnerId) 
                        : file.Size;
                    totalSize += itemSize;
                    
                    fileList.Add(new ShareFileItemDto(
                        file.Id,
                        file.Name,
                        file.IsDirectory ? "folder" : "file",
                        itemSize,
                        file.MimeType
                    ));
                }
            }

            return new ShareInfoDto(
                shareLink.Token,
                fileList.Count == 1 ? fileList[0].Name : $"{fileList.Count} 个项目",
                "batch",
                totalSize,
                "application/zip",
                shareLink.Password != null,
                shareLink.ExpiresAt,
                isExpired,
                isMaxDownloadsReached,
                true,
                fileList);
        }

        // 单文件分享
        var singleFile = await _fileRepository.GetByIdAsync(shareLink.FileId);
        if (singleFile == null)
        {
            throw new FileNotFoundException("文件不存在");
        }

        // 如果是文件夹，获取子项列表
        List<ShareFileItemDto>? folderFiles = null;
        long fileSize = singleFile.Size;
        
        if (singleFile.IsDirectory)
        {
            folderFiles = await GetFolderFilesAsync(singleFile.Id, singleFile.OwnerId);
            fileSize = await CalculateFolderSizeAsync(singleFile.Id, singleFile.OwnerId);
        }

        return new ShareInfoDto(
            shareLink.Token,
            singleFile.Name,
            singleFile.IsDirectory ? "folder" : "file",
            fileSize,
            singleFile.MimeType,
            shareLink.Password != null,
            shareLink.ExpiresAt,
            isExpired,
            isMaxDownloadsReached,
            singleFile.IsDirectory,
            folderFiles);
    }

    /// <summary>
    /// 计算文件夹大小（递归）
    /// </summary>
    private async Task<long> CalculateFolderSizeAsync(string folderId, string ownerId)
    {
        long totalSize = 0;
        var children = await _fileRepository.GetChildrenAsync(folderId, ownerId);
        
        foreach (var child in children)
        {
            if (child.IsDeleted) continue;
            
            if (child.IsDirectory)
            {
                totalSize += await CalculateFolderSizeAsync(child.Id, ownerId);
            }
            else
            {
                totalSize += child.Size;
            }
        }
        
        return totalSize;
    }

    /// <summary>
    /// 获取文件夹内的文件列表（递归）
    /// </summary>
    private async Task<List<ShareFileItemDto>> GetFolderFilesAsync(string folderId, string ownerId, string basePath = "")
    {
        var result = new List<ShareFileItemDto>();
        var children = await _fileRepository.GetChildrenAsync(folderId, ownerId);
        
        foreach (var child in children)
        {
            if (child.IsDeleted) continue;
            
            var itemPath = string.IsNullOrEmpty(basePath) ? child.Name : $"{basePath}/{child.Name}";
            
            if (child.IsDirectory)
            {
                // 添加文件夹本身
                var folderSize = await CalculateFolderSizeAsync(child.Id, ownerId);
                result.Add(new ShareFileItemDto(
                    child.Id,
                    itemPath,
                    "folder",
                    folderSize,
                    null
                ));
                
                // 递归获取子项
                var subItems = await GetFolderFilesAsync(child.Id, ownerId, itemPath);
                result.AddRange(subItems);
            }
            else
            {
                result.Add(new ShareFileItemDto(
                    child.Id,
                    itemPath,
                    "file",
                    child.Size,
                    child.MimeType
                ));
            }
        }
        
        return result;
    }

    /// <summary>
    /// 验证分享密码
    /// </summary>
    public async Task<bool> ValidateSharePasswordAsync(string token, string password)
    {
        var shareLink = await _shareRepository.GetByTokenAsync(token);
        if (shareLink == null)
        {
            throw new ShareNotFoundException(token);
        }

        if (shareLink.Password == null)
        {
            return true; // 无密码保护
        }

        return BCrypt.Net.BCrypt.Verify(password, shareLink.Password);
    }

    /// <summary>
    /// 通过分享链接下载文件
    /// </summary>
    public async Task<FileDownloadResult> DownloadByShareAsync(string token, string? password = null)
    {
        _logger.LogDebug("通过分享下载: Token={Token}", token);

        var shareLink = await _shareRepository.GetByTokenAsync(token);
        if (shareLink == null)
        {
            throw new ShareNotFoundException(token);
        }

        // 检查是否过期
        if (shareLink.ExpiresAt.HasValue && shareLink.ExpiresAt.Value < DateTime.UtcNow)
        {
            throw new ShareLinkExpiredException(token);
        }

        // 检查下载次数
        if (shareLink.MaxDownloads.HasValue && shareLink.AccessCount >= shareLink.MaxDownloads.Value)
        {
            throw new ShareMaxDownloadsException(shareLink.MaxDownloads.Value);
        }

        // 验证密码
        if (shareLink.Password != null)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new SharePasswordRequiredException();
            }

            if (!BCrypt.Net.BCrypt.Verify(password, shareLink.Password))
            {
                throw new SharePasswordInvalidException();
            }
        }

        // 增加访问计数
        await _shareRepository.IncrementAccessCountAsync(shareLink.Id);

        // 批量分享：打包为 ZIP
        if (shareLink.IsBatch)
        {
            return await DownloadBatchAsZipAsync(shareLink);
        }

        // 单文件分享
        var file = await _fileRepository.GetByIdAsync(shareLink.FileId);
        if (file == null || file.IsDeleted)
        {
            throw new FileNotFoundException("文件已被删除");
        }

        // 如果是文件夹，打包为 ZIP 下载
        if (file.IsDirectory)
        {
            return await DownloadFolderAsZipAsync(file, shareLink.Token);
        }

        // 读取文件流
        var stream = await _storageProvider.ReadAsync(file.PhysicalPath);
        var contentType = file.MimeType ?? "application/octet-stream";

        _logger.LogInformation("分享下载成功: Token={Token}, FileName={FileName}", 
            token, file.Name);

        return new FileDownloadResult(stream, file.Name, contentType, file.Size);
    }

    /// <summary>
    /// 单个文件夹下载为 ZIP
    /// </summary>
    private async Task<FileDownloadResult> DownloadFolderAsZipAsync(FileItem folder, string token)
    {
        var memoryStream = new MemoryStream();
        var processedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            // 递归添加文件夹内容
            await AddFolderToZipAsync(archive, folder, folder.Name, processedPaths);
        }

        memoryStream.Position = 0;
        var zipFileName = $"{folder.Name}.zip";

        _logger.LogInformation("文件夹分享下载成功: Token={Token}, FolderName={FolderName}", 
            token, folder.Name);

        return new FileDownloadResult(memoryStream, zipFileName, "application/zip", memoryStream.Length);
    }

    /// <summary>
    /// 批量下载为 ZIP
    /// </summary>
    private async Task<FileDownloadResult> DownloadBatchAsZipAsync(ShareLink shareLink)
    {
        var fileIds = shareLink.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var items = new List<FileItem>();

        foreach (var fileId in fileIds)
        {
            var file = await _fileRepository.GetByIdAsync(fileId.Trim());
            if (file != null && !file.IsDeleted)
            {
                items.Add(file);
            }
        }

        if (items.Count == 0)
        {
            throw new FileNotFoundException("分享的文件已被删除");
        }

        // 创建 ZIP 流
        var memoryStream = new MemoryStream();
        var processedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            foreach (var item in items)
            {
                try
                {
                    if (item.IsDirectory)
                    {
                        // 递归添加文件夹内容
                        await AddFolderToZipAsync(archive, item, item.Name, processedPaths);
                    }
                    else
                    {
                        // 添加单个文件
                        await AddFileToZipAsync(archive, item, item.Name, processedPaths);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "添加文件到 ZIP 失败: {FileName}", item.Name);
                }
            }
        }

        memoryStream.Position = 0;
        var zipFileName = $"share-{shareLink.Token[..8]}.zip";

        _logger.LogInformation("批量分享下载成功: Token={Token}, ItemCount={ItemCount}", 
            shareLink.Token, items.Count);

        return new FileDownloadResult(memoryStream, zipFileName, "application/zip", memoryStream.Length);
    }

    /// <summary>
    /// 将文件夹递归添加到 ZIP
    /// </summary>
    private async Task AddFolderToZipAsync(
        System.IO.Compression.ZipArchive archive, 
        FileItem folder, 
        string basePath,
        HashSet<string> processedPaths)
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
                await AddFolderToZipAsync(archive, child, entryPath, processedPaths);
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

        var entry = archive.CreateEntry(entryPath, System.IO.Compression.CompressionLevel.Optimal);
        using var entryStream = entry.Open();
        using var fileStream = await _storageProvider.ReadAsync(file.PhysicalPath);
        await fileStream.CopyToAsync(entryStream);
    }

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    public async Task<PagedResult<ShareLinkDto>> GetUserSharesAsync(int page = 1, int pageSize = 20)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        var (items, total) = await _shareRepository.GetUserSharesAsync(currentUser.Id, page, pageSize);
        
        var dtoList = new List<ShareLinkDto>();
        foreach (var s in items)
        {
            string? fileName = null;
            string? fileType = null;
            long? fileSize = null;
            
            if (s.IsBatch)
            {
                // 批量分享
                var fileIds = s.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries);
                fileName = $"{fileIds.Length} 个项目";
                fileType = "batch";
                
                // 计算总大小
                long totalSize = 0;
                foreach (var fileId in fileIds)
                {
                    var file = await _fileRepository.GetByIdAsync(fileId.Trim());
                    if (file != null && !file.IsDeleted)
                    {
                        totalSize += file.IsDirectory 
                            ? await CalculateFolderSizeAsync(file.Id, file.OwnerId) 
                            : file.Size;
                    }
                }
                fileSize = totalSize;
            }
            else
            {
                // 单文件分享
                var file = await _fileRepository.GetByIdAsync(s.FileId);
                if (file != null)
                {
                    fileName = file.Name;
                    fileType = file.IsDirectory ? "folder" : "file";
                    fileSize = file.IsDirectory 
                        ? await CalculateFolderSizeAsync(file.Id, file.OwnerId) 
                        : file.Size;
                }
            }
            
            dtoList.Add(new ShareLinkDto(
                s.Id,
                s.Token,
                $"/s/{s.Token}",
                s.ExpiresAt,
                s.Password != null,
                s.MaxDownloads,
                s.AccessCount,
                s.CreatedAt,
                fileName,
                fileType,
                fileSize,
                s.IsBatch));
        }

        var pagination = PaginationDto.Create(page, pageSize, total);

        return new PagedResult<ShareLinkDto>(dtoList, pagination);
    }

    /// <summary>
    /// 删除分享链接
    /// </summary>
    public async Task DeleteShareAsync(string shareId)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("删除分享链接: ShareId={ShareId}", shareId);

        var shareLink = await _shareRepository.GetByIdAsync(shareId);
        if (shareLink == null)
        {
            throw new ShareNotFoundException();
        }

        // 验证权限：检查第一个文件的所有者
        var firstFileId = shareLink.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrEmpty(firstFileId))
        {
            throw new FileNotFoundException("分享的文件不存在");
        }
        
        var file = await _fileRepository.GetByIdAsync(firstFileId.Trim());
        if (file == null || file.OwnerId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权删除此分享链接");
        }

        await _shareRepository.DeleteAsync(shareId);

        _logger.LogInformation("分享链接已删除: ShareId={ShareId}", shareId);
    }

    /// <summary>
    /// 更新分享链接设置
    /// </summary>
    public async Task<ShareLinkDto> UpdateShareAsync(string shareId, UpdateShareRequest request)
    {
        var currentUser = await GetCurrentUserOrThrowAsync();
        
        _logger.LogDebug("更新分享链接: ShareId={ShareId}", shareId);

        var shareLink = await _shareRepository.GetByIdAsync(shareId);
        if (shareLink == null)
        {
            throw new ShareNotFoundException();
        }

        // 验证权限：检查第一个文件的所有者
        var firstFileId = shareLink.FileId.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrEmpty(firstFileId))
        {
            throw new FileNotFoundException("分享的文件不存在");
        }
        
        var file = await _fileRepository.GetByIdAsync(firstFileId.Trim());
        if (file == null || file.OwnerId != currentUser.Id)
        {
            throw new UnauthorizedAccessException("无权修改此分享链接");
        }

        // 更新设置
        if (request.ExpiresAt.HasValue)
        {
            shareLink.ExpiresAt = request.ExpiresAt;
        }

        if (request.MaxDownloads.HasValue)
        {
            shareLink.MaxDownloads = request.MaxDownloads;
        }

        if (request.RemovePassword == true)
        {
            shareLink.Password = null;
        }
        else if (!string.IsNullOrEmpty(request.Password))
        {
            shareLink.Password = HashSharePassword(request.Password);
        }

        await _shareRepository.UpdateAsync(shareLink);

        _logger.LogInformation("分享链接已更新: ShareId={ShareId}", shareId);

        return new ShareLinkDto(
            shareLink.Id,
            shareLink.Token,
            $"/s/{shareLink.Token}",
            shareLink.ExpiresAt,
            shareLink.Password != null,
            shareLink.MaxDownloads,
            shareLink.AccessCount,
            shareLink.CreatedAt);
    }

    #region 辅助方法

    /// <summary>
    /// 获取当前用户或抛出异常
    /// </summary>
    private async Task<User> GetCurrentUserOrThrowAsync()
    {
        var user = await _authService.GetCurrentUserAsync();
        if (user == null)
        {
            throw new UnauthorizedAccessException("用户未登录");
        }
        return user;
    }

    /// <summary>
    /// 生成分享 Token
    /// </summary>
    private static string GenerateShareToken()
    {
        var bytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .Replace("=", "");
    }

    /// <summary>
    /// 哈希分享密码
    /// </summary>
    private static string HashSharePassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, BCrypt.Net.BCrypt.GenerateSalt(10));
    }

    #endregion
}
