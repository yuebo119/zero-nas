using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using System.Collections.Concurrent;

namespace Nexus.Core.Services;

/// <summary>
/// 媒体服务实现
/// 提供照片、视频的管理和处理功能
/// </summary>
public class MediaService(
    IMediaRepository mediaRepository,
    IFileRepository fileRepository,
    IStorageProvider storageProvider,
    IHttpContextAccessor httpContextAccessor,
    ISettingsRepository settingsRepository,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<MediaService> logger,
    MediaMetadataExtractor metadataExtractor) : IMediaService
{
    private readonly IMediaRepository _mediaRepository = mediaRepository;
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IStorageProvider _storageProvider = storageProvider;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly ISettingsRepository _settingsRepository = settingsRepository;
    private readonly IServiceScopeFactory _serviceScopeFactory = serviceScopeFactory;
    private readonly ILogger<MediaService> _logger = logger;
    private readonly MediaMetadataExtractor _metadataExtractor = metadataExtractor;

    // 媒体扫描任务状态存储（使用线程安全的字典）
    private static readonly ConcurrentDictionary<string, MediaScanStatusResponse> _scanTasks = new();

    // 定期清理已完成超过 1 小时的扫描状态（避免内存泄漏）
    private static readonly Timer _scanTasksCleanupTimer = new(_ =>
    {
        var cutoff = DateTime.UtcNow.AddHours(-1);
        var toRemove = _scanTasks
            .Where(kvp => kvp.Value.Status is "completed" or "failed" && kvp.Value.CompletedAt.HasValue && kvp.Value.CompletedAt.Value < cutoff)
            .Select(kvp => kvp.Key)
            .ToList();
        foreach (var key in toRemove)
        {
            _scanTasks.TryRemove(key, out MediaScanStatusResponse? _);
        }
    }, null, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10));

    // 支持的图片格式
    private static readonly HashSet<string> SupportedImageTypes =
    [
with(StringComparer.OrdinalIgnoreCase),         "image/jpeg", "image/jpg", "image/png", "image/gif", "image/webp", "image/bmp", "image/tiff"
    ];

    // 支持的视频格式
    private static readonly HashSet<string> SupportedVideoTypes =
    [
with(StringComparer.OrdinalIgnoreCase),         "video/mp4", "video/webm", "video/ogg", "video/quicktime", "video/x-msvideo", "video/x-matroska"
    ];

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string GetCurrentUserId()
    {
        var userId = _httpContextAccessor.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? _httpContextAccessor.HttpContext?.User?.FindFirst("sub")?.Value
            ?? _httpContextAccessor.HttpContext?.User?.FindFirst("userId")?.Value;
        
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedAccessException("用户未认证");
        }
        
        return userId;
    }


    /// <summary>
    /// 获取照片列表
    /// </summary>
    public async Task<PagedResult<PhotoDto>> GetPhotosAsync(GetPhotosRequest request)
    {
        var userId = GetCurrentUserId();
        
        var (items, total) = await _mediaRepository.GetPhotosAsync(
            userId,
            request.AlbumId,
            request.StartDate,
            request.EndDate,
            request.PersonId,
            request.Page,
            request.PageSize);

        var photos = items.Select(m => new PhotoDto(
            m.FileId,
            m.File.Name,
            $"/api/v1/files/{m.FileId}/thumbnail",
            $"/api/v1/files/{m.FileId}/download",
            m.Width ?? 0,
            m.Height ?? 0,
            m.TakenAt,
            m.Location,
            ParseTags(m.Tags)
        )).ToList();

        return new PagedResult<PhotoDto>(
            photos,
            new PaginationDto(request.Page, request.PageSize, total, (int)Math.Ceiling((double)total / request.PageSize))
        );
    }

    /// <summary>
    /// 获取视频列表
    /// </summary>
    public async Task<PagedResult<VideoDto>> GetVideosAsync(GetVideosRequest request)
    {
        var userId = GetCurrentUserId();
        
        var (items, total) = await _mediaRepository.GetVideosAsync(
            userId,
            request.Page,
            request.PageSize);

        var videos = items.Select(m => new VideoDto(
            m.FileId,
            m.File.Name,
            $"/api/v1/files/{m.FileId}/thumbnail",
            $"/api/v1/media/stream/{m.FileId}",
            m.Width ?? 0,
            m.Height ?? 0,
            m.Duration ?? 0,
            m.File.CreatedAt
        )).ToList();

        return new PagedResult<VideoDto>(
            videos,
            new PaginationDto(request.Page, request.PageSize, total, (int)Math.Ceiling((double)total / request.PageSize))
        );
    }

    /// <summary>
    /// 获取相册列表
    /// </summary>
    public async Task<IEnumerable<AlbumDto>> GetAlbumsAsync()
    {
        var userId = GetCurrentUserId();
        var albums = await _mediaRepository.GetAlbumsByOwnerAsync(userId);

        return albums.Select(a => new AlbumDto(
            a.Id,
            a.Name,
            a.CoverPhotoId != null ? $"/api/v1/files/{a.CoverPhotoId}/thumbnail" : null,
            a.Photos.Count,
            a.CreatedAt,
            a.UpdatedAt
        ));
    }

    /// <summary>
    /// 创建相册
    /// </summary>
    public async Task<AlbumDto> CreateAlbumAsync(string name, string[] photoIds)
    {
        var userId = GetCurrentUserId();

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("相册名称不能为空");

        var album = new Album
        {
            Name = name.Trim(),
            OwnerId = userId,
            CoverPhotoId = photoIds.Length > 0 ? photoIds[0] : null
        };

        await _mediaRepository.CreateAlbumAsync(album);

        // 添加照片到相册
        if (photoIds.Length > 0)
        {
            var albumPhotos = photoIds.Select((id, index) => new AlbumPhoto
            {
                AlbumId = album.Id,
                PhotoId = id,
                SortOrder = index
            });
            await _mediaRepository.AddPhotosToAlbumAsync(album.Id, albumPhotos);
        }

        var photoCount = await _mediaRepository.GetAlbumPhotoCountAsync(album.Id);

        _logger.LogInformation("创建相册成功: AlbumId={AlbumId}, Name={Name}, PhotoCount={Count}",
            album.Id, album.Name, photoCount);

        return new AlbumDto(
            album.Id,
            album.Name,
            album.CoverPhotoId != null ? $"/api/v1/files/{album.CoverPhotoId}/thumbnail" : null,
            photoCount,
            album.CreatedAt,
            album.UpdatedAt
        );
    }

    /// <summary>
    /// 删除相册（不删照片文件本身）
    /// </summary>
    public async Task DeleteAlbumAsync(string albumId, CancellationToken ct = default)
    {
        var album = await _mediaRepository.GetAlbumByIdAsync(albumId, ct);
        if (album == null)
        {
            throw new InvalidOperationException($"相册不存在: {albumId}");
        }

        await _mediaRepository.DeleteAlbumAsync(albumId, ct);
        _logger.LogInformation("相册已删除: {AlbumId}", albumId);
    }



    /// <summary>
    /// 获取缩略图
    /// </summary>
    public async Task<Stream> GetThumbnailAsync(string fileId, ThumbnailSize size)
    {
        var userId = GetCurrentUserId();
        var file = await _fileRepository.GetByIdAsync(fileId) ?? throw new FileNotFoundException("文件不存在");
        if (file.OwnerId != userId)
        {
            throw new UnauthorizedAccessException("无权访问此文件");
        }

        // 检查是否有缩略图
        if (!string.IsNullOrEmpty(file.ThumbnailPath) && File.Exists(file.ThumbnailPath))
        {
            return new FileStream(file.ThumbnailPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        // 如果没有缩略图，尝试生成
        if (IsImageFile(file.MimeType))
        {
            var thumbnailPath = await GenerateThumbnailAsync(file, size);
            if (!string.IsNullOrEmpty(thumbnailPath) && File.Exists(thumbnailPath))
            {
                return new FileStream(thumbnailPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
        }

        // 返回原始文件流（如果是图片）
        if (IsImageFile(file.MimeType))
        {
            return await _storageProvider.ReadAsync(file.PhysicalPath);
        }

        throw new FileNotFoundException("缩略图不存在");
    }

    /// <summary>
    /// 获取视频流（支持 Range 请求）
    /// </summary>
    public async Task<Stream> GetVideoStreamAsync(string fileId, long? rangeStart, long? rangeEnd, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var userId = GetCurrentUserId();
        var file = await _fileRepository.GetByIdAsync(fileId) ?? throw new FileNotFoundException("文件不存在");
        if (file.OwnerId != userId)
        {
            throw new UnauthorizedAccessException("无权访问此文件");
        }

        if (!IsVideoFile(file.MimeType))
        {
            throw new InvalidOperationException("文件不是视频格式");
        }

        // 返回给调用方的是流本身：后续传输由框架在客户端断开时中止，
        // 这里只保证「还没开始读盘就已被取消」的请求不做无谓的打开
        var stream = await _storageProvider.ReadAsync(file.PhysicalPath);
        
        // 如果有 Range 请求，定位到指定位置
        if (rangeStart.HasValue && stream.CanSeek)
        {
            stream.Seek(rangeStart.Value, SeekOrigin.Begin);
        }

        return stream;
    }

    /// <summary>
    /// 语义搜索照片（混合模式）
    ///
    /// 1. CLIP 语义向量检索：查询文本经文本编码器得嵌入，与用户照片的 CLIP 图像嵌入算余弦相似度
    ///    （openai CLIP 仅英文语义，中文查询的向量质量有限）
    /// 2. 标签关键词匹配：按查询词匹配 AI 标签（中文查询的主要兜底）
    /// 3. 合并排序：语义相似度为主分，标签命中加分；纯标签命中给保底分，保证模型缺失时行为与原标签搜索一致
    /// </summary>
    public async Task<IEnumerable<PhotoDto>> SemanticSearchAsync(string query, int limit = 20, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var userId = GetCurrentUserId();
        _logger.LogInformation("语义搜索请求: UserId={UserId}, Query={Query}, Limit={Limit}", userId, query, limit);

        // 1. CLIP 语义向量检索（模型/分词器不可用或推理失败时静默降级）
        var semanticHits = new List<(string FileId, float Score)>();
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var aiService = scope.ServiceProvider.GetService<IAIService>();
            if (aiService != null)
            {
                // CLIP 文本编码 + 全量照片余弦排序是这条路径上最重的一段
                semanticHits = await aiService.RankPhotosBySemanticAsync(userId, query, limit, ct);
                _logger.LogInformation("CLIP 语义命中 {Count} 张照片", semanticHits.Count);
            }
        }
        catch (OperationCanceledException)
        {
            // 取消不能当成「CLIP 失败」降级到标签匹配后继续跑
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "CLIP 语义检索失败，降级为标签匹配");
        }

        // 2. 标签关键词匹配（按空格拆词，命中数计分）
        var keywords = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var tagHits = new Dictionary<string, int>();
        foreach (var keyword in keywords)
        {
            // 每个关键词一次数据库查询，长查询串会放大成多次往返
            ct.ThrowIfCancellationRequested();

            var photos = await _mediaRepository.GetPhotosWithTagAsync(userId, keyword, limit);
            foreach (var meta in photos)
            {
                if (meta.File == null) continue;
                tagHits[meta.File.Id] = tagHits.TryGetValue(meta.File.Id, out var count) ? count + 1 : 1;
            }
        }

        // 3. 合并排序
        var merged = new Dictionary<string, float>();
        foreach (var (fileId, score) in semanticHits)
        {
            var tagBoost = tagHits.TryGetValue(fileId, out var hitCount) ? TagHitBoost * hitCount : 0f;
            merged[fileId] = score + tagBoost;
        }
        foreach (var (fileId, hitCount) in tagHits)
        {
            if (!merged.ContainsKey(fileId))
            {
                merged[fileId] = TagOnlyBaseScore * hitCount;
            }
        }

        var rankedIds = merged
            .OrderByDescending(kvp => kvp.Value)
            .Take(limit)
            .Select(kvp => kvp.Key)
            .ToList();

        if (rankedIds.Count == 0) return [];

        // 4. 回填照片详情并按合并分排序（仓储按拍摄时间倒序返回，这里恢复搜索排序）
        var photosById = (await _mediaRepository.GetPhotosByIdsAsync(rankedIds))
            .Where(m => m.File != null)
            .ToDictionary(m => m.File!.Id);

        return rankedIds
            .Where(photosById.ContainsKey)
            .Select(id => photosById[id])
            .Select(m => new PhotoDto(
                m.File!.Id,
                m.File.Name,
                $"/api/v1/files/{m.File.Id}/thumbnail",
                $"/api/v1/files/{m.File.Id}/preview",
                m.Width ?? 0,
                m.Height ?? 0,
                m.TakenAt,
                m.Location,
                ParseTags(m.Tags)
            ));
    }

    // 标签命中在语义分基础上的加分（每个命中词）
    private const float TagHitBoost = 0.1f;

    // 纯标签命中（无语义结果）时的保底分，低于语义阈值，保证语义结果优先
    private const float TagOnlyBaseScore = 0.05f;

    /// <summary>
    /// 生成缩略图
    /// </summary>
    private async Task<string?> GenerateThumbnailAsync(FileItem file, ThumbnailSize size)
    {
        try
        {
            // 缩略图存储目录
            var thumbnailDir = Path.Combine(
                Path.GetDirectoryName(file.PhysicalPath) ?? "",
                ".thumbnails"
            );
            
            Directory.CreateDirectory(thumbnailDir);
            
            var thumbnailFileName = $"{Path.GetFileNameWithoutExtension(file.Name)}_{(int)size}.jpg";
            var thumbnailPath = Path.Combine(thumbnailDir, thumbnailFileName);

            // 如果缩略图已存在，直接返回
            if (File.Exists(thumbnailPath))
            {
                return thumbnailPath;
            }

            // 使用 ImageSharp 生成缩略图
            using var inputStream = await _storageProvider.ReadAsync(file.PhysicalPath);
            using var image = await SixLabors.ImageSharp.Image.LoadAsync(inputStream);
            
            // 计算缩放比例，保持宽高比
            var targetSize = (int)size;
            var ratio = Math.Min((double)targetSize / image.Width, (double)targetSize / image.Height);
            var newWidth = (int)(image.Width * ratio);
            var newHeight = (int)(image.Height * ratio);

            // 调整大小
            image.Mutate(x => x.Resize(newWidth, newHeight));

            // 保存缩略图
            await image.SaveAsJpegAsync(thumbnailPath);

            // 更新文件记录
            file.ThumbnailPath = thumbnailPath;
            await _fileRepository.UpdateAsync(file);

            _logger.LogInformation("生成缩略图成功: {FileId}, 尺寸: {Size}", file.Id, size);
            return thumbnailPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "生成缩略图失败: {FileId}", file.Id);
            return null;
        }
    }

    /// <summary>
    /// 检查是否为图片文件
    /// </summary>
    private static bool IsImageFile(string? mimeType)
    {
        return !string.IsNullOrEmpty(mimeType) && SupportedImageTypes.Contains(mimeType);
    }

    /// <summary>
    /// 检查是否为视频文件
    /// </summary>
    private static bool IsVideoFile(string? mimeType)
    {
        return !string.IsNullOrEmpty(mimeType) && SupportedVideoTypes.Contains(mimeType);
    }

    /// <summary>
    /// 解析标签 JSON
    /// </summary>
    private static string[] ParseTags(string? tagsJson)
    {
        if (string.IsNullOrEmpty(tagsJson))
        {
            return [];
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<string[]>(tagsJson) ?? [];
        }
        catch
        {
            return [];
        }
    }

    #region 媒体目录管理

    /// <summary>
    /// 获取媒体目录列表
    /// </summary>
    public async Task<MediaDirectoriesResponse> GetMediaDirectoriesAsync()
    {
        var userId = GetCurrentUserId();
        var directories = await _mediaRepository.GetMediaDirectoriesAsync(userId);
        
        var dtos = directories.Select(d => new MediaDirectoryDto(
            d.Id,
            d.Path,
            MediaDirectoryTypeStrings.ToString(d.Type),
            d.LastScannedAt,
            d.CreatedAt
        )).ToList();

        return new MediaDirectoriesResponse(dtos.Count > 0, dtos);
    }

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    public async Task<MediaDirectoryDto> AddMediaDirectoryAsync(AddMediaDirectoryRequest request)
    {
        var userId = GetCurrentUserId();
        
        // 验证路径
        var (isValid, errorMessage) = await ValidateDirectoryPathAsync(request.Path);
        if (!isValid)
        {
            throw new ArgumentException(errorMessage ?? "无效的目录路径");
        }

        // 检查是否已存在相同路径
        var existing = await _mediaRepository.GetMediaDirectoriesAsync(userId);
        if (existing.Any(d => d.Path.Equals(request.Path, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("该目录已添加");
        }

        var directory = new MediaDirectory
        {
            Id = Guid.NewGuid().ToString(),
            OwnerId = userId,
            Path = request.Path,
            Type = MediaDirectoryTypeStrings.Parse(request.Type),
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mediaRepository.AddMediaDirectoryAsync(directory);

        _logger.LogInformation("添加媒体目录: {Path}, 类型: {Type}", request.Path, request.Type);

        return new MediaDirectoryDto(
            directory.Id,
            directory.Path,
            MediaDirectoryTypeStrings.ToString(directory.Type),
            directory.LastScannedAt,
            directory.CreatedAt
        );
    }

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    public async Task<MediaDirectoryDto> UpdateMediaDirectoryAsync(string id, UpdateMediaDirectoryRequest request)
    {
        var userId = GetCurrentUserId();
        var directory = await _mediaRepository.GetMediaDirectoryByIdAsync(id);
        
        if (directory == null || directory.OwnerId != userId)
        {
            throw new KeyNotFoundException("媒体目录不存在");
        }

        if (!string.IsNullOrEmpty(request.Path))
        {
            var (isValid, errorMessage) = await ValidateDirectoryPathAsync(request.Path);
            if (!isValid)
            {
                throw new ArgumentException(errorMessage ?? "无效的目录路径");
            }
            directory.Path = request.Path;
        }

        if (!string.IsNullOrEmpty(request.Type))
        {
            directory.Type = MediaDirectoryTypeStrings.Parse(request.Type);
        }

        directory.UpdatedAt = DateTime.UtcNow;
        await _mediaRepository.UpdateMediaDirectoryAsync(directory);

        return new MediaDirectoryDto(
            directory.Id,
            directory.Path,
            MediaDirectoryTypeStrings.ToString(directory.Type),
            directory.LastScannedAt,
            directory.CreatedAt
        );
    }

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    public async Task DeleteMediaDirectoryAsync(string id)
    {
        var userId = GetCurrentUserId();
        var directory = await _mediaRepository.GetMediaDirectoryByIdAsync(id);
        
        if (directory == null || directory.OwnerId != userId)
        {
            throw new KeyNotFoundException("媒体目录不存在");
        }

        await _mediaRepository.DeleteMediaDirectoryAsync(id);
        _logger.LogInformation("删除媒体目录: {Id}", id);
    }

    /// <summary>
    /// 验证目录路径
    /// </summary>
    public Task<(bool IsValid, string? ErrorMessage)> ValidateDirectoryPathAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult((false, (string?)"路径不能为空"));
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            
            if (!Directory.Exists(fullPath))
            {
                return Task.FromResult((false, (string?)"目录不存在"));
            }

            // 检查是否可访问
            try
            {
                Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly);
            }
            catch (UnauthorizedAccessException)
            {
                return Task.FromResult((false, (string?)"无权访问该目录"));
            }

            return Task.FromResult((true, (string?)null));
        }
        catch (Exception ex)
        {
            return Task.FromResult((false, (string?)$"路径无效: {ex.Message}"));
        }
    }

    #endregion

    #region 媒体扫描

    /// <summary>
    /// 启动媒体扫描
    /// </summary>
    public async Task<MediaScanStartResponse> StartScanAsync(MediaScanRequest request)
    {
        var userId = GetCurrentUserId();
        var taskId = Guid.NewGuid().ToString();

        // 检查是否有正在进行的扫描任务
        if (_scanTasks.Values.Any(t => t.Status == "running"))
        {
            throw new InvalidOperationException("已有扫描任务正在进行中");
        }

        // 创建扫描状态
        var status = new MediaScanStatusResponse(
            taskId,
            "pending",
            0, 0, 0, 0,
            [],
            DateTime.UtcNow,
            null
        );
        _scanTasks[taskId] = status;

        // 异步执行扫描
        _ = Task.Run(async () => await ExecuteScanAsync(taskId, userId, request.DirectoryId));

        _logger.LogInformation("媒体扫描任务已启动: TaskId={TaskId}, UserId={UserId}", taskId, userId);

        return new MediaScanStartResponse(taskId, "扫描任务已启动");
    }

    /// <summary>
    /// 执行媒体扫描
    /// </summary>
    private async Task ExecuteScanAsync(string taskId, string userId, string? directoryId)
    {
        var errors = new List<string>();
        var totalFiles = 0;
        var processedFiles = 0;
        var photosFound = 0;
        var videosFound = 0;

        try
        {
            // 更新状态为运行中
            UpdateScanStatus(taskId, s => s with { Status = "running" });

            _logger.LogInformation("开始执行媒体扫描: TaskId={TaskId}", taskId);

            // 创建新的作用域以获取新的 Repository 实例
            using var scope = _serviceScopeFactory.CreateScope();
            var mediaRepository = scope.ServiceProvider.GetRequiredService<IMediaRepository>();
            var fileRepository = scope.ServiceProvider.GetRequiredService<IFileRepository>();
            var metadataExtractor = scope.ServiceProvider.GetRequiredService<MediaMetadataExtractor>();

            // 获取媒体目录
            var directories = await mediaRepository.GetMediaDirectoriesAsync(userId);
            
            // 如果指定了目录 ID，只扫描该目录
            if (!string.IsNullOrEmpty(directoryId))
            {
                directories = [.. directories.Where(d => d.Id == directoryId)];
            }

            if (directories.Count == 0)
            {
                _logger.LogWarning("没有配置媒体目录，扫描结束: TaskId={TaskId}", taskId);
                UpdateScanStatus(taskId, s => s with 
                { 
                    Status = "completed",
                    CompletedAt = DateTime.UtcNow
                });
                return;
            }

            // 收集所有媒体文件
            var mediaFiles = new List<(string FilePath, MediaDirectory Directory)>();
            foreach (var dir in directories)
            {
                if (!Directory.Exists(dir.Path))
                {
                    errors.Add($"目录不存在: {dir.Path}");
                    _logger.LogWarning("媒体目录不存在: {Path}", dir.Path);
                    continue;
                }

                try
                {
                    var files = Directory.GetFiles(dir.Path, "*.*", SearchOption.AllDirectories)
                        .Where(f => ShouldIncludeFile(f, dir.Type))
                        .Select(f => (f, dir));
                    mediaFiles.AddRange(files);
                }
                catch (Exception ex)
                {
                    errors.Add($"扫描目录失败: {dir.Path} - {ex.Message}");
                    _logger.LogError(ex, "扫描目录失败: {Path}", dir.Path);
                }
            }

            totalFiles = mediaFiles.Count;
            UpdateScanStatus(taskId, s => s with { TotalFiles = totalFiles });

            _logger.LogInformation("发现 {TotalFiles} 个媒体文件待处理: TaskId={TaskId}", totalFiles, taskId);

            // 处理每个媒体文件
            foreach (var (filePath, directory) in mediaFiles)
            {
                try
                {
                    var result = await ProcessMediaFileInScopeAsync(filePath, userId, directory, fileRepository, mediaRepository, metadataExtractor);
                    
                    if (result.IsPhoto)
                    {
                        photosFound++;
                    }
                    else if (result.IsVideo)
                    {
                        videosFound++;
                    }

                    if (!string.IsNullOrEmpty(result.Error))
                    {
                        errors.Add(result.Error);
                    }
                }
                catch (Exception ex)
                {
                    var errorMsg = $"处理文件失败: {Path.GetFileName(filePath)} - {ex.Message}";
                    errors.Add(errorMsg);
                    _logger.LogError(ex, "处理媒体文件失败: {FilePath}", filePath);
                }

                processedFiles++;

                // 每处理 10 个文件更新一次状态
                if (processedFiles % 10 == 0 || processedFiles == totalFiles)
                {
                    UpdateScanStatus(taskId, s => s with
                    {
                        ProcessedFiles = processedFiles,
                        PhotosFound = photosFound,
                        VideosFound = videosFound,
                        Errors = [.. errors.Take(100)] // 限制错误数量
                    });
                }
            }

            // 更新目录的最后扫描时间
            foreach (var dir in directories)
            {
                try
                {
                    dir.LastScannedAt = DateTime.UtcNow;
                    await mediaRepository.UpdateMediaDirectoryAsync(dir);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "更新目录扫描时间失败: {DirectoryId}", dir.Id);
                }
            }

            // 扫描完成
            UpdateScanStatus(taskId, s => s with
            {
                Status = "completed",
                ProcessedFiles = processedFiles,
                PhotosFound = photosFound,
                VideosFound = videosFound,
                Errors = [.. errors.Take(100)],
                CompletedAt = DateTime.UtcNow
            });

            _logger.LogInformation(
                "媒体扫描完成: TaskId={TaskId}, 照片={PhotosFound}, 视频={VideosFound}, 错误={ErrorCount}",
                taskId, photosFound, videosFound, errors.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "媒体扫描任务失败: TaskId={TaskId}", taskId);
            
            UpdateScanStatus(taskId, s => s with
            {
                Status = "failed",
                Errors = [$"扫描失败: {ex.Message}"],
                CompletedAt = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// 在作用域内处理单个媒体文件
    /// </summary>
    private async Task<MediaProcessResult> ProcessMediaFileInScopeAsync(
        string filePath, 
        string userId, 
        MediaDirectory directory,
        IFileRepository fileRepository,
        IMediaRepository mediaRepository,
        MediaMetadataExtractor metadataExtractor)
    {
        var result = new MediaProcessResult();

        // 检查文件是否已存在于数据库
        var existingFile = await fileRepository.GetByPhysicalPathAsync(filePath);
        
        FileItem fileItem;
        if (existingFile != null)
        {
            fileItem = existingFile;
            
            // 检查是否已有媒体元数据
            var existingMetadata = await mediaRepository.GetByFileIdAsync(fileItem.Id);
            if (existingMetadata != null && existingMetadata.IsProcessed)
            {
                // 已处理过，跳过
                result.IsPhoto = existingMetadata.Type == MediaType.Photo;
                result.IsVideo = existingMetadata.Type == MediaType.Video;
                return result;
            }
        }
        else
        {
            // 创建新的文件记录
            var fileInfo = new FileInfo(filePath);
            fileItem = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = fileInfo.Name,
                PhysicalPath = filePath,
                Path = GetVirtualPath(filePath, directory.Path),
                Size = fileInfo.Length,
                MimeType = GetMimeType(filePath),
                Extension = fileInfo.Extension,
                OwnerId = userId,
                ParentId = null, // 媒体文件不需要父目录关系
                IsDirectory = false,
                CreatedAt = fileInfo.CreationTimeUtc,
                UpdatedAt = fileInfo.LastWriteTimeUtc
            };

            await fileRepository.CreateAsync(fileItem);
        }

        // 提取元数据
        var metadataResult = await metadataExtractor.ExtractMetadataAsync(filePath);
        
        if (!metadataResult.Success && string.IsNullOrEmpty(metadataResult.ErrorMessage) == false)
        {
            result.Error = $"元数据提取警告: {Path.GetFileName(filePath)} - {metadataResult.ErrorMessage}";
        }

        // 创建或更新媒体元数据
        var existingMediaMetadata = await mediaRepository.GetByFileIdAsync(fileItem.Id);
        
        if (existingMediaMetadata != null)
        {
            // 更新现有记录（保留 AI 处理状态）
            existingMediaMetadata.Type = metadataResult.MediaType;
            existingMediaMetadata.Width = metadataResult.Width;
            existingMediaMetadata.Height = metadataResult.Height;
            existingMediaMetadata.Duration = metadataResult.Duration;
            existingMediaMetadata.TakenAt = metadataResult.TakenAt ?? fileItem.CreatedAt;
            existingMediaMetadata.Location = metadataResult.Location;
            // 注意：不修改 IsProcessed，保留 AI 处理状态

            await mediaRepository.UpdateAsync(existingMediaMetadata);
        }
        else
        {
            // 创建新记录
            // IsProcessed = false 表示 AI 尚未处理
            var mediaMetadata = new MediaMetadata
            {
                Id = Guid.NewGuid().ToString(),
                FileId = fileItem.Id,
                Type = metadataResult.MediaType,
                Width = metadataResult.Width,
                Height = metadataResult.Height,
                Duration = metadataResult.Duration,
                TakenAt = metadataResult.TakenAt ?? fileItem.CreatedAt,
                Location = metadataResult.Location,
                IsProcessed = false,  // AI 尚未处理
                CreatedAt = DateTime.UtcNow
            };

            await mediaRepository.CreateAsync(mediaMetadata);
        }

        result.IsPhoto = metadataResult.MediaType == MediaType.Photo;
        result.IsVideo = metadataResult.MediaType == MediaType.Video;

        return result;
    }

    /// <summary>
    /// 判断文件是否应该包含在扫描中
    /// </summary>
    private bool ShouldIncludeFile(string filePath, MediaDirectoryType directoryType)
    {
        var isImage = MediaMetadataExtractor.IsImageFile(filePath);
        var isVideo = MediaMetadataExtractor.IsVideoFile(filePath);

        return directoryType switch
        {
            MediaDirectoryType.Photos => isImage,
            MediaDirectoryType.Videos => isVideo,
            MediaDirectoryType.All => isImage || isVideo,
            _ => isImage || isVideo
        };
    }

    /// <summary>
    /// 获取虚拟路径
    /// </summary>
    private string GetVirtualPath(string filePath, string basePath)
    {
        return "/" + PathHelper.GetRelativePathNormalized(basePath, filePath);
    }

    /// <summary>
    /// 获取 MIME 类型
    /// </summary>
    private string GetMimeType(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".tiff" or ".tif" => "image/tiff",
            ".heic" or ".heif" => "image/heic",
            ".mp4" => "video/mp4",
            ".mov" => "video/quicktime",
            ".avi" => "video/x-msvideo",
            ".mkv" => "video/x-matroska",
            ".webm" => "video/webm",
            ".wmv" => "video/x-ms-wmv",
            ".flv" => "video/x-flv",
            ".m4v" => "video/x-m4v",
            ".3gp" => "video/3gpp",
            _ => "application/octet-stream"
        };
    }

    /// <summary>
    /// 更新扫描状态
    /// </summary>
    private void UpdateScanStatus(string taskId, Func<MediaScanStatusResponse, MediaScanStatusResponse> updater)
    {
        _scanTasks.AddOrUpdate(
            taskId,
            _ => throw new KeyNotFoundException("扫描任务不存在"),
            (_, current) => updater(current)
        );
    }

    /// <summary>
    /// 获取扫描状态
    /// </summary>
    public Task<MediaScanStatusResponse> GetScanStatusAsync(string taskId)
    {
        if (!_scanTasks.TryGetValue(taskId, out var status))
        {
            throw new KeyNotFoundException("扫描任务不存在");
        }

        return Task.FromResult(status);
    }

    private static bool IsImageExtension(string ext)
    {
        return ext is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".tiff";
    }

    private static bool IsVideoExtension(string ext)
    {
        return ext is ".mp4" or ".webm" or ".ogg" or ".mov" or ".avi" or ".mkv";
    }

    #endregion

    /// <summary>
    /// 媒体处理结果
    /// </summary>
    private class MediaProcessResult
    {
        public bool IsPhoto { get; set; }
        public bool IsVideo { get; set; }
        public string? Error { get; set; }
    }

    #region 媒体分组

    /// <summary>
    /// 获取分组媒体列表
    /// </summary>
    public async Task<GroupedMediaResponse> GetGroupedMediaAsync(string groupBy, int page = 1, int pageSize = 50)
    {
        var userId = GetCurrentUserId();
        
        // 获取照片和视频
        var (photos, _) = await _mediaRepository.GetPhotosAsync(userId, null, null, null, null, page, pageSize);
        var (videos, _) = await _mediaRepository.GetVideosAsync(userId, page, pageSize);

        var groups = new List<MediaGroupDto>();

        if (groupBy == "date")
        {
            // 按日期分组
            var photosByDate = photos.GroupBy(p => (p.TakenAt ?? p.File.CreatedAt).Date);
            var videosByDate = videos.GroupBy(v => v.File.CreatedAt.Date);

            var allDates = photosByDate.Select(g => g.Key)
                .Union(videosByDate.Select(g => g.Key))
                .OrderByDescending(d => d);

            foreach (var date in allDates)
            {
                var datePhotos = photosByDate.FirstOrDefault(g => g.Key == date)?.ToList() ?? [];
                var dateVideos = videosByDate.FirstOrDefault(g => g.Key == date)?.ToList() ?? [];

                groups.Add(new MediaGroupDto(
                    date.ToString("yyyy-MM-dd"),
                    date.ToString("yyyy年M月d日"),
                    [.. datePhotos.Select(ToPhotoDto)],
                    [.. dateVideos.Select(ToVideoDto)]
                ));
            }
        }
        else if (groupBy == "folder")
        {
            // 按文件夹分组
            var photosByFolder = photos.GroupBy(p => Path.GetDirectoryName(p.File.PhysicalPath) ?? "未知");
            var videosByFolder = videos.GroupBy(v => Path.GetDirectoryName(v.File.PhysicalPath) ?? "未知");

            var allFolders = photosByFolder.Select(g => g.Key)
                .Union(videosByFolder.Select(g => g.Key))
                .OrderBy(f => f);

            foreach (var folder in allFolders)
            {
                var folderPhotos = photosByFolder.FirstOrDefault(g => g.Key == folder)?.ToList() ?? [];
                var folderVideos = videosByFolder.FirstOrDefault(g => g.Key == folder)?.ToList() ?? [];

                groups.Add(new MediaGroupDto(
                    folder,
                    Path.GetFileName(folder) ?? folder,
                    [.. folderPhotos.Select(ToPhotoDto)],
                    [.. folderVideos.Select(ToVideoDto)]
                ));
            }
        }

        return new GroupedMediaResponse(groupBy, groups);
    }

    private PhotoDto ToPhotoDto(MediaMetadata m) => new(
        m.FileId,
        m.File.Name,
        $"/api/v1/files/{m.FileId}/thumbnail",
        $"/api/v1/files/{m.FileId}/download",
        m.Width ?? 0,
        m.Height ?? 0,
        m.TakenAt,
        m.Location,
        ParseTags(m.Tags)
    );

    private VideoDto ToVideoDto(MediaMetadata m) => new(
        m.FileId,
        m.File.Name,
        $"/api/v1/files/{m.FileId}/thumbnail",
        $"/api/v1/media/stream/{m.FileId}",
        m.Width ?? 0,
        m.Height ?? 0,
        m.Duration ?? 0,
        m.File.CreatedAt
    );

    #endregion
}
