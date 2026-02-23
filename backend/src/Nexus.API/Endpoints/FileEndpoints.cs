using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 文件管理 API 端点
/// 提供文件的上传、下载、浏览、管理等功能
/// </summary>
public static class FileEndpoints
{
    /// <summary>
    /// 注册文件管理相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/files")
            .WithTags("文件管理")
            .WithDescription("文件上传、下载、浏览、管理相关接口")
            .RequireAuthorization();

        // GET /api/v1/files - 获取文件列表
        group.MapGet("/", GetFilesAsync)
            .WithName("GetFiles")
            .WithSummary("获取文件列表")
            .WithDescription("获取指定目录下的文件和文件夹列表，支持分页、排序、筛选")
            .Produces<ApiResponse<FileListResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

        // GET /api/v1/files/{id} - 获取单个文件信息
        group.MapGet("/{id}", GetFileByIdAsync)
            .WithName("GetFileById")
            .WithSummary("获取文件信息")
            .WithDescription("根据 ID 获取文件或文件夹的详细信息")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // POST /api/v1/files/upload - 普通上传
        group.MapPost("/upload", UploadFileAsync)
            .WithName("UploadFile")
            .WithSummary("上传文件")
            .WithDescription("上传单个文件（适用于小文件，建议 10MB 以下）")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status507InsufficientStorage)
            .DisableAntiforgery();

        // POST /api/v1/files/upload/chunk - 分片上传
        group.MapPost("/upload/chunk", UploadChunkAsync)
            .WithName("UploadChunk")
            .WithSummary("上传分片")
            .WithDescription("上传大文件的单个分片（适用于大文件，支持断点续传）")
            .Produces<ApiResponse<ChunkUploadResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .DisableAntiforgery();

        // POST /api/v1/files/upload/merge - 合并分片
        group.MapPost("/upload/merge", MergeChunksAsync)
            .WithName("MergeChunks")
            .WithSummary("合并分片")
            .WithDescription("合并已上传的所有分片，生成完整文件")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // GET /api/v1/files/{id}/download - 下载文件
        group.MapGet("/{id}/download", DownloadFileAsync)
            .WithName("DownloadFile")
            .WithSummary("下载文件")
            .WithDescription("下载指定文件，返回文件流")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // GET /api/v1/files/{id}/preview - 预览文件
        group.MapGet("/{id}/preview", PreviewFileAsync)
            .WithName("PreviewFile")
            .WithSummary("预览文件")
            .WithDescription("获取文件预览流，支持图片、视频、PDF 等格式的在线预览，支持 Range 请求用于视频播放")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status206PartialContent)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // GET /api/v1/files/{id}/thumbnail - 获取缩略图
        group.MapGet("/{id}/thumbnail", GetThumbnailAsync)
            .WithName("GetThumbnail")
            .WithSummary("获取缩略图")
            .WithDescription("获取图片文件的缩略图，支持自定义尺寸")
            .Produces(StatusCodes.Status200OK, contentType: "image/jpeg")
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/files/folder - 创建文件夹
        group.MapPost("/folder", CreateFolderAsync)
            .WithName("CreateFolder")
            .WithSummary("创建文件夹")
            .WithDescription("在指定目录下创建新文件夹")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // PUT /api/v1/files/{id}/rename - 重命名
        group.MapPut("/{id}/rename", RenameFileAsync)
            .WithName("RenameFile")
            .WithSummary("重命名文件/文件夹")
            .WithDescription("重命名指定的文件或文件夹")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // POST /api/v1/files/move - 移动文件
        group.MapPost("/move", MoveFilesAsync)
            .WithName("MoveFiles")
            .WithSummary("移动文件/文件夹")
            .WithDescription("将一个或多个文件/文件夹移动到目标目录")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/files/copy - 复制文件
        group.MapPost("/copy", CopyFilesAsync)
            .WithName("CopyFiles")
            .WithSummary("复制文件/文件夹")
            .WithDescription("将一个或多个文件/文件夹复制到目标目录")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status507InsufficientStorage);

        // DELETE /api/v1/files/{id} - 删除文件
        group.MapDelete("/{id}", DeleteFileAsync)
            .WithName("DeleteFile")
            .WithSummary("删除文件/文件夹")
            .WithDescription("删除指定的文件或文件夹（默认移动到回收站，可选永久删除）")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // DELETE /api/v1/files - 批量删除文件
        group.MapDelete("/", DeleteFilesAsync)
            .WithName("DeleteFiles")
            .WithSummary("批量删除文件/文件夹")
            .WithDescription("批量删除多个文件或文件夹")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        // POST /api/v1/files/{id}/share - 创建分享链接
        group.MapPost("/{id}/share", CreateShareLinkAsync)
            .WithName("CreateShareLink")
            .WithSummary("创建分享链接")
            .WithDescription("为指定文件创建分享链接，支持设置过期时间、密码、下载次数限制")
            .Produces<ApiResponse<ShareLinkDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // POST /api/v1/files/batch-download - 批量下载（ZIP 打包）
        group.MapPost("/batch-download", BatchDownloadAsync)
            .WithName("BatchDownload")
            .WithSummary("批量下载文件")
            .WithDescription("将多个文件打包为 ZIP 格式下载，保留原始目录结构")
            .Produces(StatusCodes.Status200OK, contentType: "application/zip")
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/files/batch-delete - 批量删除
        group.MapPost("/batch-delete", BatchDeleteAsync)
            .WithName("BatchDelete")
            .WithSummary("批量删除文件")
            .WithDescription("批量删除多个文件或文件夹，默认移动到回收站")
            .Produces<ApiResponse<BatchOperationResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/files/batch-move - 批量移动
        group.MapPost("/batch-move", BatchMoveAsync)
            .WithName("BatchMove")
            .WithSummary("批量移动文件")
            .WithDescription("批量移动多个文件或文件夹到目标目录")
            .Produces<ApiResponse<BatchOperationResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // POST /api/v1/files/batch-copy - 批量复制
        group.MapPost("/batch-copy", BatchCopyAsync)
            .WithName("BatchCopy")
            .WithSummary("批量复制文件")
            .WithDescription("批量复制多个文件或文件夹到目标目录")
            .Produces<ApiResponse<BatchOperationResult>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status507InsufficientStorage);

        // POST /api/v1/files/sync - 启动文件同步
        group.MapPost("/sync", StartSyncAsync)
            .WithName("StartSync")
            .WithSummary("启动文件同步")
            .WithDescription("启动文件同步任务，将物理文件系统与数据库元数据进行同步")
            .Produces<ApiResponse<SyncStartResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // GET /api/v1/files/sync/status/{taskId} - 获取同步状态
        group.MapGet("/sync/status/{taskId}", GetSyncStatusAsync)
            .WithName("GetSyncStatus")
            .WithSummary("获取同步状态")
            .WithDescription("获取文件同步任务的当前状态和进度")
            .Produces<ApiResponse<SyncStatusResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // 回收站相关端点
        var recycleGroup = app.MapGroup("/api/v1/files/recycled")
            .WithTags("回收站")
            .WithDescription("回收站相关接口")
            .RequireAuthorization();

        // GET /api/v1/files/recycled - 获取回收站文件列表
        recycleGroup.MapGet("/", GetRecycledFilesAsync)
            .WithName("GetRecycledFiles")
            .WithSummary("获取回收站文件列表")
            .WithDescription("获取当前用户回收站中的文件列表")
            .Produces<ApiResponse<PagedResult<FileItemDto>>>(StatusCodes.Status200OK);

        // POST /api/v1/files/recycled/{id}/restore - 恢复文件
        recycleGroup.MapPost("/{id}/restore", RestoreFileAsync)
            .WithName("RestoreFile")
            .WithSummary("恢复文件")
            .WithDescription("从回收站恢复指定文件到原始位置")
            .Produces<ApiResponse<FileItemDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        // DELETE /api/v1/files/recycled - 清空回收站
        recycleGroup.MapDelete("/", EmptyRecycleBinAsync)
            .WithName("EmptyRecycleBin")
            .WithSummary("清空回收站")
            .WithDescription("永久删除回收站中的所有文件")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        return app;
    }

    #region 文件列表查询

    /// <summary>
    /// 获取文件列表
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.1: 返回指定目录下的文件和文件夹列表，包含名称、大小、类型、修改时间
    /// - 2.9: 支持列表视图和网格视图两种展示模式（前端实现）
    /// - 2.10: 支持按名称、大小、修改时间排序
    /// </remarks>
    private static async Task<IResult> GetFilesAsync(
        [AsParameters] GetFilesQueryParams queryParams,
        IFileService fileService,
        CancellationToken ct)
    {
        var request = new GetFilesRequest(
            queryParams.FolderId,
            queryParams.Search,
            queryParams.Type,
            queryParams.SortBy ?? "name",
            queryParams.SortOrder ?? "asc",
            queryParams.Page ?? 1,
            queryParams.PageSize ?? 20
        );

        var result = await fileService.GetFilesAsync(request, ct);
        return Results.Ok(ApiResponse<FileListResponse>.Ok(result, "获取文件列表成功"));
    }

    /// <summary>
    /// 获取单个文件信息
    /// </summary>
    private static async Task<IResult> GetFileByIdAsync(
        string id,
        IFileService fileService,
        CancellationToken ct)
    {
        var file = await fileService.GetFileByIdAsync(id, ct);
        if (file == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("FILE_NOT_FOUND", "文件不存在"));
        }

        return Results.Ok(ApiResponse<FileItemDto>.Ok(file, "获取文件信息成功"));
    }

    #endregion

    #region 文件上传

    /// <summary>
    /// 普通上传文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.2: 将文件保存到物理磁盘并在数据库中创建元数据记录
    /// </remarks>
    private static async Task<IResult> UploadFileAsync(
        HttpRequest request,
        IFileService fileService,
        CancellationToken ct,
        IMetricsService? metricsService = null)
    {
        // 检查是否有文件
        if (!request.HasFormContentType || request.Form.Files.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILE_REQUIRED", "请选择要上传的文件"));
        }

        var file = request.Form.Files[0];
        if (file.Length == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILE_EMPTY", "文件不能为空"));
        }

        // 获取目标文件夹 ID
        var folderId = request.Form["folderId"].FirstOrDefault();

        // 上传文件
        await using var stream = file.OpenReadStream();
        var result = await fileService.UploadAsync(stream, file.FileName, folderId);

        // 记录文件上传指标
        metricsService?.IncrementFileOperation("upload");

        return Results.Ok(ApiResponse<FileItemDto>.Ok(result, "文件上传成功"));
    }

    /// <summary>
    /// 分片上传
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.3: 支持分片上传和断点续传（大文件超过 10MB）
    /// </remarks>
    private static async Task<IResult> UploadChunkAsync(
        HttpRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        // 检查是否有文件
        if (!request.HasFormContentType || request.Form.Files.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("CHUNK_REQUIRED", "请提供分片数据"));
        }

        var chunk = request.Form.Files[0];
        
        // 解析分片参数
        if (!request.Form.TryGetValue("fileId", out var fileIdValue) || string.IsNullOrEmpty(fileIdValue))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILE_ID_REQUIRED", "缺少文件标识"));
        }

        if (!int.TryParse(request.Form["chunkIndex"], out var chunkIndex))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("CHUNK_INDEX_REQUIRED", "缺少分片索引"));
        }

        if (!int.TryParse(request.Form["totalChunks"], out var totalChunks))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("TOTAL_CHUNKS_REQUIRED", "缺少总分片数"));
        }

        if (!long.TryParse(request.Form["totalSize"], out var totalSize))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("TOTAL_SIZE_REQUIRED", "缺少文件总大小"));
        }

        var fileName = request.Form["fileName"].FirstOrDefault() ?? "unknown";
        var folderId = request.Form["folderId"].FirstOrDefault();

        // 创建分片上传请求
        await using var stream = chunk.OpenReadStream();
        var chunkRequest = new ChunkUploadRequest(
            fileIdValue!,
            chunkIndex,
            totalChunks,
            stream,
            fileName,
            totalSize,
            folderId
        );

        var result = await fileService.UploadChunkAsync(chunkRequest);
        return Results.Ok(ApiResponse<ChunkUploadResult>.Ok(result, "分片上传成功"));
    }

    /// <summary>
    /// 合并分片
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.3: 支持分片上传和断点续传
    /// </remarks>
    private static async Task<IResult> MergeChunksAsync(
        [FromBody] MergeChunksRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.FileId))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILE_ID_REQUIRED", "缺少文件标识"));
        }

        if (string.IsNullOrEmpty(request.FileName))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILE_NAME_REQUIRED", "缺少文件名"));
        }

        var result = await fileService.MergeChunksAsync(request);
        return Results.Ok(ApiResponse<FileItemDto>.Ok(result, "文件合并成功"));
    }

    #endregion

    #region 文件下载

    /// <summary>
    /// 下载文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.4: 返回文件流并设置正确的 Content-Disposition 头
    /// </remarks>
    private static async Task<IResult> DownloadFileAsync(
        string id,
        IFileService fileService,
        CancellationToken ct,
        IMetricsService? metricsService = null)
    {
        var result = await fileService.DownloadAsync(id);
        
        // 设置 Content-Disposition 头，支持中文文件名
        var encodedFileName = Uri.EscapeDataString(result.FileName);

        // 记录文件下载指标
        metricsService?.IncrementFileOperation("download");
        
        return Results.File(
            result.Stream,
            result.ContentType,
            result.FileName,
            enableRangeProcessing: true
        );
    }

    #endregion

    #region 文件预览

    /// <summary>
    /// 预览文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 2.1: 返回文件流用于预览
    /// - 需求 2.3: 支持视频播放控制（通过 Range 请求）
    /// - 需求 2.6: 显示加载进度（通过 Content-Length 头）
    /// </remarks>
    private static async Task<IResult> PreviewFileAsync(
        string id,
        HttpContext httpContext,
        IFileService fileService,
        CancellationToken ct)
    {
        try
        {
            var result = await fileService.GetPreviewAsync(id);
            
            // 设置响应头
            httpContext.Response.Headers.ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(result.FileName)}";
            httpContext.Response.Headers.AcceptRanges = "bytes";
            
            // 返回文件流，启用 Range 请求支持（用于视频播放）
            return Results.File(
                result.Stream,
                result.ContentType,
                enableRangeProcessing: result.SupportsRangeRequests
            );
        }
        catch (FileNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("FILE_NOT_FOUND", "文件不存在"));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("PREVIEW_NOT_SUPPORTED", ex.Message));
        }
    }

    /// <summary>
    /// 获取缩略图
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 2.2: 支持图片预览，返回缩略图用于快速加载
    /// </remarks>
    private static async Task<IResult> GetThumbnailAsync(
        string id,
        [FromQuery] int? width,
        [FromQuery] int? height,
        HttpContext httpContext,
        IFileService fileService,
        CancellationToken ct)
    {
        try
        {
            var result = await fileService.GetThumbnailAsync(id, width ?? 200, height ?? 200);

            // 缩略图内容不变，设置长缓存（7天）
            httpContext.Response.Headers.CacheControl = "public, max-age=604800, immutable";
            
            return Results.File(
                result.Stream,
                result.ContentType,
                enableRangeProcessing: false
            );
        }
        catch (FileNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("FILE_NOT_FOUND", "文件不存在"));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("THUMBNAIL_NOT_SUPPORTED", ex.Message));
        }
    }

    #endregion

    #region 文件夹操作

    /// <summary>
    /// 创建文件夹
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.5: 在物理磁盘创建目录并记录元数据
    /// </remarks>
    private static async Task<IResult> CreateFolderAsync(
        [FromBody] CreateFolderRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FOLDER_NAME_REQUIRED", "文件夹名称不能为空"));
        }

        var result = await fileService.CreateFolderAsync(request.Name, request.ParentId);
        return Results.Ok(ApiResponse<FileItemDto>.Ok(result, "文件夹创建成功"));
    }

    #endregion

    #region 重命名

    /// <summary>
    /// 重命名文件/文件夹
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.6: 同时更新物理文件名和数据库记录
    /// </remarks>
    private static async Task<IResult> RenameFileAsync(
        string id,
        [FromBody] RenameRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.NewName))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("NEW_NAME_REQUIRED", "新名称不能为空"));
        }

        var result = await fileService.RenameAsync(id, request.NewName);
        return Results.Ok(ApiResponse<FileItemDto>.Ok(result, "重命名成功"));
    }

    #endregion

    #region 移动和复制

    /// <summary>
    /// 移动文件/文件夹
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.7: 使用操作系统原生 API 执行移动操作
    /// </remarks>
    private static async Task<IResult> MoveFilesAsync(
        [FromBody] MoveFilesRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.ItemIds == null || request.ItemIds.Length == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("ITEMS_REQUIRED", "请选择要移动的文件"));
        }

        await fileService.MoveAsync(request.ItemIds, request.TargetFolderId);
        return Results.Ok(ApiResponse<object>.Ok(new { Count = request.ItemIds.Length }, "文件移动成功"));
    }

    /// <summary>
    /// 复制文件/文件夹
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 2.8: 使用操作系统原生 API 执行复制操作，支持进度回调
    /// </remarks>
    private static async Task<IResult> CopyFilesAsync(
        [FromBody] CopyFilesRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.ItemIds == null || request.ItemIds.Length == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("ITEMS_REQUIRED", "请选择要复制的文件"));
        }

        // 注意：进度回调可以通过 SignalR 实现实时推送
        await fileService.CopyAsync(request.ItemIds, request.TargetFolderId);
        return Results.Ok(ApiResponse<object>.Ok(new { Count = request.ItemIds.Length }, "文件复制成功"));
    }

    #endregion

    #region 删除

    /// <summary>
    /// 删除单个文件/文件夹
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 3.4: 将文件移动到操作系统回收站而非直接删除
    /// - 3.5: 永久删除时绕过回收站直接删除文件
    /// </remarks>
    private static async Task<IResult> DeleteFileAsync(
        string id,
        [FromQuery] bool permanent = false,
        IFileService fileService = null!,
        CancellationToken ct = default,
        IMetricsService? metricsService = null)
    {
        await fileService.DeleteAsync(id, permanent);

        // 记录文件删除指标
        metricsService?.IncrementFileOperation("delete");

        var message = permanent ? "文件已永久删除" : "文件已移动到回收站";
        return Results.Ok(ApiResponse<object>.Ok(new { }, message));
    }

    /// <summary>
    /// 批量删除文件/文件夹
    /// </summary>
    private static async Task<IResult> DeleteFilesAsync(
        [FromBody] DeleteFilesRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.ItemIds == null || request.ItemIds.Length == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("ITEMS_REQUIRED", "请选择要删除的文件"));
        }

        await fileService.DeleteManyAsync(request.ItemIds, request.Permanent);
        var message = request.Permanent ? "文件已永久删除" : "文件已移动到回收站";
        return Results.Ok(ApiResponse<object>.Ok(new { Count = request.ItemIds.Length }, message));
    }

    #endregion

    #region 分享

    /// <summary>
    /// 创建分享链接
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 5.1: 生成唯一的分享 Token 和访问 URL
    /// - 5.2: 支持设置过期时间
    /// - 5.3: 支持设置访问密码
    /// - 5.4: 支持设置最大下载次数
    /// </remarks>
    private static async Task<IResult> CreateShareLinkAsync(
        string id,
        [FromBody] CreateShareLinkRequest? request,
        IShareService shareService,
        CancellationToken ct)
    {
        var shareRequest = new CreateShareRequest(
            id,
            request?.ExpiresAt,
            request?.Password,
            request?.MaxDownloads
        );

        var result = await shareService.CreateShareLinkAsync(shareRequest);
        return Results.Ok(ApiResponse<ShareLinkDto>.Ok(result, "分享链接创建成功"));
    }

    #endregion

    #region 批量操作

    /// <summary>
    /// 批量下载文件（ZIP 打包）
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 7.8: 将选中文件打包为 ZIP 格式下载
    /// - 需求 7.9: 保留原始文件的目录结构
    /// </remarks>
    private static async Task<IResult> BatchDownloadAsync(
        [FromBody] BatchDownloadRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.FileIds == null || request.FileIds.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILES_REQUIRED", "请选择要下载的文件"));
        }

        try
        {
            var result = await fileService.BatchDownloadAsync(request.FileIds);
            
            return Results.File(
                result.Stream,
                result.ContentType,
                result.FileName,
                enableRangeProcessing: false
            );
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", ex.Message));
        }
    }

    /// <summary>
    /// 批量删除文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 7.7: 批量删除选中的文件，显示确认对话框
    /// - 默认移动到回收站而非永久删除
    /// </remarks>
    private static async Task<IResult> BatchDeleteAsync(
        [FromBody] BatchDeleteRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.FileIds == null || request.FileIds.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILES_REQUIRED", "请选择要删除的文件"));
        }

        try
        {
            var result = await fileService.BatchDeleteAsync(request.FileIds, request.Permanent);
            var message = request.Permanent 
                ? $"批量删除完成：成功 {result.SuccessCount} 个，失败 {result.FailureCount} 个" 
                : $"已移动到回收站：成功 {result.SuccessCount} 个，失败 {result.FailureCount} 个";
            
            return Results.Ok(ApiResponse<BatchOperationResult>.Ok(result, message));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", ex.Message));
        }
    }

    /// <summary>
    /// 批量移动文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 7.5: 批量复制选中文件到剪贴板
    /// - 需求 7.6: 批量剪切选中文件
    /// - 验证目标目录权限
    /// </remarks>
    private static async Task<IResult> BatchMoveAsync(
        [FromBody] BatchMoveRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.FileIds == null || request.FileIds.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILES_REQUIRED", "请选择要移动的文件"));
        }

        try
        {
            var result = await fileService.BatchMoveAsync(request.FileIds, request.TargetFolderId);
            var message = $"批量移动完成：成功 {result.SuccessCount} 个，失败 {result.FailureCount} 个";
            
            return Results.Ok(ApiResponse<BatchOperationResult>.Ok(result, message));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("OPERATION_FAILED", ex.Message));
        }
    }

    /// <summary>
    /// 批量复制文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 7.5: 批量复制选中文件
    /// - 验证目标目录权限
    /// - 检查存储配额
    /// </remarks>
    private static async Task<IResult> BatchCopyAsync(
        [FromBody] BatchCopyRequest request,
        IFileService fileService,
        CancellationToken ct)
    {
        if (request.FileIds == null || request.FileIds.Count == 0)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("FILES_REQUIRED", "请选择要复制的文件"));
        }

        try
        {
            var result = await fileService.BatchCopyAsync(request.FileIds, request.TargetFolderId);
            var message = $"批量复制完成：成功 {result.SuccessCount} 个，失败 {result.FailureCount} 个";
            
            return Results.Ok(ApiResponse<BatchOperationResult>.Ok(result, message));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REQUEST", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("OPERATION_FAILED", ex.Message));
        }
        catch (Nexus.Core.Exceptions.QuotaExceededException)
        {
            return Results.StatusCode(StatusCodes.Status507InsufficientStorage);
        }
    }

    #endregion

    #region 文件同步

    /// <summary>
    /// 启动文件同步
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 5.2: 扫描当前目录下的所有物理文件
    /// - 需求 5.3: 将物理存在但数据库不存在的文件添加到数据库
    /// - 需求 5.4: 从数据库中移除物理已删除的记录
    /// - 需求 5.5: 更新文件属性变化的元数据
    /// </remarks>
    private static async Task<IResult> StartSyncAsync(
        [FromBody] SyncRequest? request,
        IFileSyncService fileSyncService,
        CancellationToken ct)
    {
        try
        {
            var syncRequest = request ?? new SyncRequest();
            var result = await fileSyncService.StartSyncAsync(syncRequest);
            return Results.Ok(ApiResponse<SyncStartResponse>.Ok(result, "同步任务已启动"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("SYNC_IN_PROGRESS", ex.Message));
        }
    }

    /// <summary>
    /// 获取同步任务状态
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 需求 5.6: 显示同步进度和状态
    /// - 需求 5.7: 显示同步结果摘要
    /// </remarks>
    private static async Task<IResult> GetSyncStatusAsync(
        string taskId,
        IFileSyncService fileSyncService,
        CancellationToken ct)
    {
        try
        {
            var result = await fileSyncService.GetSyncStatusAsync(taskId);
            return Results.Ok(ApiResponse<SyncStatusResponse>.Ok(result, "获取同步状态成功"));
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(ApiResponse<object>.Fail("SYNC_TASK_NOT_FOUND", "同步任务不存在"));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
    }

    #endregion

    #region 回收站

    /// <summary>
    /// 获取回收站文件列表
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.2: 返回已删除文件列表，包含原始路径、删除时间、剩余保留天数
    /// </remarks>
    private static async Task<IResult> GetRecycledFilesAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        IFileService fileService = null!,
        CancellationToken ct = default)
    {
        var result = await fileService.GetRecycledFilesAsync(page, pageSize);
        return Results.Ok(ApiResponse<PagedResult<FileItemDto>>.Ok(result, "获取回收站文件列表成功"));
    }

    /// <summary>
    /// 从回收站恢复文件
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.3: 将文件从回收站恢复到原始位置
    /// </remarks>
    private static async Task<IResult> RestoreFileAsync(
        string id,
        IFileService fileService,
        CancellationToken ct)
    {
        var result = await fileService.RestoreFromRecycleBinAsync(id);
        return Results.Ok(ApiResponse<FileItemDto>.Ok(result, "文件恢复成功"));
    }

    /// <summary>
    /// 清空回收站
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.5: 永久删除回收站中的所有文件
    /// </remarks>
    private static async Task<IResult> EmptyRecycleBinAsync(
        IFileService fileService,
        CancellationToken ct)
    {
        await fileService.EmptyRecycleBinAsync();
        return Results.Ok(ApiResponse<object>.Ok(new { }, "回收站已清空"));
    }

    #endregion
}

