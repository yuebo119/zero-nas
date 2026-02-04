using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Jobs;
using Nexus.Shared.Constants;

namespace Nexus.API.Endpoints;

/// <summary>
/// AI 相册 API 端点
/// </summary>
public static class AIEndpoints
{
    public static void MapAIEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/ai")
            .WithTags("AI 智能相册")
            .RequireAuthorization();

        // 获取识别的人物列表
        group.MapGet("/persons", GetPersonsAsync)
            .WithName("GetPersons")
            .WithSummary("获取识别的人物列表");

        // 获取人物详情
        group.MapGet("/persons/{id}", GetPersonByIdAsync)
            .WithName("GetPersonById")
            .WithSummary("获取人物详情");

        // 命名人物
        group.MapPut("/persons/{id}/name", NamePersonAsync)
            .WithName("NamePerson")
            .WithSummary("为人物命名");

        // 获取人物的所有照片
        group.MapGet("/persons/{id}/photos", GetPersonPhotosAsync)
            .WithName("GetPersonPhotos")
            .WithSummary("获取人物的所有照片");

        // 合并人物
        group.MapPost("/persons/merge", MergePersonsAsync)
            .WithName("MergePersons")
            .WithSummary("合并多个人物");

        // 语义搜索照片
        group.MapPost("/photos/search", SemanticSearchAsync)
            .WithName("SemanticSearch")
            .WithSummary("语义搜索照片");

        // 获取 AI 处理状态
        group.MapGet("/status", GetAIStatusAsync)
            .WithName("GetAIStatus")
            .WithSummary("获取 AI 处理状态");

        // 触发照片处理
        group.MapPost("/process/{fileId}", ProcessPhotoAsync)
            .WithName("ProcessPhoto")
            .WithSummary("触发单张照片的 AI 处理");

        // 批量处理未处理的照片
        group.MapPost("/process/batch", ProcessBatchAsync)
            .WithName("ProcessBatch")
            .WithSummary("批量处理未处理的照片");

        // 重新聚类人脸
        group.MapPost("/recluster", ReclusterFacesAsync)
            .WithName("ReclusterFaces")
            .WithSummary("重新聚类所有人脸");

        // 获取照片的 AI 信息
        group.MapGet("/photos/{fileId}/info", GetPhotoAIInfoAsync)
            .WithName("GetPhotoAIInfo")
            .WithSummary("获取照片的 AI 分析信息");

        // 获取模型状态
        group.MapGet("/models/status", GetModelStatusAsync)
            .WithName("GetModelStatus")
            .WithSummary("获取 AI 模型加载状态");

        // 下载所有模型
        group.MapPost("/models/download", DownloadModelsAsync)
            .WithName("DownloadModels")
            .WithSummary("下载所有 AI 模型文件");

        // 下载单个模型
        group.MapPost("/models/download/{modelKey}", DownloadSingleModelAsync)
            .WithName("DownloadSingleModel")
            .WithSummary("下载单个 AI 模型文件");

        // 获取所有模型下载进度
        group.MapGet("/models/download/progress", GetAllDownloadProgressAsync)
            .WithName("GetAllDownloadProgress")
            .WithSummary("获取所有模型下载进度");

        // 获取单个模型下载进度
        group.MapGet("/models/download/progress/{modelKey}", GetSingleDownloadProgressAsync)
            .WithName("GetSingleDownloadProgress")
            .WithSummary("获取单个模型下载进度");

        // 重置下载状态
        group.MapPost("/models/download/reset", ResetDownloadProgressAsync)
            .WithName("ResetDownloadProgress")
            .WithSummary("重置模型下载状态");

        // 重新加载 AI 模型
        group.MapPost("/models/reload", ReloadModelsAsync)
            .WithName("ReloadModels")
            .WithSummary("重新加载 AI 模型");

