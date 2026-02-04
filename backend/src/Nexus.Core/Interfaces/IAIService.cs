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
    /// 人脸聚类
    /// </summary>
    Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces);

    /// <summary>
    /// 增量聚类 - 将新检测的人脸与现有人物进行匹配
    /// </summary>
    /// <param name="newFaces">新检测到的人脸列表</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>每个人脸对应的 Person ID</returns>
    Task<string[]> IncrementalClusterAsync(List<FaceEmbedding> newFaces, string userId);

    /// <summary>
    /// 图像分类
    /// </summary>
    Task<string[]> ClassifyImageAsync(byte[] imageData);

    /// <summary>
    /// 获取图像嵌入向量
    /// </summary>
    Task<float[]> GetImageEmbeddingAsync(byte[] imageData);

    /// <summary>
    /// 处理新上传的照片
    /// </summary>
    Task ProcessNewPhotoAsync(string fileId);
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