#region 请求/响应模型

/// <summary>
/// 获取文件列表查询参数
/// </summary>
public record GetFilesQueryParams(
    /// <summary>
    /// 文件夹 ID（为空表示根目录）
    /// </summary>
    [FromQuery] string? FolderId = null,
    
    /// <summary>
    /// 搜索关键词
    /// </summary>
    [FromQuery] string? Search = null,
    
    /// <summary>
    /// 文件类型筛选（file/folder/image/video/audio/document）
    /// </summary>
    [FromQuery] string? Type = null,
    
    /// <summary>
    /// 排序字段（name/size/createdAt/updatedAt）
    /// </summary>
    [FromQuery] string? SortBy = "name",
    
    /// <summary>
    /// 排序方向（asc/desc）
    /// </summary>
    [FromQuery] string? SortOrder = "asc",
    
    /// <summary>
    /// 页码（从 1 开始）
    /// </summary>
    [FromQuery] int? Page = 1,
    
    /// <summary>
    /// 每页数量
    /// </summary>
    [FromQuery] int? PageSize = 20
);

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

/// <summary>
/// 批量删除文件请求
/// </summary>
public record DeleteFilesRequest(
    /// <summary>
    /// 要删除的文件/文件夹 ID 数组
    /// </summary>
    string[] ItemIds,
    
    /// <summary>
    /// 是否永久删除（默认移动到回收站）
    /// </summary>
    bool Permanent = false
);

/// <summary>
/// 创建分享链接请求
/// </summary>
public record CreateShareLinkRequest(
    /// <summary>
    /// 过期时间（可选）
    /// </summary>
    DateTime? ExpiresAt = null,
    
    /// <summary>
    /// 访问密码（可选）
    /// </summary>
    string? Password = null,
    
    /// <summary>
    /// 最大下载次数（可选）
    /// </summary>
    int? MaxDownloads = null
);

#endregion