        // 重置照片 AI 处理状态
        group.MapPost("/photos/reset", ResetPhotosAIStatusAsync)
            .WithName("ResetPhotosAIStatus")
            .WithSummary("重置照片的 AI 处理状态，使其可以重新被 AI 处理");
    }

    /// <summary>
    /// 获取识别的人物列表
    /// </summary>
    private static async Task<IResult> GetPersonsAsync(
        HttpContext context,
        AppDbContext dbContext,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var query = dbContext.Persons
            .Where(p => p.OwnerId == userId)
            .OrderByDescending(p => p.UpdatedAt);

        var total = await query.CountAsync();
        
        var persons = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PersonDto(
                p.Id,
                p.Name,
                p.CoverPhotoId != null ? $"/api/v1/files/{p.CoverPhotoId}/thumbnail" : null,
                dbContext.Faces.Count(f => f.PersonId == p.Id),
                p.CreatedAt
            ))
            .ToListAsync();

        return Results.Ok(new
        {
            Success = true,
            Data = new
            {
                Items = persons,
                Pagination = new
                {
                    Page = page,
                    PageSize = pageSize,
                    Total = total,
                    TotalPages = (int)Math.Ceiling((double)total / pageSize)
                }
            }
        });
    }

    /// <summary>
    /// 获取人物详情
    /// </summary>
    private static async Task<IResult> GetPersonByIdAsync(
        string id,
        HttpContext context,
        AppDbContext dbContext)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await dbContext.Persons
            .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        var photoCount = await dbContext.Faces
            .Where(f => f.PersonId == id)
            .Select(f => f.PhotoId)
            .Distinct()
            .CountAsync();

        return Results.Ok(new
        {
            Success = true,
            Data = new PersonDto(
                person.Id,
                person.Name,
                person.CoverPhotoId != null ? $"/api/v1/files/{person.CoverPhotoId}/thumbnail" : null,
                photoCount,
                person.CreatedAt
            )
        });
    }

    /// <summary>
    /// 为人物命名
    /// </summary>
    private static async Task<IResult> NamePersonAsync(
        string id,
        [FromBody] NamePersonRequest request,
        HttpContext context,
        AppDbContext dbContext)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await dbContext.Persons
            .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        person.Name = request.Name;
        person.UpdatedAt = DateTime.UtcNow;
        
        await dbContext.SaveChangesAsync();

        return Results.Ok(new { Success = true, Message = "人物命名成功" });
    }

    /// <summary>
    /// 获取人物的所有照片
    /// </summary>
    private static async Task<IResult> GetPersonPhotosAsync(
        string id,
        HttpContext context,
        AppDbContext dbContext,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await dbContext.Persons
            .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        // 获取该人物出现的所有照片
        var photoIds = await dbContext.Faces
            .Where(f => f.PersonId == id)
            .Select(f => f.PhotoId)
            .Distinct()
            .ToListAsync();

        var total = photoIds.Count;

        var photos = await dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => photoIds.Contains(f.Id) && !f.IsDeleted)
            .OrderByDescending(f => f.MediaMetadata != null ? f.MediaMetadata.TakenAt : f.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new PhotoDto(
                f.Id,
                f.Name,
                $"/api/v1/files/{f.Id}/thumbnail",
                $"/api/v1/files/{f.Id}/download",
                f.MediaMetadata != null ? f.MediaMetadata.Width ?? 0 : 0,
                f.MediaMetadata != null ? f.MediaMetadata.Height ?? 0 : 0,
                f.MediaMetadata != null ? f.MediaMetadata.TakenAt : f.CreatedAt,
                f.MediaMetadata != null ? f.MediaMetadata.Location : null,
                Array.Empty<string>()
            ))
            .ToListAsync();

        return Results.Ok(new
        {
            Success = true,
            Data = new
            {
                Person = new PersonDto(
                    person.Id,
                    person.Name,
                    person.CoverPhotoId != null ? $"/api/v1/files/{person.CoverPhotoId}/thumbnail" : null,
                    total,
                    person.CreatedAt
                ),
                Photos = photos,
                Pagination = new
                {
                    Page = page,
                    PageSize = pageSize,
                    Total = total,
                    TotalPages = (int)Math.Ceiling((double)total / pageSize)
                }
            }
        });
    }

    /// <summary>
    /// 合并人物
    /// </summary>
    private static async Task<IResult> MergePersonsAsync(
        [FromBody] MergePersonsRequest request,
        HttpContext context,
        AppDbContext dbContext)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (request.PersonIds.Length < 2)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "INVALID_REQUEST", Message = "至少需要选择两个人物进行合并" } });
        }

        // 验证所有人物都属于当前用户
        var persons = await dbContext.Persons
            .Where(p => request.PersonIds.Contains(p.Id) && p.OwnerId == userId)
            .ToListAsync();

        if (persons.Count != request.PersonIds.Length)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "INVALID_PERSONS", Message = "部分人物不存在或无权访问" } });
        }

        // 选择第一个作为主人物
        var mainPerson = persons.First();
        var otherPersonIds = request.PersonIds.Skip(1).ToArray();

        // 将其他人物的人脸关联到主人物
        var facesToUpdate = await dbContext.Faces
            .Where(f => otherPersonIds.Contains(f.PersonId!))
            .ToListAsync();

        foreach (var face in facesToUpdate)
        {
            face.PersonId = mainPerson.Id;
        }

        // 删除其他人物
        var personsToDelete = persons.Skip(1).ToList();
        dbContext.Persons.RemoveRange(personsToDelete);

        // 更新主人物名称（如果提供）
        if (!string.IsNullOrEmpty(request.Name))
        {
            mainPerson.Name = request.Name;
        }
        mainPerson.UpdatedAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync();

        return Results.Ok(new { Success = true, Message = "人物合并成功", Data = new { MergedPersonId = mainPerson.Id } });
    }

    /// <summary>
    /// 语义搜索照片
    /// </summary>
    private static async Task<IResult> SemanticSearchAsync(
        [FromBody] SemanticSearchRequest request,
        HttpContext context,
        AppDbContext dbContext,
        IAIService aiService,
        OnnxModelManager modelManager)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (!modelManager.IsSemanticSearchAvailable)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "AI_NOT_AVAILABLE", Message = "语义搜索功能不可用，请确保 CLIP 模型已加载" } });
        }

        // 获取用户所有照片的嵌入向量
        var embeddings = await dbContext.ImageEmbeddings
            .Include(e => e.File)
            .ThenInclude(f => f.MediaMetadata)
            .Where(e => e.File.OwnerId == userId && !e.File.IsDeleted)
            .ToListAsync();

        if (embeddings.Count == 0)
        {
            return Results.Ok(new { Success = true, Data = new List<SemanticSearchResultDto>() });
        }

        // 获取查询文本的嵌入向量
        // 注意：这里需要 CLIP 文本编码器，简化实现使用关键词匹配
        var results = new List<SemanticSearchResultDto>();
        
        // 简化实现：基于标签匹配
        var matchingPhotos = await dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId && 
                       !f.IsDeleted && 
                       f.MediaMetadata != null &&
                       f.MediaMetadata.Tags != null &&
                       f.MediaMetadata.Tags.Contains(request.Query))
            .Take(request.Limit)
            .Select(f => new SemanticSearchResultDto(
                f.Id,
                f.Name,
                $"/api/v1/files/{f.Id}/thumbnail",
                1.0f,
                f.MediaMetadata!.TakenAt ?? f.CreatedAt
            ))
            .ToListAsync();

        return Results.Ok(new { Success = true, Data = matchingPhotos });
    }

    /// <summary>
    /// 获取 AI 处理状态
    /// </summary>
    private static async Task<IResult> GetAIStatusAsync(
        HttpContext context,
        AppDbContext dbContext,
        OnnxModelManager modelManager)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var totalPhotos = await dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId && 
                       !f.IsDeleted && 
                       f.MediaMetadata != null && 
                       f.MediaMetadata.Type == MediaType.Photo)
            .CountAsync();

        var processedPhotos = await dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .Where(f => f.OwnerId == userId && 
                       !f.IsDeleted && 
                       f.MediaMetadata != null && 
                       f.MediaMetadata.Type == MediaType.Photo &&
                       f.MediaMetadata.IsProcessed)
            .CountAsync();

        var detectedFaces = await dbContext.Faces
            .Include(f => f.Photo)
            .Where(f => f.Photo.OwnerId == userId)
            .CountAsync();

        var identifiedPersons = await dbContext.Persons
            .Where(p => p.OwnerId == userId)
            .CountAsync();

        return Results.Ok(new
        {
            Success = true,
            Data = new AIProcessingStatusDto(
                totalPhotos,
                processedPhotos,
                totalPhotos - processedPhotos,
                detectedFaces,
                identifiedPersons,
                false // 可以通过后台任务状态判断
            )
        });
    }

    /// <summary>
    /// 触发单张照片的 AI 处理
    /// </summary>
    private static async Task<IResult> ProcessPhotoAsync(
        string fileId,
        HttpContext context,
        AppDbContext dbContext,
        IAIService aiService)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var file = await dbContext.FileItems
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);

        if (file == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "FILE_NOT_FOUND", Message = "文件不存在" } });
        }

        await aiService.ProcessNewPhotoAsync(fileId);

        return Results.Ok(new { Success = true, Message = "照片处理已触发" });
    }

    /// <summary>
    /// 批量处理未处理的照片
    /// </summary>
    private static async Task<IResult> ProcessBatchAsync(
        HttpContext context,
        PhotoProcessingJob processingJob,
        [FromQuery] int batchSize = 10)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await processingJob.ProcessPendingPhotosAsync(batchSize);

        return Results.Ok(new { Success = true, Message = "批量处理已触发" });
    }

    /// <summary>
    /// 重新聚类人脸
    /// </summary>
    private static async Task<IResult> ReclusterFacesAsync(
        HttpContext context,
        PhotoProcessingJob processingJob)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await processingJob.ReclusterFacesAsync(userId);

        return Results.Ok(new { Success = true, Message = "人脸重新聚类已完成" });
    }

    /// <summary>
    /// 获取照片的 AI 分析信息
    /// </summary>
    private static async Task<IResult> GetPhotoAIInfoAsync(
        string fileId,
        HttpContext context,
        AppDbContext dbContext)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var file = await dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == userId && !f.IsDeleted);

        if (file == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "FILE_NOT_FOUND", Message = "文件不存在" } });
        }

        var faces = await dbContext.Faces
            .Where(f => f.PhotoId == fileId)
            .Select(f => new FaceInfoDto(
                f.Id,
                f.PhotoId,
                f.X,
                f.Y,
                f.Width,
                f.Height,
                f.Confidence,
                f.PersonId
            ))
            .ToListAsync();

        var tags = new List<ImageTagDto>();
        if (file.MediaMetadata?.Tags != null)
        {
            var tagArray = JsonSerializer.Deserialize<string[]>(file.MediaMetadata.Tags);
            if (tagArray != null)
            {
                tags = tagArray.Select(t => new ImageTagDto(t, 1.0f)).ToList();
            }
        }

        return Results.Ok(new
        {
            Success = true,
            Data = new PhotoAIInfoDto(
                fileId,
                faces,
                tags,
                file.MediaMetadata?.IsProcessed ?? false
            )
        });
    }

    /// <summary>
    /// 获取 AI 模型加载状态
    /// </summary>
    private static IResult GetModelStatusAsync(OnnxModelManager modelManager)
    {
        return Results.Ok(new
        {
            Success = true,
            Data = new
            {
                IsInitialized = modelManager.IsInitialized,
                Models = modelManager.GetModelStatus(),
                ModelsPath = modelManager.ModelsPath
            }
        });
    }

    /// <summary>
    /// 模型下载进度存储（每个模型单独存储）
    /// </summary>
    private static readonly Dictionary<string, SingleModelDownloadProgress> _modelDownloadProgress = new();
    private static readonly object _progressLock = new();

    /// <summary>
    /// 模型配置信息（每个模型最多 5 个备选下载源）
    /// </summary>
    private static readonly Dictionary<string, ModelDownloadInfo> _modelConfigs = new()
    {
        // 人脸检测模型 - YOLOv8n-face (~6MB)
        ["faceDetection"] = new ModelDownloadInfo("yolov8n-face.onnx", "人脸检测模型", [
            "https://github.com/lindevs/yolov8-face/releases/download/v1.0.1/yolov8n-face-lindevs.onnx",
            "https://github.com/lindevs/yolov8-face/releases/download/v1.0.0/yolov8n-face-lindevs.onnx",
            "https://huggingface.co/deepghs/yolo-face/resolve/main/yolov8n-face/model.onnx",
            "https://huggingface.co/fofr/comfyui/resolve/main/insightface/models/buffalo_l/det_10g.onnx",
            "https://huggingface.co/uwg/upscaler/resolve/main/Face_Restore/FaceFusion/retinaface_10g.onnx"
        ]),
        // 人脸识别模型 - ArcFace ResNet100 (~249MB)
        ["faceRecognition"] = new ModelDownloadInfo("arcface.onnx", "人脸识别模型", [
            "https://huggingface.co/onnxmodelzoo/arcfaceresnet100-8/resolve/main/arcfaceresnet100-8.onnx",
            "https://github.com/onnx/models/raw/main/validated/vision/body_analysis/arcface/model/arcfaceresnet100-8.onnx",
            "https://huggingface.co/garavv/arcface-onnx/resolve/main/arcface.onnx",
            "https://huggingface.co/immich-app/buffalo_l_batch/resolve/main/recognition/model.onnx",
            "https://huggingface.co/mertguvencli/comfyui/resolve/main/insightface/models/buffalo_l/w600k_r50.onnx"
        ]),
        // CLIP 图像编码器 (~350MB)
        ["clipImage"] = new ModelDownloadInfo("clip-vit-base-patch32-image.onnx", "CLIP图像编码器", [
            "https://huggingface.co/immich-app/ViT-B-32__openai/resolve/main/visual/model.onnx",
            "https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/main/onnx/vision_model.onnx",
            "https://huggingface.co/chflame163/ComfyUI_LayerStyle/resolve/main/ComfyUI/models/yolo-world/clip/ViT-B-32/visual.onnx",
            "https://huggingface.co/Qdrant/clip-ViT-B-32-vision/resolve/main/model.onnx",
            "https://huggingface.co/canavar/clip-ViT-B-32-multilingual-v1-ONNX/resolve/main/model.onnx"
        ]),
        // CLIP 文本编码器 (~250MB)
        ["clipText"] = new ModelDownloadInfo("clip-vit-base-patch32-text.onnx", "CLIP文本编码器", [
            "https://huggingface.co/immich-app/ViT-B-32__openai/resolve/main/textual/model.onnx",
            "https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/main/onnx/text_model.onnx",
            "https://huggingface.co/Qdrant/clip-ViT-B-32-text/resolve/main/model.onnx",
            "https://huggingface.co/chflame163/ComfyUI_LayerStyle/resolve/main/ComfyUI/models/yolo-world/clip/ViT-B-32/textual.onnx",
            "https://huggingface.co/canavar/clip-ViT-B-32-multilingual-v1-ONNX/resolve/main/model.onnx"
        ])
    };

    /// <summary>
    /// 下载所有 AI 模型
    /// </summary>
    private static async Task<IResult> DownloadModelsAsync(
        HttpContext context,
        OnnxModelManager modelManager,
        ILogger<OnnxModelManager> logger)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 启动所有模型的下载
        foreach (var modelKey in _modelConfigs.Keys)
        {
            _ = StartSingleModelDownloadAsync(modelKey, modelManager, logger);
        }

        return Results.Ok(new { Success = true, Message = "所有模型下载已开始" });
    }

    /// <summary>
    /// 下载单个 AI 模型
    /// </summary>
    private static async Task<IResult> DownloadSingleModelAsync(
        string modelKey,
        HttpContext context,
        OnnxModelManager modelManager,
        ILogger<OnnxModelManager> logger)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        if (!_modelConfigs.ContainsKey(modelKey))
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "INVALID_MODEL", Message = $"未知的模型: {modelKey}" } });
        }

        lock (_progressLock)
        {
            if (_modelDownloadProgress.TryGetValue(modelKey, out var existing) && existing.IsDownloading)
            {
                return Results.BadRequest(new { Success = false, Error = new { Code = "DOWNLOAD_IN_PROGRESS", Message = $"{_modelConfigs[modelKey].DisplayName} 正在下载中" } });
            }
        }

        _ = StartSingleModelDownloadAsync(modelKey, modelManager, logger);

        return Results.Ok(new { Success = true, Message = $"{_modelConfigs[modelKey].DisplayName} 下载已开始" });
    }

    /// <summary>
    /// 启动单个模型下载任务
    /// </summary>
    private static async Task StartSingleModelDownloadAsync(string modelKey, OnnxModelManager modelManager, ILogger logger)
    {
        if (!_modelConfigs.TryGetValue(modelKey, out var modelConfig)) return;

        lock (_progressLock)
        {
            if (_modelDownloadProgress.TryGetValue(modelKey, out var existing) && existing.IsDownloading) return;
            _modelDownloadProgress[modelKey] = new SingleModelDownloadProgress
            {
                ModelKey = modelKey, ModelName = modelConfig.DisplayName, IsDownloading = true,
                Progress = 0, Message = "准备下载..."
            };
        }

        await Task.Run(async () =>
        {
            try
            {
                var modelsPath = modelManager.ModelsPath;
                Directory.CreateDirectory(modelsPath);
                var filePath = Path.Combine(modelsPath, modelConfig.FileName);
                var tempFilePath = filePath + ".downloading";

                if (File.Exists(filePath))
                {
                    UpdateSingleProgress(modelKey, modelConfig.DisplayName, 100, "已存在", false);
                    return;
                }

                var downloadSuccess = false;
                Exception? lastException = null;

                for (int urlIndex = 0; urlIndex < modelConfig.DownloadUrls.Length && !downloadSuccess; urlIndex++)
                {
                    var downloadUrl = modelConfig.DownloadUrls[urlIndex];
                    var sourceIndex = urlIndex + 1;
                    var sourceLabel = sourceIndex == 1 ? "主源" : $"备选源{sourceIndex - 1}";

                    const int maxRetries = 3;
                    for (int retry = 0; retry < maxRetries && !downloadSuccess; retry++)
                    {
                        try
                        {
                            using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                            httpClient.DefaultRequestHeaders.Add("User-Agent", "NexusNAS/1.0");

                            long existingBytes = File.Exists(tempFilePath) ? new FileInfo(tempFilePath).Length : 0;
                            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
                            if (existingBytes > 0)
                                request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(existingBytes, null);

                            var retryInfo = retry > 0 ? $" (重试 {retry + 1}/{maxRetries})" : "";
                            UpdateSingleProgress(modelKey, modelConfig.DisplayName, existingBytes > 0 ? 1 : 0,
                                $"正在从{sourceLabel}下载{retryInfo}...", true, downloadUrl, sourceIndex);

                            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                            
                            if (response.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
                            {
                                if (File.Exists(tempFilePath)) File.Delete(tempFilePath);
                                existingBytes = 0;
                                using var newReq = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
                                using var newResp = await httpClient.SendAsync(newReq, HttpCompletionOption.ResponseHeadersRead);
                                newResp.EnsureSuccessStatusCode();
                                await DownloadToFileAsync(modelKey, modelConfig, newResp, tempFilePath, 0, sourceLabel, sourceIndex, downloadUrl);
                            }
                            else
                            {
                                response.EnsureSuccessStatusCode();
                                await DownloadToFileAsync(modelKey, modelConfig, response, tempFilePath, existingBytes, sourceLabel, sourceIndex, downloadUrl);
                            }

                            if (File.Exists(filePath)) File.Delete(filePath);
                            File.Move(tempFilePath, filePath);
                            UpdateSingleProgress(modelKey, modelConfig.DisplayName, 100, "下载完成", false, "", sourceIndex);
                            await modelManager.InitializeAsync();
                            downloadSuccess = true;
                        }
                        catch (Exception ex)
                        {
                            lastException = ex;
                            if (retry < maxRetries - 1)
                            {
                                UpdateSingleProgress(modelKey, modelConfig.DisplayName, -1,
                                    $"{sourceLabel}下载失败，正在重试 ({retry + 2}/{maxRetries})...", true, downloadUrl, sourceIndex, ex.Message);
                                await Task.Delay(2000);
                            }
                        }
                    }

                    if (!downloadSuccess && urlIndex < modelConfig.DownloadUrls.Length - 1)
                    {
                        if (File.Exists(tempFilePath)) try { File.Delete(tempFilePath); } catch { }
                        UpdateSingleProgress(modelKey, modelConfig.DisplayName, 0, "正在切换到备选源...", true, downloadUrl, sourceIndex);
                        await Task.Delay(1000);
                    }
                }

                if (!downloadSuccess)
                {
                    if (File.Exists(tempFilePath)) try { File.Delete(tempFilePath); } catch { }
                    UpdateSingleProgress(modelKey, modelConfig.DisplayName, -1, "所有下载源都失败", false, "", 0, lastException?.Message);
                }
            }
            catch (Exception ex)
            {
                UpdateSingleProgress(modelKey, modelConfig.DisplayName, -1, "下载出错", false, "", 0, ex.Message);
            }
        });
    }

    /// <summary>
    /// 下载内容到文件
    /// </summary>
    private static async Task DownloadToFileAsync(string modelKey, ModelDownloadInfo config, HttpResponseMessage response,
        string tempFilePath, long existingBytes, string sourceLabel, int sourceIndex, string downloadUrl)
    {
        var totalBytes = (response.Content.Headers.ContentLength ?? -1) + (response.StatusCode == System.Net.HttpStatusCode.PartialContent ? existingBytes : 0);
        var downloadedBytes = existingBytes;
        await using var contentStream = await response.Content.ReadAsStreamAsync();
        await using var fileStream = new FileStream(tempFilePath, existingBytes > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
        var buffer = new byte[8192];
        int bytesRead;
        var lastUpdate = DateTime.UtcNow;
        while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
            downloadedBytes += bytesRead;
            if (totalBytes > 0 && (DateTime.UtcNow - lastUpdate).TotalMilliseconds > 500)
            {
                var progress = (int)((downloadedBytes * 100) / totalBytes);
                UpdateSingleProgress(modelKey, config.DisplayName, progress,
                    $"正在从{sourceLabel}下载... {downloadedBytes / 1024 / 1024}MB / {totalBytes / 1024 / 1024}MB", true, downloadUrl, sourceIndex);
                lastUpdate = DateTime.UtcNow;
            }
        }
    }

    /// <summary>
    /// 更新单个模型下载进度
    /// </summary>
    private static void UpdateSingleProgress(string modelKey, string modelName, int progress, string message,
        bool isDownloading = true, string downloadUrl = "", int sourceIndex = 1, string? error = null)
    {
        lock (_progressLock)
        {
            _modelDownloadProgress[modelKey] = new SingleModelDownloadProgress
            {
                ModelKey = modelKey, ModelName = modelName, IsDownloading = isDownloading,
                Progress = progress, Message = message, DownloadUrl = downloadUrl,
                CurrentSourceIndex = sourceIndex, Error = error
            };
        }
    }

    /// <summary>
    /// 获取所有模型下载进度
    /// </summary>
    private static IResult GetAllDownloadProgressAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();

        lock (_progressLock)
        {
            var result = new Dictionary<string, SingleModelDownloadProgress>();
            foreach (var key in _modelConfigs.Keys)
            {
                result[key] = _modelDownloadProgress.TryGetValue(key, out var p) ? p :
                    new SingleModelDownloadProgress { ModelKey = key, ModelName = _modelConfigs[key].DisplayName };
            }
            return Results.Ok(new { Success = true, Data = result });
        }
    }

    /// <summary>
    /// 获取单个模型下载进度
    /// </summary>
    private static IResult GetSingleDownloadProgressAsync(string modelKey, HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();
        if (!_modelConfigs.ContainsKey(modelKey))
            return Results.BadRequest(new { Success = false, Error = new { Code = "INVALID_MODEL", Message = $"未知的模型: {modelKey}" } });

        lock (_progressLock)
        {
            var data = _modelDownloadProgress.TryGetValue(modelKey, out var p) ? p :
                new SingleModelDownloadProgress { ModelKey = modelKey, ModelName = _modelConfigs[modelKey].DisplayName };
            return Results.Ok(new { Success = true, Data = data });
        }
    }

    /// <summary>
    /// 重置下载状态
    /// </summary>
    private static IResult ResetDownloadProgressAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();
        lock (_progressLock) { _modelDownloadProgress.Clear(); }
        return Results.Ok(new { Success = true, Message = "下载状态已重置" });
    }

    /// <summary>
    /// 重新加载 AI 模型
    /// </summary>
    private static async Task<IResult> ReloadModelsAsync(
        HttpContext context,
        OnnxModelManager modelManager,
        ILogger<OnnxModelManager> logger)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            logger.LogInformation("用户 {UserId} 请求重新加载 AI 模型", userId);
            
            // 强制重新加载模型
            await modelManager.InitializeAsync(forceReload: true);
            
            // 获取加载后的状态
            var status = modelManager.GetModelStatus();
            var loadedCount = status.Values.Count(v => v);
            var totalCount = status.Count;
            
            if (loadedCount == 0)
            {
                return Results.Ok(new 
                { 
                    Success = false, 
                    Message = "没有找到可加载的模型文件，请先下载模型",
                    Data = new { LoadedCount = loadedCount, TotalCount = totalCount, Models = status }
                });
            }
            
            return Results.Ok(new 
            { 
                Success = true, 
                Message = $"AI 模型重新加载完成，已加载 {loadedCount}/{totalCount} 个模型",
                Data = new { LoadedCount = loadedCount, TotalCount = totalCount, Models = status }
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "重新加载 AI 模型失败");
            return Results.BadRequest(new 
            { 
                Success = false, 
                Error = new { Code = "RELOAD_FAILED", Message = $"重新加载失败: {ex.Message}" }
            });
        }
    }

    /// <summary>
    /// 重置照片的 AI 处理状态
    /// </summary>
    private static async Task<IResult> ResetPhotosAIStatusAsync(
        HttpContext context,
        AppDbContext dbContext,
        ILogger<OnnxModelManager> logger)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            logger.LogInformation("开始重置用户 {UserId} 的照片 AI 处理状态", userId);
            
            // 获取用户所有照片的 FileId
            var photoFileIds = await dbContext.FileItems
                .Where(f => f.OwnerId == userId && !f.IsDeleted)
                .Select(f => f.Id)
                .ToListAsync();

            // 直接查询并更新 MediaMetadata 表
            var mediaMetadataToReset = await dbContext.MediaMetadata
                .Where(m => photoFileIds.Contains(m.FileId) && m.Type == MediaType.Photo)
                .ToListAsync();

            logger.LogInformation("找到 {Count} 张照片的媒体元数据", mediaMetadataToReset.Count);

            var count = 0;
            foreach (var metadata in mediaMetadataToReset)
            {
                metadata.IsProcessed = false;
                metadata.Tags = null;
                metadata.Faces = null;
                // 显式标记为已修改
                dbContext.Entry(metadata).State = EntityState.Modified;
                count++;
            }

            logger.LogInformation("重置了 {Count} 张照片的 IsProcessed 状态", count);

            // 删除相关的人脸数据（使用 EF Core 批量删除）
            var facesToDelete = await dbContext.Faces
                .Include(f => f.Photo)
                .Where(f => f.Photo.OwnerId == userId)
                .ToListAsync();

            if (facesToDelete.Count > 0)
            {
                dbContext.Faces.RemoveRange(facesToDelete);
                logger.LogInformation("删除 {Count} 条人脸记录", facesToDelete.Count);
            }

            // 删除图像嵌入向量（使用 EF Core 批量删除）
            var embeddingsToDelete = await dbContext.ImageEmbeddings
                .Include(e => e.File)
                .Where(e => e.File.OwnerId == userId)
                .ToListAsync();

            if (embeddingsToDelete.Count > 0)
            {
                dbContext.ImageEmbeddings.RemoveRange(embeddingsToDelete);
                logger.LogInformation("删除 {Count} 条图像嵌入记录", embeddingsToDelete.Count);
            }

            // 删除用户的所有人物记录
            var personsToDelete = await dbContext.Persons
                .Where(p => p.OwnerId == userId)
                .ToListAsync();

            if (personsToDelete.Count > 0)
            {
                dbContext.Persons.RemoveRange(personsToDelete);
                logger.LogInformation("删除 {Count} 条人物记录", personsToDelete.Count);
            }

            await dbContext.SaveChangesAsync();

            logger.LogInformation("用户 {UserId} 重置了 {Count} 张照片的 AI 处理状态", userId, count);

            return Results.Ok(new 
            { 
                Success = true, 
                Message = $"已重置 {count} 张照片的 AI 处理状态，可以重新进行 AI 处理",
                Data = new { ResetCount = count }
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "重置照片 AI 状态失败");
            return Results.BadRequest(new 
            { 
                Success = false, 
                Error = new { Code = "RESET_FAILED", Message = $"重置失败: {ex.Message}" }
            });
        }
    }
}

/// <summary>
/// 单个模型下载进度
/// </summary>
public class SingleModelDownloadProgress
{
    public string ModelKey { get; set; } = "";
    public string ModelName { get; set; } = "";
    public bool IsDownloading { get; set; }
    public int Progress { get; set; }
    public string Message { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public int CurrentSourceIndex { get; set; } = 1;
    public string? Error { get; set; }
    public bool HasError => !string.IsNullOrEmpty(Error);
}

/// <summary>
/// 模型下载信息
/// </summary>
public record ModelDownloadInfo(string FileName, string DisplayName, string[] DownloadUrls)
{
    public string PrimaryUrl => DownloadUrls.Length > 0 ? DownloadUrls[0] : "";
}

/// <summary>
/// 合并人物请求
/// </summary>
public record MergePersonsRequest(string[] PersonIds, string? Name);
