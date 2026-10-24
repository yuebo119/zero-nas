using System.Drawing;

namespace Nexus.Core.Interfaces;

/// <summary>
/// AI 服务接口
/// </summary>
public interface IAIService
{
    /// <summary>
    /// 检测人脸
    /// </summary>
    Task<FaceDetectionResult[]> DetectFacesAsync(byte[] imageData);

    /// <summary>
    /// 提取人脸特征向量
    /// </summary>
    Task<float[]> ExtractFaceEmbeddingAsync(byte[] faceImage);

    /// <summary>
    /// 人脸聚类（只与该用户已有的人物比对，新人物归该用户）
    /// </summary>
    /// <param name="faces">待聚类的人脸嵌入</param>
    /// <param name="ownerId">照片所属用户 ID</param>
    Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces, string ownerId);

    /// <summary>
    /// 增量聚类 - 将新检测的人脸与现有人物进行匹配
    /// </summary>
    /// <param name="newFaces">新检测到的人脸列表</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>每个人脸对应的 Person ID</returns>
    Task<string[]> IncrementalClusterAsync(List<FaceEmbedding> newFaces, string userId);

    /// <summary>
    /// 图像分类（CLIP zero-shot：图像嵌入与候选场景标签的文本嵌入算相似度）
    /// 模型或分词器不可用时返回空数组（不再输出误导性标签）
    /// </summary>
    Task<string[]> ClassifyImageAsync(byte[] imageData);

    /// <summary>
    /// 图像分类（基于已算出的图像嵌入，避免二次推理）
    /// </summary>
    Task<string[]> ClassifyImageAsync(float[] imageEmbedding);

    /// <summary>
    /// 获取图像嵌入向量
    /// </summary>
    Task<float[]> GetImageEmbeddingAsync(byte[] imageData);

    /// <summary>
    /// 获取文本嵌入向量（CLIP 文本编码器，用于语义搜索）
    /// 模型或分词器不可用时返回空数组（调用方降级为标签匹配）
    /// </summary>
    Task<float[]> GetTextEmbeddingAsync(string text);

    /// <summary>
    /// 按文本语义对用户照片排序（CLIP 向量余弦相似度）
    /// 模型或分词器不可用、或无达到相似度阈值的照片时返回空列表
    /// </summary>
    Task<List<(string FileId, float Score)>> RankPhotosBySemanticAsync(
        string userId, string query, int limit, CancellationToken ct = default);

    /// <summary>
    /// 语义相似度阈值（余弦相似度，低于该值的结果不返回）
    /// </summary>
    const float SemanticSimilarityThreshold = 0.20f;

    /// <summary>
    /// 处理新上传的照片
    /// </summary>
    Task ProcessNewPhotoAsync(string fileId, CancellationToken ct = default);

    /// <summary>
    /// 是否至少有一个可用于照片处理的模型（人脸检测或 CLIP 图像编码器）。
    /// 后台作业据此决定是否开始取照片：模型全缺时取出来也只能跳过，
    /// 而照片状态不会推进，会形成「每分钟重处理同一批」的空转。
    /// </summary>
    bool IsPhotoProcessingAvailable { get; }

    /// <summary>
    /// 对已入库的照片单独执行 OCR 并写回元数据（手动触发）
    /// </summary>
    /// <returns>识别到的文字；文件不存在时抛异常，识别失败返回空串</returns>
    Task<string> RunOcrForPhotoAsync(string fileId, CancellationToken ct = default);
}

/// <summary>
/// 人脸检测结果
/// </summary>
public record FaceDetectionResult(
    Rectangle BoundingBox,
    float Confidence,
    float[] Embedding
);

/// <summary>
/// 人脸嵌入向量
/// </summary>
public record FaceEmbedding(
    string PhotoId,
    float[] Embedding
);
