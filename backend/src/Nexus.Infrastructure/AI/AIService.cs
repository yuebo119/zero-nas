using System.Drawing;
using System.Text.Json;
using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using Microsoft.EntityFrameworkCore;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// AI 服务实现 - 提供人脸检测、识别、聚类和语义搜索功能
/// </summary>
public class AIService : IAIService
{
    private readonly ILogger<AIService> _logger;
    private readonly OnnxModelManager _modelManager;
    private readonly AppDbContext _dbContext;
    
    // 人脸检测参数
    private const int FaceDetectionInputSize = 640;
    private const float FaceDetectionConfidenceThreshold = 0.5f;
    private const float FaceDetectionNmsThreshold = 0.4f;
    
    // 人脸识别参数
    private const int FaceRecognitionInputSize = 112;
    private const int FaceEmbeddingDimension = 512;
    
    // CLIP 参数
    private const int ClipImageSize = 224;
    private const int ClipEmbeddingDimension = 512;
    
    // 聚类参数
    private const float ClusteringEpsilon = 0.6f;
    private const int ClusteringMinSamples = 2;

    public AIService(
        ILogger<AIService> logger,
        OnnxModelManager modelManager,
        AppDbContext dbContext)
    {
        _logger = logger;
        _modelManager = modelManager;
        _dbContext = dbContext;
    }

    /// <summary>
    /// 检测人脸
    /// </summary>
    public async Task<FaceDetectionResult[]> DetectFacesAsync(byte[] imageData)
    {
        if (!_modelManager.IsFaceDetectionAvailable)
        {
            _logger.LogWarning("人脸检测模型不可用");
            return Array.Empty<FaceDetectionResult>();
        }

        try
        {
            using var image = Image.Load<Rgb24>(imageData);
            var originalWidth = image.Width;
            var originalHeight = image.Height;
            
            // 预处理图像
            var inputTensor = PreprocessImageForDetection(image);
            
            // 运行推理
            var session = _modelManager.FaceDetectionSession!;
            var inputName = session.InputMetadata.Keys.First();
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, inputTensor)
            };
            
            using var results = session.Run(inputs);
            var output = results.First().AsTensor<float>();
            
            // 解析检测结果
            var faces = ParseFaceDetectionOutput(output, originalWidth, originalHeight);
            
            // 对每个检测到的人脸提取特征向量
            var faceResults = new List<FaceDetectionResult>();
            foreach (var face in faces)
            {
                var embedding = await ExtractFaceEmbeddingFromImageAsync(imageData, face.BoundingBox);
                faceResults.Add(new FaceDetectionResult(face.BoundingBox, face.Confidence, embedding));
            }
            
