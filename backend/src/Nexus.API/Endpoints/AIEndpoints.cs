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
}

/// <summary>
/// 合并人物请求
/// </summary>
public record MergePersonsRequest(string[] PersonIds, string? Name);
