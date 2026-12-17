using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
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
            .WithDescription("AI 人脸识别、语义搜索、模型管理和照片智能处理")
            .RequireAuthorization();

        // 获取识别的人物列表
        group.MapGet("/persons", GetPersonsAsync)
            .WithName("GetPersons")
            .WithSummary("获取识别的人物列表")
            .WithDescription("获取 AI 人脸识别聚类后的人物列表，支持分页");

        // 获取人物详情
        group.MapGet("/persons/{id}", GetPersonByIdAsync)
            .WithName("GetPersonById")
            .WithSummary("获取人物详情")
            .WithDescription("获取指定人物的详细信息，包括照片数量和封面");

        // 命名人物
        group.MapPut("/persons/{id}/name", NamePersonAsync)
            .WithName("NamePerson")
            .WithSummary("为人物命名")
            .WithDescription("为 AI 识别的人物设置或更新名称");

        // 获取人物的所有照片
        group.MapGet("/persons/{id}/photos", GetPersonPhotosAsync)
            .WithName("GetPersonPhotos")
            .WithSummary("获取人物的所有照片")
            .WithDescription("获取指定人物出现的所有照片列表，支持分页");

        // 合并人物
        group.MapPost("/persons/merge", MergePersonsAsync)
            .WithName("MergePersons")
            .WithSummary("合并多个人物")
            .WithDescription("将多个被误分为不同人的聚类合并为同一人物");

        // 语义搜索照片
        group.MapPost("/photos/search", SemanticSearchAsync)
            .WithName("SemanticSearch")
            .WithSummary("语义搜索照片")
            .WithDescription("使用自然语言描述搜索照片，基于 CLIP 语义向量匹配");

        // 获取 AI 处理状态
        group.MapGet("/status", GetAIStatusAsync)
            .WithName("GetAIStatus")
            .WithSummary("获取 AI 处理状态")
            .WithDescription("获取照片 AI 处理的总体进度和统计信息")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(10)));

        // 触发照片处理
        group.MapPost("/process/{fileId}", ProcessPhotoAsync)
            .WithName("ProcessPhoto")
            .WithSummary("触发单张照片的 AI 处理")
            .WithDescription("手动触发指定照片的人脸检测、标签提取和向量嵌入");

        // 批量处理未处理的照片
        group.MapPost("/process/batch", ProcessBatchAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("ProcessBatch")
            .WithSummary("批量处理未处理的照片")
            .WithDescription("批量触发所有未处理照片的 AI 分析任务");

        // 单张照片 OCR
        group.MapPost("/ocr/{fileId}", RunOcrAsync)
            .WithName("RunOcr")
            .WithSummary("触发单张照片的 OCR 文字识别")
            .WithDescription("识别照片中的文字（PP-OCRv6），结果写回媒体元数据并供全文检索");

        // 重新聚类人脸
        group.MapPost("/recluster", ReclusterFacesAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("ReclusterFaces")
            .WithSummary("重新聚类所有人脸")
            .WithDescription("对所有检测到的人脸重新执行聚类算法，更新人物分组");

        // 获取照片的 AI 信息
        group.MapGet("/photos/{fileId}/info", GetPhotoAIInfoAsync)
            .WithName("GetPhotoAIInfo")
            .WithSummary("获取照片的 AI 分析信息")
            .WithDescription("获取照片的人脸检测、标签和嵌入向量等 AI 分析结果");

        // 获取模型状态
        group.MapGet("/models/status", GetModelStatusAsync)
            .WithName("GetModelStatus")
            .WithSummary("获取 AI 模型加载状态")
            .WithDescription("获取所有 ONNX 模型的加载状态和内存占用")
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(30)));

        // 下载所有模型
        group.MapPost("/models/download", DownloadModelsAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("DownloadModels")
            .WithSummary("下载所有 AI 模型文件")
            .WithDescription("触发下载所有必需的 ONNX 模型文件到本地");

        // 下载单个模型
        group.MapPost("/models/download/{modelKey}", DownloadSingleModelAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("DownloadSingleModel")
            .WithSummary("下载单个 AI 模型文件")
            .WithDescription("按模型 Key 下载指定的单个 ONNX 模型文件");

        // 获取所有模型下载进度
        group.MapGet("/models/download/progress", GetAllDownloadProgressAsync)
            .WithName("GetAllDownloadProgress")
            .WithSummary("获取所有模型下载进度")
            .WithDescription("获取所有模型文件的下载进度和状态");

        // 获取单个模型下载进度
        group.MapGet("/models/download/progress/{modelKey}", GetSingleDownloadProgressAsync)
            .WithName("GetSingleDownloadProgress")
            .WithSummary("获取单个模型下载进度")
            .WithDescription("获取指定模型文件的下载进度和状态");

        // 重置下载状态
        group.MapPost("/models/download/reset", ResetDownloadProgressAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("ResetDownloadProgress")
            .WithSummary("重置模型下载状态")
            .WithDescription("清除所有模型的下载进度缓存，允许重新下载");

        // 重新加载 AI 模型
        group.MapPost("/models/reload", ReloadModelsAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("ReloadModels")
            .WithSummary("重新加载 AI 模型")
            .WithDescription("重新初始化所有 ONNX 推理会话，释放并重新加载模型");

        // 重置照片 AI 处理状态
        group.MapPost("/photos/reset", ResetPhotosAIStatusAsync)
            .RequireAuthorization("AdminOnly")
            .WithName("ResetPhotosAIStatus")
            .WithSummary("重置照片 AI 处理状态")
            .WithDescription("重置所有照片的 AI 处理标记，使其可以重新被 AI 处理");
    }

    /// <summary>
    /// 获取识别的人物列表
    /// </summary>
    private static async Task<IResult> GetPersonsAsync(
        HttpContext context,
        IAIRepository aiRepo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var (items, total) = await aiRepo.GetPersonsByOwnerPagedAsync(userId, page, pageSize);
        
        var persons = new List<PersonDto>();
        foreach (var p in items)
        {
            var faceCount = await aiRepo.GetFaceCountByPersonIdAsync(p.Id);
            persons.Add(new PersonDto(
                p.Id,
                p.Name,
                p.CoverPhotoId != null ? $"/api/v1/files/{p.CoverPhotoId}/thumbnail" : null,
                faceCount,
                p.CreatedAt
            ));
        }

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
        IAIRepository aiRepo)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await aiRepo.GetPersonByIdAndOwnerAsync(id, userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        var photoIds = await aiRepo.GetPhotoIdsByPersonIdAsync(id);

        return Results.Ok(new
        {
            Success = true,
            Data = new PersonDto(
                person.Id,
                person.Name,
                person.CoverPhotoId != null ? $"/api/v1/files/{person.CoverPhotoId}/thumbnail" : null,
                photoIds.Count,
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
        IAIRepository aiRepo)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await aiRepo.GetPersonByIdAndOwnerAsync(id, userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        person.Name = request.Name;
        person.UpdatedAt = DateTime.UtcNow;
        
        await aiRepo.UpdatePersonAsync(person);

        return Results.Ok(new { Success = true, Message = "人物命名成功" });
    }

    /// <summary>
    /// 获取人物的所有照片
    /// </summary>
    private static async Task<IResult> GetPersonPhotosAsync(
        string id,
        HttpContext context,
        IAIRepository aiRepo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var person = await aiRepo.GetPersonByIdAndOwnerAsync(id, userId);

        if (person == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "PERSON_NOT_FOUND", Message = "人物不存在" } });
        }

        // 获取该人物出现的所有照片
        var photoIds = await aiRepo.GetPhotoIdsByPersonIdAsync(id);

        var total = photoIds.Count;

        var fileItems = await aiRepo.GetPhotosByIdsPagedAsync(photoIds, page, pageSize);
        var photos = fileItems.Select(f => new PhotoDto(
            f.Id,
            f.Name,
            $"/api/v1/files/{f.Id}/thumbnail",
            $"/api/v1/files/{f.Id}/download",
            f.MediaMetadata != null ? f.MediaMetadata.Width ?? 0 : 0,
            f.MediaMetadata != null ? f.MediaMetadata.Height ?? 0 : 0,
            f.MediaMetadata != null ? f.MediaMetadata.TakenAt : f.CreatedAt,
            f.MediaMetadata?.Location,
            []
        )).ToList();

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
        IAIRepository aiRepo)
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
        var persons = await aiRepo.GetPersonsByIdsAndOwnerAsync(request.PersonIds, userId);

        if (persons.Count != request.PersonIds.Length)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "INVALID_PERSONS", Message = "部分人物不存在或无权访问" } });
        }

        // 选择第一个作为主人物
        var mainPerson = persons.First();
        var otherPersonIds = request.PersonIds.Skip(1).ToArray();

        // 将其他人物的人脸关联到主人物
        var facesToUpdate = await aiRepo.GetFacesByPersonIdsAsync(otherPersonIds);

        foreach (var face in facesToUpdate)
        {
            face.PersonId = mainPerson.Id;
        }

        // 删除其他人物
        var personsToDelete = persons.Skip(1).ToList();
        await aiRepo.RemovePersonsAsync(personsToDelete);

        // 更新主人物名称（如果提供）
        if (!string.IsNullOrEmpty(request.Name))
        {
            mainPerson.Name = request.Name;
        }
        mainPerson.UpdatedAt = DateTime.UtcNow;

        // 逐实体显式回写：PalORM 没有变更跟踪，SaveChanges 是空操作
        await aiRepo.UpdateFacesAsync(facesToUpdate);
        await aiRepo.UpdatePersonAsync(mainPerson);

        return Results.Ok(new { Success = true, Message = "人物合并成功", Data = new { MergedPersonId = mainPerson.Id } });
    }

    /// <summary>
    /// 语义搜索照片
    /// </summary>
    private static async Task<IResult> SemanticSearchAsync(
        [FromBody] SemanticSearchRequest request,
        HttpContext context,
        IAIRepository aiRepo,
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

        // 混合检索：CLIP 语义向量为主，标签关键词兜底（中文查询主要走标签）
        var merged = new Dictionary<string, float>();

        var semanticHits = await aiService.RankPhotosBySemanticAsync(userId, request.Query, request.Limit);
        foreach (var (fileId, score) in semanticHits)
        {
            merged[fileId] = score;
        }

        var keywords = request.Query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var tagHitCounts = new Dictionary<string, int>();
        foreach (var keyword in keywords)
        {
            var tagged = await aiRepo.SearchPhotosByTagAsync(userId, keyword, request.Limit);
            foreach (var file in tagged)
            {
                tagHitCounts[file.Id] = tagHitCounts.TryGetValue(file.Id, out var count) ? count + 1 : 1;
            }
        }

        foreach (var (fileId, hitCount) in tagHitCounts)
        {
            var boost = 0.1f * hitCount;
            merged[fileId] = merged.TryGetValue(fileId, out var existing) ? existing + boost : 0.05f * hitCount;
        }

        var rankedIds = merged
            .OrderByDescending(kvp => kvp.Value)
            .Take(request.Limit)
            .Select(kvp => kvp.Key)
            .ToList();

        if (rankedIds.Count == 0)
        {
            return Results.Ok(new { Success = true, Data = Array.Empty<SemanticSearchResultDto>() });
        }

        // 回填文件信息并恢复搜索排序
        var files = await aiRepo.GetPhotosByIdsPagedAsync(rankedIds, 1, rankedIds.Count);
        var filesById = files.ToDictionary(f => f.Id);

        var matchingPhotos = rankedIds
            .Where(filesById.ContainsKey)
            .Select(id => filesById[id])
            .Select(f => new SemanticSearchResultDto(
                f.Id,
                f.Name,
                $"/api/v1/files/{f.Id}/thumbnail",
                1.0f,
                f.MediaMetadata?.TakenAt ?? f.CreatedAt
            ))
            .ToList();

        return Results.Ok(new { Success = true, Data = matchingPhotos });
    }

    /// <summary>
    /// 获取 AI 处理状态
    /// </summary>
    private static async Task<IResult> GetAIStatusAsync(
        HttpContext context,
        IAIRepository aiRepo,
        OnnxModelManager modelManager)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var totalPhotos = await aiRepo.GetPhotoCountByOwnerAsync(userId);
        var processedPhotos = await aiRepo.GetProcessedPhotoCountByOwnerAsync(userId);
        var detectedFaces = await aiRepo.GetFaceCountByOwnerAsync(userId);
        var identifiedPersons = await aiRepo.GetPersonCountByOwnerAsync(userId);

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
        IAIRepository aiRepo,
        IAIService aiService,
        CancellationToken ct)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var file = await aiRepo.GetFileByIdAndOwnerAsync(fileId, userId);

        if (file == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "FILE_NOT_FOUND", Message = "文件不存在" } });
        }

        await aiService.ProcessNewPhotoAsync(fileId, ct);

        return Results.Ok(new { Success = true, Message = "照片处理已触发" });
    }

    /// <summary>
    /// 触发单张照片的 OCR 文字识别
    /// </summary>
    private static async Task<IResult> RunOcrAsync(
        string fileId,
        HttpContext context,
        IAIRepository aiRepo,
        IAIService aiService,
        CancellationToken ct)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var file = await aiRepo.GetFileByIdAndOwnerAsync(fileId, userId);

        if (file == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "FILE_NOT_FOUND", Message = "文件不存在" } });
        }

        string text;
        try
        {
            text = await aiService.RunOcrForPhotoAsync(fileId, ct);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "OCR_FAILED", Message = ex.Message } });
        }

        return Results.Ok(ApiResponse<object>.Ok(new { text, length = text.Length }, "OCR 识别完成"));
    }

    /// <summary>
    /// 批量处理未处理的照片
    /// </summary>
    private static async Task<IResult> ProcessBatchAsync(
        HttpContext context,
        PhotoProcessingJob processingJob,
        CancellationToken ct,
        [FromQuery] int batchSize = 10)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        // 上限夹紧：单次请求拉满整库待处理照片会长时间占用推理与内存
        batchSize = Math.Clamp(batchSize, 1, 200);

        await processingJob.ProcessPendingPhotosAsync(batchSize, ct);

        return Results.Ok(new { Success = true, Message = "批量处理已触发" });
    }

    /// <summary>
    /// 重新聚类人脸
    /// </summary>
    private static async Task<IResult> ReclusterFacesAsync(
        HttpContext context,
        PhotoProcessingJob processingJob,
        CancellationToken ct)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await processingJob.ReclusterFacesAsync(userId, ct);

        return Results.Ok(new { Success = true, Message = "人脸重新聚类已完成" });
    }

    /// <summary>
    /// 获取照片的 AI 分析信息
    /// </summary>
    private static async Task<IResult> GetPhotoAIInfoAsync(
        string fileId,
        HttpContext context,
        IAIRepository aiRepo)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var file = await aiRepo.GetFileWithMetadataByIdAndOwnerAsync(fileId, userId);

        if (file == null)
        {
            return Results.NotFound(new { Success = false, Error = new { Code = "FILE_NOT_FOUND", Message = "文件不存在" } });
        }

        var faceEntities = await aiRepo.GetFacesByPhotoIdAsync(fileId);
        var faces = faceEntities.Select(f => new FaceInfoDto(
            f.Id,
            f.PhotoId,
            f.X,
            f.Y,
            f.Width,
            f.Height,
            f.Confidence,
            f.PersonId
        )).ToList();

        var tags = new List<ImageTagDto>();
        if (file.MediaMetadata?.Tags != null)
        {
            var tagArray = JsonSerializer.Deserialize<string[]>(file.MediaMetadata.Tags);
            if (tagArray != null)
            {
                tags = [.. tagArray.Select(t => new ImageTagDto(t, 1.0f))];
            }
        }

        return Results.Ok(new
        {
            Success = true,
            Data = new PhotoAIInfoDto(
                fileId,
                faces,
                tags,
                file.MediaMetadata?.IsProcessed ?? false,
                file.MediaMetadata?.OcrText
            )
        });
    }

    /// <summary>
    /// 获取 AI 模型加载状态
    /// </summary>
    private static IResult GetModelStatusAsync(HttpContext context, OnnxModelManager modelManager)
    {
        // 模型目录是服务端绝对路径：只对管理员返回，普通登录用户拿到它没有用途
        var modelsPath = context.User.IsInRole("Admin") ? modelManager.ModelsPath : null;

        return Results.Ok(new
        {
            Success = true,
            Data = new
            {
                modelManager.IsInitialized,
                Models = modelManager.GetModelStatus(),
                ModelsPath = modelsPath
            }
        });
    }

    /// <summary>
    /// 模型下载进度存储（每个模型单独存储）
    /// </summary>
    private static readonly ConcurrentDictionary<string, SingleModelDownloadProgress> _modelDownloadProgress = new();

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
        // 人脸识别模型 - ArcFace (~174MB)
        // 注意：`onnxmodelzoo/arcfaceresnet100-8` 实测不同输入输出余弦仍约 0.96-0.98
        // （几乎恒定，导致所有人脸聚成同一人），不可作为首选；immich buffalo_l 区分度正常。
        ["faceRecognition"] = new ModelDownloadInfo("arcface.onnx", "人脸识别模型", [
            "https://huggingface.co/immich-app/buffalo_l_batch/resolve/main/recognition/model.onnx",
            "https://huggingface.co/mertguvencli/comfyui/resolve/main/insightface/models/buffalo_l/w600k_r50.onnx",
            "https://huggingface.co/onnxmodelzoo/arcfaceresnet100-8/resolve/main/arcfaceresnet100-8.onnx",
            "https://github.com/onnx/models/raw/main/validated/vision/body_analysis/arcface/model/arcfaceresnet100-8.onnx",
            "https://huggingface.co/garavv/arcface-onnx/resolve/main/arcface.onnx"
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
        ]),
        // CLIP 分词器词表（openai/clip-vit-base-patch32，与上述 ONNX 导出同源；缺失时语义搜索降级为标签匹配）
        ["clipVocab"] = new ModelDownloadInfo("vocab.json", "CLIP分词器词表", [
            "https://huggingface.co/openai/clip-vit-base-patch32/resolve/main/vocab.json",
            "https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/main/vocab.json"
        ]),
        // CLIP 分词器合并规则
        ["clipMerges"] = new ModelDownloadInfo("merges.txt", "CLIP分词器合并规则", [
            "https://huggingface.co/openai/clip-vit-base-patch32/resolve/main/merges.txt",
            "https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/main/merges.txt"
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
            _ = StartSingleModelDownloadAsync(modelKey, modelManager);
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

        if (_modelDownloadProgress.TryGetValue(modelKey, out var existing) && existing.IsDownloading)
        {
            return Results.BadRequest(new { Success = false, Error = new { Code = "DOWNLOAD_IN_PROGRESS", Message = $"{_modelConfigs[modelKey].DisplayName} 正在下载中" } });
        }

        _ = StartSingleModelDownloadAsync(modelKey, modelManager);

        return Results.Ok(new { Success = true, Message = $"{_modelConfigs[modelKey].DisplayName} 下载已开始" });
    }

    /// <summary>
    /// 启动单个模型下载任务
    /// </summary>
    private static async Task StartSingleModelDownloadAsync(string modelKey, OnnxModelManager modelManager)
    {
        if (!_modelConfigs.TryGetValue(modelKey, out var modelConfig)) return;

        if (_modelDownloadProgress.TryGetValue(modelKey, out var existing) && existing.IsDownloading) return;
        _modelDownloadProgress[modelKey] = new SingleModelDownloadProgress
        {
            ModelKey = modelKey, ModelName = modelConfig.DisplayName, IsDownloading = true,
            Progress = 0, Message = "准备下载..."
        };

        await Task.Run(async () =>
        {
            try
            {
                var modelsPath = modelManager.ModelsPath;
                Directory.CreateDirectory(modelsPath);
                var filePath = Path.Combine(modelsPath, modelConfig.FileName);
                var tempFilePath = filePath + ".downloading";

                if (File.Exists(filePath) && new FileInfo(filePath).Length > 0)
                {
                    UpdateSingleProgress(modelKey, modelConfig.DisplayName, 100, "已存在", false);
                    return;
                }

                // 0 字节或残留半截文件不能当成"已下载"，删掉重下
                if (File.Exists(filePath))
                {
                    UpdateSingleProgress(modelKey, modelConfig.DisplayName, 0, "已有文件不完整，重新下载", true);
                    try { File.Delete(filePath); } catch { /* 删除失败由后续覆盖兜底 */ }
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

        // 落盘完整性：声明长度与实际写入不符说明连接中断或服务端截断，
        // 直接当失败处理（走重试/换源），不把残缺 ONNX 当完整模型加载。
        if (totalBytes > 0 && downloadedBytes != totalBytes)
        {
            throw new InvalidOperationException(
                $"下载不完整：期望 {totalBytes} 字节，实际 {downloadedBytes} 字节");
        }
    }

    /// <summary>
    /// 更新单个模型下载进度
    /// </summary>
    private static void UpdateSingleProgress(string modelKey, string modelName, int progress, string message,
        bool isDownloading = true, string downloadUrl = "", int sourceIndex = 1, string? error = null)
    {
        _modelDownloadProgress[modelKey] = new SingleModelDownloadProgress
        {
            ModelKey = modelKey, ModelName = modelName, IsDownloading = isDownloading,
            Progress = progress, Message = message, DownloadUrl = downloadUrl,
            CurrentSourceIndex = sourceIndex, Error = error
        };
    }

    /// <summary>
    /// 获取所有模型下载进度
    /// </summary>
    private static IResult GetAllDownloadProgressAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();

        var result = new Dictionary<string, SingleModelDownloadProgress>();
        foreach (var key in _modelConfigs.Keys)
        {
            result[key] = _modelDownloadProgress.TryGetValue(key, out var p) ? p :
                new SingleModelDownloadProgress { ModelKey = key, ModelName = _modelConfigs[key].DisplayName };
        }
        return Results.Ok(new { Success = true, Data = result });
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

        var data = _modelDownloadProgress.TryGetValue(modelKey, out var p) ? p :
            new SingleModelDownloadProgress { ModelKey = modelKey, ModelName = _modelConfigs[modelKey].DisplayName };
        return Results.Ok(new { Success = true, Data = data });
    }

    /// <summary>
    /// 重置下载状态
    /// </summary>
    private static IResult ResetDownloadProgressAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();
        _modelDownloadProgress.Clear();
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
        IAIRepository aiRepo,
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
            
            var count = await aiRepo.ResetAIStatusForUserAsync(userId);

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