            _logger.LogInformation("检测到 {Count} 个人脸", faceResults.Count);
            return faceResults.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "人脸检测失败");
            return Array.Empty<FaceDetectionResult>();
        }
    }

    /// <summary>
    /// 提取人脸特征向量
    /// </summary>
    public async Task<float[]> ExtractFaceEmbeddingAsync(byte[] faceImage)
    {
        if (!_modelManager.IsFaceRecognitionAvailable)
        {
            _logger.LogWarning("人脸识别模型不可用");
            return Array.Empty<float>();
        }

        try
        {
            using var image = Image.Load<Rgb24>(faceImage);
            
            // 调整大小到模型输入尺寸
            image.Mutate(x => x.Resize(FaceRecognitionInputSize, FaceRecognitionInputSize));
            
            // 预处理
            var inputTensor = PreprocessImageForRecognition(image);
            
            // 运行推理
            var session = _modelManager.FaceRecognitionSession!;
            var inputName = session.InputMetadata.Keys.First();
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, inputTensor)
            };
            
            using var results = session.Run(inputs);
            var output = results.First().AsTensor<float>();
            
            // 归一化特征向量
            var embedding = NormalizeEmbedding(output.ToArray());
            
            return embedding;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "人脸特征提取失败");
            return Array.Empty<float>();
        }
    }

    /// <summary>
    /// 人脸聚类 - 使用 DBSCAN 算法
    /// </summary>
    public async Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces)
    {
        if (faces.Count == 0)
        {
            return Array.Empty<string>();
        }

        try
        {
            _logger.LogInformation("开始人脸聚类，共 {Count} 个人脸", faces.Count);
            
            // 计算距离矩阵
            var n = faces.Count;
            var distances = new float[n, n];
            
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    var distance = CalculateCosineDistance(faces[i].Embedding, faces[j].Embedding);
                    distances[i, j] = distance;
                    distances[j, i] = distance;
                }
            }
            
            // DBSCAN 聚类
            var labels = DbscanCluster(distances, ClusteringEpsilon, ClusteringMinSamples);
            
            // 为每个聚类创建或更新 Person
            var personIds = new string[n];
            var clusterToPersonId = new Dictionary<int, string>();
            
            foreach (var label in labels.Distinct().Where(l => l >= 0))
            {
                var clusterFaces = faces.Where((f, i) => labels[i] == label).ToList();
                var personId = await GetOrCreatePersonForClusterAsync(clusterFaces);
                clusterToPersonId[label] = personId;
            }
            
            for (int i = 0; i < n; i++)
            {
                if (labels[i] >= 0 && clusterToPersonId.TryGetValue(labels[i], out var personId))
                {
                    personIds[i] = personId;
                }
                else
                {
                    personIds[i] = string.Empty; // 噪声点
                }
            }
            
            _logger.LogInformation("聚类完成，识别出 {Count} 个人物", clusterToPersonId.Count);
            return personIds;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "人脸聚类失败");
            return new string[faces.Count];
        }
    }

    /// <summary>
    /// 图像分类
    /// </summary>
    public async Task<string[]> ClassifyImageAsync(byte[] imageData)
    {
        // 简化实现：返回基于图像特征的标签
        // 实际应用中可以使用专门的分类模型
        var tags = new List<string>();
        
        try
        {
            using var image = Image.Load<Rgb24>(imageData);
            
            // 基于图像尺寸判断
            if (image.Width > image.Height * 1.5)
            {
                tags.Add("风景");
            }
            else if (image.Height > image.Width * 1.5)
            {
                tags.Add("人像");
            }
            
            // 基于颜色分析
            var dominantColor = AnalyzeDominantColor(image);
            if (dominantColor.B > dominantColor.R && dominantColor.B > dominantColor.G)
            {
                tags.Add("蓝色调");
            }
            else if (dominantColor.G > dominantColor.R && dominantColor.G > dominantColor.B)
            {
                tags.Add("绿色调");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "图像分类失败");
        }
        
        return await Task.FromResult(tags.ToArray());
    }

    /// <summary>
    /// 获取图像嵌入向量（用于语义搜索）
    /// </summary>
    public async Task<float[]> GetImageEmbeddingAsync(byte[] imageData)
    {
        if (!_modelManager.IsSemanticSearchAvailable)
        {
            _logger.LogWarning("语义搜索模型不可用");
            return Array.Empty<float>();
        }

        try
        {
            using var image = Image.Load<Rgb24>(imageData);
            
            // 调整大小到 CLIP 输入尺寸
            image.Mutate(x => x.Resize(ClipImageSize, ClipImageSize));
            
            // 预处理
            var inputTensor = PreprocessImageForClip(image);
            
            // 运行推理
            var session = _modelManager.ClipImageSession!;
            var inputName = session.InputMetadata.Keys.First();
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, inputTensor)
            };
            
            using var results = session.Run(inputs);
            var output = results.First().AsTensor<float>();
            
            // 归一化
            var embedding = NormalizeEmbedding(output.ToArray());
            
            return embedding;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "图像嵌入提取失败");
            return Array.Empty<float>();
        }
    }

    /// <summary>
    /// 处理新上传的照片
    /// </summary>
    public async Task ProcessNewPhotoAsync(string fileId)
    {
        try
        {
            _logger.LogInformation("开始处理照片: {FileId}", fileId);
            
            var file = await _dbContext.FileItems
                .Include(f => f.MediaMetadata)
                .FirstOrDefaultAsync(f => f.Id == fileId);
            
            if (file == null)
            {
                _logger.LogWarning("文件不存在: {FileId}", fileId);
                return;
            }
            
            // 读取图像数据
            if (!File.Exists(file.PhysicalPath))
            {
                _logger.LogWarning("物理文件不存在: {Path}", file.PhysicalPath);
                return;
            }
            
            var imageData = await File.ReadAllBytesAsync(file.PhysicalPath);
            
            // 1. 检测人脸
            var faces = await DetectFacesAsync(imageData);
            
            // 2. 保存人脸信息
            foreach (var face in faces)
            {
                var faceEntity = new Face
                {
                    PhotoId = fileId,
                    X = face.BoundingBox.X,
                    Y = face.BoundingBox.Y,
                    Width = face.BoundingBox.Width,
                    Height = face.BoundingBox.Height,
                    Confidence = face.Confidence,
                    Embedding = JsonSerializer.Serialize(face.Embedding)
                };
                
                _dbContext.Faces.Add(faceEntity);
            }
            
            // 3. 获取图像嵌入向量
            var imageEmbedding = await GetImageEmbeddingAsync(imageData);
            if (imageEmbedding.Length > 0)
            {
                var embeddingEntity = new ImageEmbedding
                {
                    FileId = fileId,
                    Embedding = JsonSerializer.Serialize(imageEmbedding)
                };
                
                // 检查是否已存在
                var existing = await _dbContext.ImageEmbeddings
                    .FirstOrDefaultAsync(e => e.FileId == fileId);
                
                if (existing != null)
                {
                    existing.Embedding = embeddingEntity.Embedding;
                }
                else
                {
                    _dbContext.ImageEmbeddings.Add(embeddingEntity);
                }
            }
            
            // 4. 图像分类
            var tags = await ClassifyImageAsync(imageData);
            
            // 5. 更新媒体元数据
            if (file.MediaMetadata != null)
            {
                file.MediaMetadata.Faces = JsonSerializer.Serialize(faces.Select(f => new
                {
                    f.BoundingBox.X,
                    f.BoundingBox.Y,
                    f.BoundingBox.Width,
                    f.BoundingBox.Height,
                    f.Confidence
                }));
                file.MediaMetadata.Tags = JsonSerializer.Serialize(tags);
                file.MediaMetadata.IsProcessed = true;
            }
            
            await _dbContext.SaveChangesAsync();
            
            _logger.LogInformation("照片处理完成: {FileId}, 检测到 {FaceCount} 个人脸", fileId, faces.Length);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "处理照片失败: {FileId}", fileId);
        }
    }

    #region 私有方法

    private DenseTensor<float> PreprocessImageForDetection(Image<Rgb24> image)
    {
        // 调整大小
        image.Mutate(x => x.Resize(FaceDetectionInputSize, FaceDetectionInputSize));
        
        var tensor = new DenseTensor<float>(new[] { 1, 3, FaceDetectionInputSize, FaceDetectionInputSize });
        
        for (int y = 0; y < FaceDetectionInputSize; y++)
        {
            for (int x = 0; x < FaceDetectionInputSize; x++)
            {
                var pixel = image[x, y];
                tensor[0, 0, y, x] = pixel.R / 255f;
                tensor[0, 1, y, x] = pixel.G / 255f;
                tensor[0, 2, y, x] = pixel.B / 255f;
            }
        }
        
        return tensor;
    }

    private DenseTensor<float> PreprocessImageForRecognition(Image<Rgb24> image)
    {
        var tensor = new DenseTensor<float>(new[] { 1, 3, FaceRecognitionInputSize, FaceRecognitionInputSize });
        
        for (int y = 0; y < FaceRecognitionInputSize; y++)
        {
            for (int x = 0; x < FaceRecognitionInputSize; x++)
            {
                var pixel = image[x, y];
                // 归一化到 [-1, 1]
                tensor[0, 0, y, x] = (pixel.R / 255f - 0.5f) * 2f;
                tensor[0, 1, y, x] = (pixel.G / 255f - 0.5f) * 2f;
                tensor[0, 2, y, x] = (pixel.B / 255f - 0.5f) * 2f;
            }
        }
        
        return tensor;
    }

    private DenseTensor<float> PreprocessImageForClip(Image<Rgb24> image)
    {
        var tensor = new DenseTensor<float>(new[] { 1, 3, ClipImageSize, ClipImageSize });
        
        // CLIP 标准化参数
        var mean = new[] { 0.48145466f, 0.4578275f, 0.40821073f };
        var std = new[] { 0.26862954f, 0.26130258f, 0.27577711f };
        
        for (int y = 0; y < ClipImageSize; y++)
        {
            for (int x = 0; x < ClipImageSize; x++)
            {
                var pixel = image[x, y];
                tensor[0, 0, y, x] = (pixel.R / 255f - mean[0]) / std[0];
                tensor[0, 1, y, x] = (pixel.G / 255f - mean[1]) / std[1];
                tensor[0, 2, y, x] = (pixel.B / 255f - mean[2]) / std[2];
            }
        }
        
        return tensor;
    }

    private List<(System.Drawing.Rectangle BoundingBox, float Confidence)> ParseFaceDetectionOutput(
        Tensor<float> output, int originalWidth, int originalHeight)
    {
        var faces = new List<(System.Drawing.Rectangle, float)>();
        
        // 简化的 YOLO 输出解析
        // 实际实现需要根据具体模型调整
        var scaleX = (float)originalWidth / FaceDetectionInputSize;
        var scaleY = (float)originalHeight / FaceDetectionInputSize;
        
        // 假设输出格式为 [batch, num_detections, 6] (x, y, w, h, confidence, class)
        var dimensions = output.Dimensions.ToArray();
        if (dimensions.Length >= 2)
        {
            var numDetections = dimensions[1];
            
            for (int i = 0; i < numDetections; i++)
            {
                var confidence = output[0, i, 4];
                if (confidence < FaceDetectionConfidenceThreshold)
                    continue;
                
                var x = (int)(output[0, i, 0] * scaleX);
                var y = (int)(output[0, i, 1] * scaleY);
                var w = (int)(output[0, i, 2] * scaleX);
                var h = (int)(output[0, i, 3] * scaleY);
                
                // 转换为左上角坐标
                x = Math.Max(0, x - w / 2);
                y = Math.Max(0, y - h / 2);
                w = Math.Min(w, originalWidth - x);
                h = Math.Min(h, originalHeight - y);
                
                if (w > 0 && h > 0)
                {
                    faces.Add((new System.Drawing.Rectangle(x, y, w, h), confidence));
                }
            }
        }
        
        // NMS 去重
        faces = NonMaxSuppression(faces, FaceDetectionNmsThreshold);
        
        return faces;
    }

    private List<(System.Drawing.Rectangle, float)> NonMaxSuppression(
        List<(System.Drawing.Rectangle BoundingBox, float Confidence)> boxes, float threshold)
    {
        var result = new List<(System.Drawing.Rectangle, float)>();
        var sorted = boxes.OrderByDescending(b => b.Confidence).ToList();
        var suppressed = new bool[sorted.Count];
        
        for (int i = 0; i < sorted.Count; i++)
        {
            if (suppressed[i]) continue;
            
            result.Add(sorted[i]);
            
            for (int j = i + 1; j < sorted.Count; j++)
            {
                if (suppressed[j]) continue;
                
                var iou = CalculateIoU(sorted[i].BoundingBox, sorted[j].BoundingBox);
                if (iou > threshold)
                {
                    suppressed[j] = true;
                }
            }
        }
        
        return result;
    }

    private float CalculateIoU(System.Drawing.Rectangle a, System.Drawing.Rectangle b)
    {
        var intersectX = Math.Max(a.X, b.X);
        var intersectY = Math.Max(a.Y, b.Y);
        var intersectW = Math.Min(a.Right, b.Right) - intersectX;
        var intersectH = Math.Min(a.Bottom, b.Bottom) - intersectY;
        
        if (intersectW <= 0 || intersectH <= 0)
            return 0;
        
        var intersectArea = intersectW * intersectH;
        var unionArea = a.Width * a.Height + b.Width * b.Height - intersectArea;
        
        return (float)intersectArea / unionArea;
    }

    private async Task<float[]> ExtractFaceEmbeddingFromImageAsync(byte[] imageData, System.Drawing.Rectangle boundingBox)
    {
        try
        {
            using var image = Image.Load<Rgb24>(imageData);
            
            // 裁剪人脸区域
            var cropRect = new SixLabors.ImageSharp.Rectangle(
                boundingBox.X, boundingBox.Y, boundingBox.Width, boundingBox.Height);
            
            image.Mutate(x => x.Crop(cropRect));
            
            // 转换为字节数组
            using var ms = new MemoryStream();
            await image.SaveAsJpegAsync(ms);
            
            return await ExtractFaceEmbeddingAsync(ms.ToArray());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "从图像提取人脸特征失败");
            return Array.Empty<float>();
        }
    }

    private float[] NormalizeEmbedding(float[] embedding)
    {
        var norm = (float)Math.Sqrt(embedding.Sum(x => x * x));
        if (norm > 0)
        {
            for (int i = 0; i < embedding.Length; i++)
            {
                embedding[i] /= norm;
            }
        }
        return embedding;
    }

    private float CalculateCosineDistance(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0)
            return 1f;
        
        var dotProduct = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];
        }
        
        // 余弦距离 = 1 - 余弦相似度
        return 1f - dotProduct;
    }

    private int[] DbscanCluster(float[,] distances, float epsilon, int minSamples)
    {
        var n = distances.GetLength(0);
        var labels = new int[n];
        Array.Fill(labels, -1); // -1 表示未分类
        
        var clusterId = 0;
        
        for (int i = 0; i < n; i++)
        {
            if (labels[i] != -1) continue;
            
            var neighbors = GetNeighbors(distances, i, epsilon);
            
            if (neighbors.Count < minSamples)
            {
                labels[i] = -2; // 噪声点
                continue;
            }
            
            // 扩展聚类
            labels[i] = clusterId;
            var seeds = new Queue<int>(neighbors);
            
            while (seeds.Count > 0)
            {
                var current = seeds.Dequeue();
                
                if (labels[current] == -2)
                {
                    labels[current] = clusterId;
                }
                
                if (labels[current] != -1) continue;
                
                labels[current] = clusterId;
                
                var currentNeighbors = GetNeighbors(distances, current, epsilon);
                if (currentNeighbors.Count >= minSamples)
                {
                    foreach (var neighbor in currentNeighbors)
                    {
                        if (labels[neighbor] == -1 || labels[neighbor] == -2)
                        {
                            seeds.Enqueue(neighbor);
                        }
                    }
                }
            }
            
            clusterId++;
        }
        
        // 将噪声点标记为 -1
        for (int i = 0; i < n; i++)
        {
            if (labels[i] == -2) labels[i] = -1;
        }
        
        return labels;
    }

    private List<int> GetNeighbors(float[,] distances, int point, float epsilon)
    {
        var neighbors = new List<int>();
        var n = distances.GetLength(0);
        
        for (int i = 0; i < n; i++)
        {
            if (distances[point, i] <= epsilon)
            {
                neighbors.Add(i);
            }
        }
        
        return neighbors;
    }

    private async Task<string> GetOrCreatePersonForClusterAsync(List<FaceEmbedding> clusterFaces)
    {
        // 计算聚类的代表性嵌入向量（平均值）
        var embeddingLength = clusterFaces.First().Embedding.Length;
        var avgEmbedding = new float[embeddingLength];
        
        foreach (var face in clusterFaces)
        {
            for (int i = 0; i < embeddingLength; i++)
            {
                avgEmbedding[i] += face.Embedding[i];
            }
        }
        
        for (int i = 0; i < embeddingLength; i++)
        {
            avgEmbedding[i] /= clusterFaces.Count;
        }
        
        avgEmbedding = NormalizeEmbedding(avgEmbedding);
        
        // 查找是否有匹配的现有人物
        var existingPersons = await _dbContext.Persons
            .Where(p => p.RepresentativeEmbedding != null)
            .ToListAsync();
        
        foreach (var person in existingPersons)
        {
            var personEmbedding = JsonSerializer.Deserialize<float[]>(person.RepresentativeEmbedding!);
            if (personEmbedding != null)
            {
                var distance = CalculateCosineDistance(avgEmbedding, personEmbedding);
                if (distance < ClusteringEpsilon)
                {
                    return person.Id;
                }
            }
        }
        
        // 创建新人物
        var newPerson = new Person
        {
            OwnerId = "system", // 需要从上下文获取实际用户 ID
            CoverPhotoId = clusterFaces.First().PhotoId,
            RepresentativeEmbedding = JsonSerializer.Serialize(avgEmbedding)
        };
        
        _dbContext.Persons.Add(newPerson);
        await _dbContext.SaveChangesAsync();
        
        return newPerson.Id;
    }

    private Rgb24 AnalyzeDominantColor(Image<Rgb24> image)
    {
        long totalR = 0, totalG = 0, totalB = 0;
        var pixelCount = image.Width * image.Height;
        
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                var pixel = image[x, y];
                totalR += pixel.R;
                totalG += pixel.G;
                totalB += pixel.B;
            }
        }
        
        return new Rgb24(
            (byte)(totalR / pixelCount),
            (byte)(totalG / pixelCount),
            (byte)(totalB / pixelCount)
        );
    }

    #endregion
}
