using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 媒体中心 API 端点
/// </summary>
public static class MediaEndpoints
{
    /// <summary>
    /// 注册媒体相关端点
    /// </summary>
    public static void MapMediaEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/media")
            .WithTags("媒体中心")
            .RequireAuthorization();

        // 获取照片列表
        group.MapGet("/photos", GetPhotos)
            .WithName("GetPhotos")
            .WithSummary("获取照片列表")
            .WithDescription("获取照片列表（支持分页、日期筛选、人物筛选）")
            .Produces<ApiResponse<PagedResult<PhotoDto>>>(StatusCodes.Status200OK);

        // 获取视频列表
        group.MapGet("/videos", GetVideos)
            .WithName("GetVideos")
            .WithSummary("获取视频列表")
            .WithDescription("获取视频列表（支持分页）")
            .Produces<ApiResponse<PagedResult<VideoDto>>>(StatusCodes.Status200OK);

        // 获取相册列表
        group.MapGet("/albums", GetAlbums)
            .WithName("GetAlbums")
            .WithSummary("获取相册列表")
            .WithDescription("获取相册列表")
            .Produces<ApiResponse<IEnumerable<AlbumDto>>>(StatusCodes.Status200OK);

        // 创建相册
        group.MapPost("/albums", CreateAlbum)
            .WithName("CreateAlbum")
            .WithSummary("创建相册")
            .WithDescription("创建新相册")
            .Produces<ApiResponse<AlbumDto>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // 删除相册（不删照片文件）
        group.MapDelete("/albums/{id}", DeleteAlbum)
            .WithName("DeleteAlbum")
            .WithSummary("删除相册（不删照片文件）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 获取视频流
        group.MapGet("/stream/{fileId}", GetVideoStream)
            .WithName("GetVideoStream")
            .WithSummary("获取视频流")
            .WithDescription("获取视频流（支持 Range 请求）")
            .Produces(StatusCodes.Status200OK, contentType: "video/mp4")
            .Produces(StatusCodes.Status206PartialContent, contentType: "video/mp4")
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 语义搜索照片
        group.MapPost("/photos/search", SemanticSearch)
            .WithName("SemanticSearchPhotos")
            .WithSummary("语义搜索照片")
            .WithDescription("使用自然语言语义搜索照片")
            .Produces<ApiResponse<PagedResult<PhotoDto>>>(StatusCodes.Status200OK);

        #region 媒体目录管理端点

        // 获取媒体目录列表
        group.MapGet("/directories", GetMediaDirectories)
            .WithName("GetMediaDirectories")
            .WithSummary("获取媒体目录列表")
            .WithDescription("获取当前用户配置的所有媒体目录");

        // 添加媒体目录
        group.MapPost("/directories", AddMediaDirectory)
            .WithName("AddMediaDirectory")
            .WithSummary("添加媒体目录")
            .WithDescription("添加新的媒体扫描目录");

        // 更新媒体目录
        group.MapPut("/directories/{id}", UpdateMediaDirectory)
            .WithName("UpdateMediaDirectory")
            .WithSummary("更新媒体目录")
            .WithDescription("更新媒体目录配置");

        // 删除媒体目录
        group.MapDelete("/directories/{id}", DeleteMediaDirectory)
            .WithName("DeleteMediaDirectory")
            .WithSummary("删除媒体目录")
            .WithDescription("删除媒体目录配置");

        // 验证目录路径
        group.MapPost("/directories/validate", ValidateDirectoryPath)
            .WithName("ValidateMediaDirectoryPath")
            .WithSummary("验证目录路径")
            .WithDescription("验证目录路径是否有效且可访问");

        #endregion

        #region 媒体扫描端点

        // 启动媒体扫描
        group.MapPost("/scan", StartMediaScan)
            .WithName("StartMediaScan")
            .WithSummary("启动媒体扫描")
            .WithDescription("启动媒体文件扫描任务");

        // 获取扫描状态
        group.MapGet("/scan/status/{taskId}", GetMediaScanStatus)
            .WithName("GetMediaScanStatus")
            .WithSummary("获取扫描状态")
            .WithDescription("获取媒体扫描任务的当前状态");

        #endregion

        #region 媒体分组端点

        // 获取分组媒体列表
        group.MapGet("/grouped", GetGroupedMedia)
            .WithName("GetGroupedMedia")
            .WithSummary("获取分组媒体列表")
            .WithDescription("按日期或文件夹分组获取媒体列表");

        #endregion
    }


