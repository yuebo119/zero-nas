namespace Nexus.Core.DTOs;

/// <summary>
/// 人物 DTO
/// </summary>
public record PersonDto(
    string Id,
    string? Name,
    string? CoverPhotoUrl,
    int PhotoCount,
    DateTime CreatedAt
);

/// <summary>
/// 人物详情 DTO
/// </summary>
public record PersonDetailDto(
    string Id,
    string? Name,
    string? CoverPhotoUrl,
    int PhotoCount,
    List<PhotoDto> Photos,
    DateTime CreatedAt
);

/// <summary>
/// 人物命名请求
/// </summary>
public record NamePersonRequest(string Name);

/// <summary>
/// 语义搜索请求
/// </summary>
public record SemanticSearchRequest(
    string Query,
    int Limit = 20
);

/// <summary>
/// 语义搜索结果
/// </summary>
public record SemanticSearchResultDto(
    string Id,
    string Name,
    string ThumbnailUrl,
    float Score,
    DateTime TakenAt
);

/// <summary>
/// AI 处理状态 DTO
/// </summary>
public record AIProcessingStatusDto(
    int TotalPhotos,
    int ProcessedPhotos,
    int PendingPhotos,
    int DetectedFaces,
    int IdentifiedPersons,
    bool IsProcessing
);

/// <summary>
/// 人脸信息 DTO
/// </summary>
public record FaceInfoDto(
    string Id,
    string PhotoId,
    int X,
    int Y,
    int Width,
    int Height,
    float Confidence,
    string? PersonId
);

/// <summary>
/// 图像标签 DTO
/// </summary>
public record ImageTagDto(
    string Tag,
    float Confidence
);

/// <summary>
/// 单行 OCR 识别结果
/// </summary>
public record OcrLine(string Text, float Score);

/// <summary>
/// 图片 OCR 识别结果
/// </summary>
public record OcrResult(string Text, IReadOnlyList<OcrLine> Lines)
{
    public static readonly OcrResult Empty = new(string.Empty, []);
}

/// <summary>
/// 照片 AI 信息 DTO
/// </summary>
public record PhotoAIInfoDto(
    string PhotoId,
    List<FaceInfoDto> Faces,
    List<ImageTagDto> Tags,
    bool IsProcessed,
    /// <summary>OCR 识别出的图中文字（未识别或识别不到时为 null）</summary>
    string? OcrText = null
);