    /// <summary>
    /// 获取照片列表
    /// </summary>
    private static async Task<IResult> GetPhotos(
        [FromQuery] string? albumId,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] string? personId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        IMediaService mediaService = default!)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var request = new GetPhotosRequest(albumId, startDate, endDate, personId, page, pageSize);
        var result = await mediaService.GetPhotosAsync(request);
        return Results.Ok(ApiResponse<PagedResult<PhotoDto>>.Ok(result));
    }

    /// <summary>
    /// 获取视频列表
    /// </summary>
    private static async Task<IResult> GetVideos(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        IMediaService mediaService = default!)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var request = new GetVideosRequest(page, pageSize);
        var result = await mediaService.GetVideosAsync(request);
        return Results.Ok(ApiResponse<PagedResult<VideoDto>>.Ok(result));
    }

    /// <summary>
    /// 获取相册列表
    /// </summary>
    private static async Task<IResult> GetAlbums(IMediaService mediaService)
    {
        var albums = await mediaService.GetAlbumsAsync();
        return Results.Ok(ApiResponse<IEnumerable<AlbumDto>>.Ok(albums));
    }

    /// <summary>
    /// 创建相册
    /// </summary>
    private static async Task<IResult> CreateAlbum(
        [FromBody] CreateAlbumRequest request,
        IMediaService mediaService)
    {
        var album = await mediaService.CreateAlbumAsync(request.Name, request.PhotoIds);
        return Results.Created($"/api/v1/media/albums/{album.Id}", ApiResponse<AlbumDto>.Ok(album));
    }

    /// <summary>
    /// 删除相册（不删照片文件）
    /// </summary>
    private static async Task<IResult> DeleteAlbum(
        string id,
        IMediaService mediaService)
    {
        try
        {
            await mediaService.DeleteAlbumAsync(id);
            return Results.Ok(ApiResponse<object>.Ok(null, "相册已删除"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail("ALBUM_NOT_FOUND", ex.Message));
        }
    }


    /// <summary>
    /// 获取视频流
    /// </summary>
    private static async Task<IResult> GetVideoStream(
        string fileId,
        HttpContext httpContext,
        IMediaService mediaService,
        IFileRepository fileRepository,
        CancellationToken ct)
    {
        // 解析 Range 请求头
        long? rangeStart = null;
        long? rangeEnd = null;
        
        var rangeHeader = httpContext.Request.Headers.Range.FirstOrDefault();
        if (!string.IsNullOrEmpty(rangeHeader) && rangeHeader.StartsWith("bytes="))
        {
            var range = rangeHeader["bytes=".Length..];
            var parts = range.Split('-');
            if (parts.Length >= 1 && long.TryParse(parts[0], out var start))
            {
                rangeStart = start;
            }
            if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]) && long.TryParse(parts[1], out var end))
            {
                rangeEnd = end;
            }
        }

        var stream = await mediaService.GetVideoStreamAsync(fileId, rangeStart, rangeEnd, ct);
        
        // 获取文件信息以设置正确的响应头
        var file = await fileRepository.GetByIdAsync(fileId);
        if (file == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("FILE_NOT_FOUND", "文件不存在"));
        }

        var contentType = file.MimeType ?? "video/mp4";
        var fileSize = file.Size;

        // 设置响应头
        httpContext.Response.Headers.AcceptRanges = "bytes";
        
        if (rangeStart.HasValue)
        {
            var actualEnd = rangeEnd ?? fileSize - 1;
            var contentLength = actualEnd - rangeStart.Value + 1;
            
            httpContext.Response.StatusCode = StatusCodes.Status206PartialContent;
            httpContext.Response.Headers.ContentRange = $"bytes {rangeStart.Value}-{actualEnd}/{fileSize}";
            httpContext.Response.ContentLength = contentLength;
        }
        else
        {
            httpContext.Response.ContentLength = fileSize;
        }

        return Results.Stream(stream, contentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// 语义搜索照片
    /// </summary>
    private static async Task<IResult> SemanticSearch(
        [FromBody] SemanticSearchRequest request,
        IMediaService mediaService,
        CancellationToken ct)
    {
        var photos = await mediaService.SemanticSearchAsync(request.Query, request.Limit, ct);
        return Results.Ok(ApiResponse<IEnumerable<PhotoDto>>.Ok(photos));
    }

    #region 媒体目录管理端点处理方法

    /// <summary>
    /// 获取媒体目录列表
    /// </summary>
    private static async Task<IResult> GetMediaDirectories(IMediaService mediaService)
    {
        var result = await mediaService.GetMediaDirectoriesAsync();
        return Results.Ok(ApiResponse<MediaDirectoriesResponse>.Ok(result));
    }

    /// <summary>
    /// 添加媒体目录
    /// </summary>
    private static async Task<IResult> AddMediaDirectory(
        [FromBody] AddMediaDirectoryRequest request,
        IMediaService mediaService)
    {
        try
        {
            var result = await mediaService.AddMediaDirectoryAsync(request);
            return Results.Created($"/api/v1/media/directories/{result.Id}", 
                ApiResponse<MediaDirectoryDto>.Ok(result, "媒体目录添加成功"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PATH", ex.Message));
        }
    }

    /// <summary>
    /// 更新媒体目录
    /// </summary>
    private static async Task<IResult> UpdateMediaDirectory(
        string id,
        [FromBody] UpdateMediaDirectoryRequest request,
        IMediaService mediaService)
    {
        try
        {
            var result = await mediaService.UpdateMediaDirectoryAsync(id, request);
            return Results.Ok(ApiResponse<MediaDirectoryDto>.Ok(result, "媒体目录更新成功"));
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("DIRECTORY_NOT_FOUND", "媒体目录不存在"));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PATH", ex.Message));
        }
    }

    /// <summary>
    /// 删除媒体目录
    /// </summary>
    private static async Task<IResult> DeleteMediaDirectory(
        string id,
        IMediaService mediaService)
    {
        try
        {
            await mediaService.DeleteMediaDirectoryAsync(id);
            return Results.Ok(ApiResponse<object>.Ok(null!, "媒体目录删除成功"));
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("DIRECTORY_NOT_FOUND", "媒体目录不存在"));
        }
    }

    /// <summary>
    /// 验证目录路径
    /// </summary>
    private static async Task<IResult> ValidateDirectoryPath(
        [FromBody] ValidatePathRequest request,
        IMediaService mediaService)
    {
        var (isValid, errorMessage) = await mediaService.ValidateDirectoryPathAsync(request.Path);
        return Results.Ok(ApiResponse<Core.DTOs.ValidatePathResponse>.Ok(
            new Core.DTOs.ValidatePathResponse(isValid, isValid, errorMessage)));
    }

    #endregion

    #region 媒体扫描端点处理方法

    /// <summary>
    /// 启动媒体扫描
    /// </summary>
    private static async Task<IResult> StartMediaScan(
        [FromBody] MediaScanRequest? request,
        IMediaService mediaService)
    {
        try
        {
            var result = await mediaService.StartScanAsync(request ?? new MediaScanRequest());
            return Results.Ok(ApiResponse<MediaScanStartResponse>.Ok(result, "扫描任务已启动"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SCAN_IN_PROGRESS", ex.Message));
        }
    }

    /// <summary>
    /// 获取扫描状态
    /// </summary>
    private static async Task<IResult> GetMediaScanStatus(
        string taskId,
        IMediaService mediaService)
    {
        try
        {
            var result = await mediaService.GetScanStatusAsync(taskId);
            return Results.Ok(ApiResponse<MediaScanStatusResponse>.Ok(result));
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("SCAN_TASK_NOT_FOUND", "扫描任务不存在"));
        }
    }

    #endregion

    #region 媒体分组端点处理方法

    /// <summary>
    /// 获取分组媒体列表
    /// </summary>
    private static async Task<IResult> GetGroupedMedia(
        [FromQuery] string groupBy = "date",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        IMediaService mediaService = default!)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await mediaService.GetGroupedMediaAsync(groupBy, page, pageSize);
        return Results.Ok(ApiResponse<GroupedMediaResponse>.Ok(result));
    }

    #endregion
}

/// <summary>
/// 创建相册请求
/// </summary>
public record CreateAlbumRequest(string Name, string[] PhotoIds);

/// <summary>
/// 语义搜索请求
/// </summary>
public record SemanticSearchRequest(string Query, int Limit = 20);

/// <summary>
/// 验证路径请求
/// </summary>
public record ValidatePathRequest(string Path);
