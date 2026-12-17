using System.Collections.Concurrent;
using System.Drawing;
using System.Text.Json;
using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// AI 服务实现 - 提供人脸检测、识别、聚类和语义搜索功能
/// </summary>
public class AIService(
    ILogger<AIService> logger,
    OnnxModelManager modelManager,
    IAIRepository aiRepository,
    IOcrService ocrService,
    IFileRepository fileRepository,
    IFullTextSearchService? fullTextSearchService = null) : IAIService
{
    private readonly ILogger<AIService> _logger = logger;
    private readonly OnnxModelManager _modelManager = modelManager;
    private readonly IAIRepository _aiRepository = aiRepository;
    private readonly IOcrService _ocrService = ocrService;
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IFullTextSearchService? _fullTextSearchService = fullTextSearchService;
    private ClipTokenizer? _tokenizer;

    // 场景标签嵌入缓存（标签名 -> 归一化嵌入，进程内常驻）
    private readonly ConcurrentDictionary<string, float[]> _labelEmbeddingCache = new();

    // 场景分类候选标签（中文名 + 英文提示词；openai CLIP 对英文提示词语义最稳）
    private static readonly (string Label, string[] Prompts)[] SceneLabels =
    [
        ("人物", ["a photo of a person", "a photo of people", "a portrait of a human face"]),
        ("风景", ["a photo of a landscape", "a photo of mountains and nature", "a beautiful scenic view"]),
        ("美食", ["a photo of food", "a photo of a delicious meal", "a plate of food"]),
        ("宠物", ["a photo of a cat", "a photo of a dog", "a photo of a cute pet"]),
        ("文档", ["a photo of a document", "a screenshot of text", "a scanned page of paper"]),
        ("建筑", ["a photo of a city building", "a photo of architecture", "a photo of a street with buildings"]),
        ("植物", ["a photo of flowers", "a photo of green plants and trees", "a photo of a garden"]),
        ("海洋", ["a photo of the sea and ocean", "a photo of a beach", "a photo of waves and water"]),
        ("夜景", ["a photo taken at night", "a photo of a night city", "a dark evening scene"]),
        ("交通", ["a photo of a car", "a photo of a vehicle", "a photo of a train or airplane"]),
    ];
    
    // 人脸检测参数
    private const int FaceDetectionInputSize = 640;
    private const float FaceDetectionConfidenceThreshold = 0.5f;
    private const float FaceDetectionNmsThreshold = 0.4f;
    
    // 人脸识别参数
    private const int FaceRecognitionInputSize = 112;

    // CLIP 参数
    private const int ClipImageSize = 224;
    
    // 聚类参数
    private const float ClusteringEpsilon = 0.6f;
    private const int ClusteringMinSamples = 2;

    /// <summary>
    /// 检测人脸
    /// </summary>
    public async Task<FaceDetectionResult[]> DetectFacesAsync(byte[] imageData)
    {
        if (!_modelManager.IsFaceDetectionAvailable)
        {
            _logger.LogWarning("人脸检测模型不可用");
            return [];
        }

        if (!ImageDecodeGuard.IsWithinLimit(imageData))
        {
            throw new InvalidOperationException("图像尺寸超出可解码上限，跳过人脸检测");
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
            foreach (var (BoundingBox, Confidence) in faces)
            {
                var embedding = await ExtractFaceEmbeddingFromImageAsync(imageData, BoundingBox);
                faceResults.Add(new FaceDetectionResult(BoundingBox, Confidence, embedding));
            }
            
            _logger.LogInformation("检测到 {Count} 个人脸", faceResults.Count);
            return [.. faceResults];
        }
        catch (Exception ex)
        {
            // 不再吞掉后返回空数组：空数组与"这张照片没有人脸"不可区分，
            // 调用方会把它当成处理成功并写入 IsProcessed=true，模型故障被永久跳过。
            _logger.LogError(ex, "人脸检测失败");
            throw;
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
            return [];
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
            var embedding = NormalizeEmbedding([.. output]);
            
            return embedding;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "人脸特征提取失败");
            return [];
        }
    }

    /// <summary>
    /// 人脸聚类 - 使用 DBSCAN 算法。
    /// ownerId 决定人物归属：只与同一用户已有的人物比对，新人物归该用户。
    /// 此前用全库人物做匹配，会把他人的人脸并进自己的人物（或反之），
    /// 新人物归 "system" 后无人可见。
    /// </summary>
    public async Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces, string ownerId)
    {
        if (faces.Count == 0)
        {
            return [];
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
                var personId = await GetOrCreatePersonForClusterAsync(clusterFaces, ownerId);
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
    /// 图像分类（CLIP zero-shot）
    ///
    /// 用候选场景标签的英文提示词经文本编码器得到标签嵌入（多提示词取均值），
    /// 与图像嵌入算余弦相似度后过 softmax（CLIP logit scale 约 100）取高置信标签。
    /// 模型或分词器不可用时返回空数组：宁可无标签，也不输出启发式伪标签污染搜索。
    /// </summary>
    public async Task<string[]> ClassifyImageAsync(byte[] imageData)
    {
        var imageEmbedding = await GetImageEmbeddingAsync(imageData);
        return await ClassifyImageAsync(imageEmbedding);
    }

    /// <summary>
    /// 图像分类（基于已算出的图像嵌入，避免二次推理）
    /// </summary>
    public async Task<string[]> ClassifyImageAsync(float[] imageEmbedding)
    {
        if (imageEmbedding.Length == 0) return [];

        var labelEmbeddings = await GetSceneLabelEmbeddingsAsync();
        if (labelEmbeddings.Count == 0)
        {
            _logger.LogWarning("场景标签嵌入不可用（CLIP 文本模型或分词器缺失），跳过自动分类");
            return [];
        }

        var similarities = new float[SceneLabels.Length];
        for (var i = 0; i < SceneLabels.Length; i++)
        {
            if (!labelEmbeddings.TryGetValue(SceneLabels[i].Label, out var labelEmbedding)
                || labelEmbedding.Length != imageEmbedding.Length)
            {
                similarities[i] = 0f;
                continue;
            }

            var similarity = 0f;
            for (var d = 0; d < imageEmbedding.Length; d++)
            {
                similarity += imageEmbedding[d] * labelEmbedding[d];
            }
            similarities[i] = similarity;
        }

        return [.. SelectSceneLabels(similarities)];
    }

    /// <summary>
    /// 计算场景标签嵌入（多提示词嵌入取均值后归一化，带缓存）
    /// </summary>
    private async Task<Dictionary<string, float[]>> GetSceneLabelEmbeddingsAsync()
    {
        var result = new Dictionary<string, float[]>();
        var changed = false;

        foreach (var (label, prompts) in SceneLabels)
        {
            if (_labelEmbeddingCache.TryGetValue(label, out var cached))
            {
                result[label] = cached;
                continue;
            }

            var promptEmbeddings = new List<float[]>();
            foreach (var prompt in prompts)
            {
                var embedding = await GetTextEmbeddingAsync(prompt);
                if (embedding.Length > 0) promptEmbeddings.Add(embedding);
            }

            if (promptEmbeddings.Count == 0) continue;

            var averaged = AverageAndNormalize(promptEmbeddings);
            _labelEmbeddingCache[label] = averaged;
            result[label] = averaged;
            changed = true;
        }

        if (changed)
        {
            _logger.LogInformation("场景标签嵌入计算完成，共 {Count} 个标签", result.Count);
        }

        return result;
    }

    /// <summary>
    /// 从相似度向量选取场景标签（纯函数，便于测试）
    ///
    /// 规则：
    /// 1. 最高相似度低于绝对地板（0.20）时不输出任何标签（无可匹配场景）
    /// 2. 与最高分差距在边际（0.01）内的标签一并输出（海滩照片可同时得 海洋+风景）
    /// 3. 最多输出 3 个标签，按相似度降序
    /// 不用 softmax：logit scale 100 会把接近的第二名概率摊薄到阈值下，丢掉本应出现的标签
    /// </summary>
    internal static List<string> SelectSceneLabels(float[] similarities)
    {
        if (similarities.Length != SceneLabels.Length) return [];

        const float minTopSimilarity = 0.20f; // 绝对相关性地板
        const float relativeMargin = 0.01f;   // 与最高分的相对边际
        const int maxTags = 3;

        var bySimilarity = Enumerable.Range(0, similarities.Length)
            .OrderByDescending(i => similarities[i])
            .ToList();

        var topSimilarity = similarities[bySimilarity[0]];
        if (topSimilarity < minTopSimilarity) return [];

        var tags = new List<string>(maxTags);
        foreach (var index in bySimilarity)
        {
            if (tags.Count >= maxTags) break;
            if (similarities[index] >= topSimilarity - relativeMargin)
            {
                tags.Add(SceneLabels[index].Label);
            }
        }

        return tags;
    }

    /// <summary>
    /// 多个嵌入向量取均值并归一化（纯函数）
    /// </summary>
    internal static float[] AverageAndNormalize(List<float[]> embeddings)
    {
        if (embeddings.Count == 0) return [];

        var dimension = embeddings[0].Length;
        var averaged = new float[dimension];
        foreach (var embedding in embeddings)
        {
            if (embedding.Length != dimension) continue;
            for (var d = 0; d < dimension; d++)
            {
                averaged[d] += embedding[d];
            }
        }

        for (var d = 0; d < dimension; d++)
        {
            averaged[d] /= embeddings.Count;
        }

        var norm = (float)Math.Sqrt(averaged.Sum(x => x * x));
        if (norm > 0)
        {
            for (var d = 0; d < dimension; d++)
            {
                averaged[d] /= norm;
            }
        }

        return averaged;
    }

    /// <summary>
    /// 获取图像嵌入向量（用于语义搜索）
    /// </summary>
    public async Task<float[]> GetImageEmbeddingAsync(byte[] imageData)
    {
        if (!_modelManager.IsSemanticSearchAvailable)
        {
            _logger.LogWarning("语义搜索模型不可用");
            return [];
        }

        if (!ImageDecodeGuard.IsWithinLimit(imageData))
        {
            _logger.LogWarning("图像尺寸超出可解码上限，跳过图像编码");
            return [];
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
            
            // 输出形状兼容：[1, dim] 直接取池化结果；[1, seq, dim] 取 CLS 位（首 token）
            var dimensions = output.Dimensions.ToArray();
            float[] embedding;
            if (dimensions.Length == 3)
            {
                var clsRow = ExtractTokenRow(output, 0);
                if (clsRow is null)
                {
                    _logger.LogWarning("CLIP 图像模型输出形状无法解析: [{Dims}]", string.Join(", ", dimensions));
                    return [];
                }
                embedding = clsRow;
            }
            else
            {
                embedding = [.. output];
            }
            
            // 归一化
            return NormalizeEmbedding(embedding);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "图像嵌入提取失败");
            return [];
        }
    }

    /// <summary>
    /// 获取文本嵌入向量（CLIP 文本编码器）
    ///
    /// 输入签名通过 session.InputMetadata 运行时自省适配：
    /// input_ids 必选，attention_mask / position_ids 存在时自动构造，
    /// 元素类型按模型声明（Int64/Int32）转换，不硬编码具体导出的张量名。
    /// 输出优先取 pooler，否则取 last_hidden_state 的 EOS 位（与 HF CLIPTextModel.pooler_output 语义一致）。
    /// </summary>
    public async Task<float[]> GetTextEmbeddingAsync(string text)
    {
        var session = _modelManager.ClipTextSession;
        if (session == null)
        {
            _logger.LogWarning("CLIP 文本编码器不可用，无法计算文本嵌入");
            return [];
        }

        var tokenizer = _tokenizer ??= ClipTokenizer.TryLoad(_modelManager.ModelsPath, _logger);
        if (tokenizer == null)
        {
            // 分词器文件缺失：语义搜索降级为标签匹配（由调用方处理）
            return [];
        }

        if (string.IsNullOrWhiteSpace(text)) return [];

        try
        {
            var (inputIds, attentionMask, length) = tokenizer.Encode(text);

            var inputs = new List<NamedOnnxValue>();
            foreach (var input in session.InputMetadata)
            {
                var name = input.Key.ToLowerInvariant();
                try
                {
                    if (name.Contains("input_ids") || name.Contains("inputid")
                        || name == "text" || name == "tokens" || name == "token_ids")
                    {
                        // immich ViT-B-32 导出使用单输入 text [1,77] (Int32)；
                        // HF CLIP 导出使用 input_ids [1,77] (Int64)，两者共享同一套 BPE token id
                        inputs.Add(BuildIntInput(input.Key, inputIds, input.Value.ElementDataType));
                    }
                    else if (name.Contains("attention"))
                    {
                        inputs.Add(BuildIntInput(input.Key, attentionMask, input.Value.ElementDataType));
                    }
                    else if (name.Contains("position"))
                    {
                        inputs.Add(BuildIntInput(input.Key, BuildPositionIds(length), input.Value.ElementDataType));
                    }
                    else
                    {
                        _logger.LogWarning("CLIP 文本模型存在未处理的输入 {Name}，跳过", input.Key);
                    }
                }
                catch (NotSupportedException ex)
                {
                    _logger.LogError(ex, "CLIP 文本模型输入 {Name} 元素类型不受支持: {Type}", input.Key, input.Value.ElementDataType);
                    return [];
                }
            }

            if (inputs.Count == 0)
            {
                _logger.LogError("CLIP 文本模型无可用输入（InputMetadata 为空）");
                return [];
            }

            using var results = session.Run(inputs);

            var embedding = ExtractTextEmbedding(results, length);
            if (embedding is null || embedding.Length == 0)
            {
                _logger.LogWarning("CLIP 文本模型输出格式无法解析");
                return [];
            }

            return NormalizeEmbedding(embedding);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CLIP 文本嵌入提取失败");
            return [];
        }
    }

    /// <summary>
    /// 按文本语义对用户照片排序（余弦相似度）
    /// </summary>
    public async Task<List<(string FileId, float Score)>> RankPhotosBySemanticAsync(
        string userId, string query, int limit, CancellationToken ct = default)
    {
        var queryEmbedding = await GetTextEmbeddingAsync(query);
        if (queryEmbedding.Length == 0) return [];

        List<ImageEmbedding> embeddings;
        try
        {
            embeddings = await _aiRepository.GetImageEmbeddingsByOwnerAsync(userId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取用户图像嵌入失败: UserId={UserId}", userId);
            return [];
        }

        return RankByCosine(queryEmbedding, embeddings, IAIService.SemanticSimilarityThreshold, limit);
    }

    /// <summary>
    /// 余弦相似度排序（纯函数，便于测试；两侧向量均已归一化，点积即余弦相似度）
    /// </summary>
    internal static List<(string FileId, float Score)> RankByCosine(
        float[] queryEmbedding,
        List<ImageEmbedding> candidates,
        float threshold,
        int limit)
    {
        var scored = new List<(string FileId, float Score)>(candidates.Count);

        foreach (var candidate in candidates)
        {
            if (string.IsNullOrEmpty(candidate.Embedding)) continue;

            float[]? embedding;
            try
            {
                embedding = JsonSerializer.Deserialize<float[]>(candidate.Embedding);
            }
            catch (JsonException)
            {
                continue;
            }

            if (embedding is null || embedding.Length != queryEmbedding.Length) continue;

            var similarity = 0f;
            for (var i = 0; i < queryEmbedding.Length; i++)
            {
                similarity += queryEmbedding[i] * embedding[i];
            }

            if (similarity >= threshold)
            {
                scored.Add((candidate.FileId, similarity));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .ToList();
    }

    /// <summary>
    /// 从文本模型输出提取嵌入向量
    /// </summary>
    private static float[]? ExtractTextEmbedding(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results, int realLength)
    {
        // 优先 pooler 输出；否则 last_hidden_state 取 EOS 位；都没有则取第一个输出
        var chosen = results.FirstOrDefault(r => r.Name.Contains("pooler", StringComparison.OrdinalIgnoreCase))
                     ?? results.FirstOrDefault(r => r.Name.Contains("last_hidden", StringComparison.OrdinalIgnoreCase))
                     ?? results.FirstOrDefault();

        if (chosen is null) return null;

        var tensor = chosen.AsTensor<float>();
        var dimensions = tensor.Dimensions.ToArray();

        if (dimensions.Length == 2)
        {
            // [1, dim] 已是池化结果
            return [.. tensor];
        }

        if (dimensions.Length == 3)
        {
            // [1, seq, dim]：取 EOS 位（真实长度末位）
            var seqLength = dimensions[1];
            var eosIndex = Math.Min(Math.Max(realLength - 1, 0), seqLength - 1);
            return ExtractTokenRow(tensor, eosIndex);
        }

        if (dimensions.Length == 1)
        {
            return [.. tensor];
        }

        return null;
    }

    /// <summary>
    /// 从 [1, seq, dim] 张量取第 tokenIndex 行（图像侧为 CLS 位 0，文本侧为 EOS 位）
    /// </summary>
    internal static float[]? ExtractTokenRow(Tensor<float> tensor, int tokenIndex)
    {
        var dimensions = tensor.Dimensions.ToArray();
        if (dimensions.Length != 3) return null;

        var seqLength = dimensions[1];
        var dim = dimensions[2];
        if (tokenIndex < 0 || tokenIndex >= seqLength) return null;

        var row = new float[dim];
        for (var d = 0; d < dim; d++)
        {
            row[d] = tensor[0, tokenIndex, d];
        }

        return row;
    }

    private static long[] BuildPositionIds(int length)
    {
        var ids = new long[ClipTokenizer.ContextLength];
        for (var i = 0; i < length && i < ids.Length; i++) ids[i] = i;
        return ids;
    }

    private static NamedOnnxValue BuildIntInput(string name, long[] values, TensorElementType elementType)
    {
        return elementType switch
        {
            TensorElementType.Int64 => NamedOnnxValue.CreateFromTensor(name, BuildIntTensor<long>(values)),
            TensorElementType.Int32 => NamedOnnxValue.CreateFromTensor(name, BuildIntTensor<int>(values)),
            _ => throw new NotSupportedException($"不支持的输入元素类型: {elementType}")
        };
    }

    private static DenseTensor<T> BuildIntTensor<T>(long[] values)
    {
        var tensor = new DenseTensor<T>([1, values.Length]);
        for (var i = 0; i < values.Length; i++)
        {
            tensor[0, i] = (T)Convert.ChangeType(values[i], typeof(T));
        }

        return tensor;
    }

    /// <summary>
    /// 处理新上传的照片
    /// 
    /// 处理流程：
    /// 1. 检测人脸并提取特征向量
    /// 2. 保存人脸信息到数据库
    /// 3. 自动执行增量聚类，将人脸关联到现有人物或创建新人物
    /// 4. 获取图像嵌入向量（用于语义搜索）
    /// 5. 图像分类（自动标签）
    /// 6. 更新媒体元数据
    /// 
    /// 注意：只有在人脸检测模型可用时才会将照片标记为已处理
    /// </summary>
    public bool IsPhotoProcessingAvailable =>
        _modelManager.IsFaceDetectionAvailable || _modelManager.ClipImageSession != null;

    public async Task ProcessNewPhotoAsync(string fileId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("========== 开始处理照片: {FileId} ==========", fileId);

            // 单张照片要跑人脸检测 + CLIP 编码 + OCR 三步推理，客户端断开后
            // 应在步骤边界停下，而不是把整条流水线跑完。
            ct.ThrowIfCancellationRequested();
            
            // 检查模型可用性：人脸检测或 CLIP 图像编码器任一可用即继续处理
            // （仅装 CLIP 模型的部署也要能建语义索引，不能因无人脸模型整张跳过）
            var faceAvailable = _modelManager.IsFaceDetectionAvailable;
            var clipAvailable = _modelManager.ClipImageSession != null;
            if (!faceAvailable && !clipAvailable)
            {
                _logger.LogWarning("人脸检测与 CLIP 模型均不可用，跳过照片处理: {FileId}", fileId);
                return;
            }
            
            _logger.LogDebug("模型状态: 人脸检测={FaceAvailable}, CLIP={ClipAvailable}", faceAvailable, clipAvailable);
            
            var file = await _aiRepository.GetFileWithMetadataAsync(fileId);
            
            if (file == null)
            {
                _logger.LogWarning("文件不存在: {FileId}", fileId);
                return;
            }
            
            _logger.LogDebug("找到文件: {FileName}, 路径: {Path}", file.Name, file.PhysicalPath);
            
            // 读取图像数据
            if (!File.Exists(file.PhysicalPath))
            {
                _logger.LogWarning("物理文件不存在: {Path}", file.PhysicalPath);
                return;
            }
            
            var imageData = await File.ReadAllBytesAsync(file.PhysicalPath);
            _logger.LogDebug("读取图像数据成功，大小: {Size} 字节", imageData.Length);

            // 尺寸护栏：超限图片直接返回且不写 IsProcessed，
            // 保留"未处理"状态以便日后人工处理或调整上限后重试。
            if (!ImageDecodeGuard.IsWithinLimit(imageData))
            {
                _logger.LogWarning(
                    "图像尺寸超出可解码上限（>{MaxPixels} 像素），跳过处理且保持未处理状态: {Path}",
                    ImageDecodeGuard.MaxPixels, file.PhysicalPath);
                return;
            }

            ct.ThrowIfCancellationRequested();
            
            // 1. 检测人脸
            _logger.LogInformation("开始检测人脸: {FileName}", file.Name);
            var faces = await DetectFacesAsync(imageData);
            _logger.LogInformation("人脸检测完成: {FileName}, 检测到 {Count} 个人脸", file.Name, faces.Length);
            
            // 2. 保存人脸信息并收集用于增量聚类的数据
            // 重新分析先清掉该照片旧的人脸记录，否则重复分析会累积重复人脸
            await _aiRepository.DeleteFacesByPhotoIdAsync(fileId, ct);
            var faceEntities = new List<Face>();
            var faceEmbeddingsForClustering = new List<FaceEmbedding>();
            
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
                
                await _aiRepository.AddFaceAsync(faceEntity);
                faceEntities.Add(faceEntity);
                
                // 只有当嵌入向量有效时才添加到聚类列表
                if (face.Embedding != null && face.Embedding.Length > 0)
                {
                    faceEmbeddingsForClustering.Add(new FaceEmbedding(fileId, face.Embedding));
                }
            }
            
            // 人脸记录已由 AddFaceAsync 逐条持久化（PalORM 无变更跟踪）
            
            // 3. 自动执行增量聚类（核心修复：确保每次处理照片后都能正确创建或更新 Person 记录）
            if (faceEmbeddingsForClustering.Count > 0)
            {
                try
                {
                    _logger.LogDebug("开始增量聚类，照片: {FileId}, 人脸数: {FaceCount}", 
                        fileId, faceEmbeddingsForClustering.Count);
                    
                    // 调用增量聚类，将人脸与现有人物匹配或创建新人物
                    var personIds = await IncrementalClusterAsync(faceEmbeddingsForClustering, file.OwnerId);
                    
                    // 更新 Face 记录的 PersonId 字段
                    for (int i = 0; i < faceEntities.Count && i < personIds.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(personIds[i]))
                        {
                            faceEntities[i].PersonId = personIds[i];
                            _logger.LogDebug("人脸 {FaceId} 关联到人物 {PersonId}", 
                                faceEntities[i].Id, personIds[i]);
                        }
                    }
                    
                    // 显式回写 PersonId（PalORM 无变更跟踪，改属性不会自动落库）
                    await _aiRepository.UpdateFacesAsync(faceEntities);
                    
                    var associatedCount = personIds.Count(id => !string.IsNullOrEmpty(id));
                    _logger.LogInformation("增量聚类完成，照片: {FileId}, 关联人物数: {AssociatedCount}/{TotalFaces}", 
                        fileId, associatedCount, faceEntities.Count);
                }
                catch (Exception clusterEx)
                {
                    // 聚类失败不应影响照片处理的其他流程
                    // 人脸记录已保存，只是没有关联到人物
                    _logger.LogWarning(clusterEx, "增量聚类失败，照片: {FileId}，人脸记录已保存但未关联人物", fileId);
                }
            }
            
            // 4. 获取图像嵌入向量
            var imageEmbedding = await GetImageEmbeddingAsync(imageData);
            if (imageEmbedding.Length > 0)
            {
                var embeddingEntity = new ImageEmbedding
                {
                    FileId = fileId,
                    Embedding = JsonSerializer.Serialize(imageEmbedding)
                };
                
                // 检查是否已存在
                var existing = await _aiRepository.GetImageEmbeddingByFileIdAsync(fileId);
                
                if (existing != null)
                {
                    existing.Embedding = embeddingEntity.Embedding;
                    // PalORM 无变更跟踪：改属性必须显式落库，否则重算的向量永远不生效
                    await _aiRepository.UpdateImageEmbeddingAsync(existing);
                }
                else
                {
                    await _aiRepository.AddImageEmbeddingAsync(embeddingEntity);
                }
            }
            
            // 5. 图像分类（复用已算出的图像嵌入，避免二次推理；模型缺失时返回空标签）
            var tags = imageEmbedding.Length > 0
                ? await ClassifyImageAsync(imageEmbedding)
                : [];

            // 6. OCR 识别图中文字（模型不可用或识别失败时留空，不影响其他步骤）
            var ocrText = await RecognizeTextSafelyAsync(imageData);

            // 7. 更新媒体元数据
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
                file.MediaMetadata.OcrText = string.IsNullOrWhiteSpace(ocrText) ? null : ocrText;
                file.MediaMetadata.IsProcessed = true;
                await _aiRepository.UpdateMediaMetadataAsync(file.MediaMetadata);
            }

            await ReindexAfterOcrAsync(fileId, ocrText);

            _logger.LogInformation(
                "照片处理完成: {FileId}, 检测到 {FaceCount} 个人脸, OCR 文字 {OcrLength} 字符",
                fileId, faces.Length, ocrText?.Length ?? 0);
        }
        catch (OperationCanceledException)
        {
            // 取消不是处理失败，必须向上抛，否则端点会把中止当成「处理完成」
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "处理照片失败: {FileId}", fileId);
        }
    }

    /// <summary>
    /// 识别图片文字，异常与模型缺失都降级为空串（OCR 是增强能力，不阻断主流程）
    /// </summary>
    private async Task<string> RecognizeTextSafelyAsync(byte[] imageData)
    {
        try
        {
            var ocr = await _ocrService.RecognizeAsync(imageData);
            return ocr.Text;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OCR 识别异常，按无文字处理");
            return string.Empty;
        }
    }
    /// <summary>
    /// 对已入库的照片单独执行 OCR 并写回元数据，供手动触发端点使用。
    /// 返回识别到的文字；文件不存在时抛异常，识别失败返回空串。
    /// 识别成功后同步刷新全文索引，使 OCR 文字立即可被检索。
    /// </summary>
    public async Task<string> RunOcrForPhotoAsync(string fileId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var file = await _aiRepository.GetFileWithMetadataAsync(fileId)
            ?? throw new InvalidOperationException($"文件不存在: {fileId}");

        if (!File.Exists(file.PhysicalPath))
        {
            throw new InvalidOperationException($"物理文件不存在: {file.PhysicalPath}");
        }

        var imageData = await File.ReadAllBytesAsync(file.PhysicalPath, ct);

        // OCR 推理本身不可中断（单次推理秒级），在推理前后各检查一次
        ct.ThrowIfCancellationRequested();
        var ocrText = await RecognizeTextSafelyAsync(imageData);
        ct.ThrowIfCancellationRequested();

        if (file.MediaMetadata != null)
        {
            file.MediaMetadata.OcrText = string.IsNullOrWhiteSpace(ocrText) ? null : ocrText;
            // PalORM 每次操作自动提交，改实体属性本身不落库，必须显式 Update
            await _aiRepository.UpdateMediaMetadataAsync(file.MediaMetadata);
        }

        await ReindexAfterOcrAsync(fileId, ocrText);

        return ocrText;
    }

    /// <summary>
    /// OCR 写回后刷新该文件的全文索引。失败只记警告：夜间重建任务会兜底，
    /// 不应让索引问题把已经成功的 OCR 判失败。
    /// </summary>
    private async Task ReindexAfterOcrAsync(string fileId, string ocrText)
    {
        if (_fullTextSearchService is null) return;

        try
        {
            var fileItem = await _fileRepository.GetByIdAsync(fileId);
            if (fileItem is null || fileItem.IsDirectory) return;

            _fullTextSearchService.IndexFile(
                fileItem,
                string.IsNullOrWhiteSpace(ocrText) ? null : ocrText);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OCR 后刷新全文索引失败: {FileId}", fileId);
        }
    }

    /// <summary>
    /// 增量聚类 - 将新检测的人脸与现有人物进行匹配
    /// 
    /// 算法逻辑：
    /// 1. 获取用户所有现有人物的代表性嵌入向量
    /// 2. 对每个新人脸，计算与所有现有人物的余弦距离
    /// 3. 如果最小距离小于阈值（0.6），关联到该人物
    /// 4. 否则创建新人物
    /// </summary>
    /// <param name="newFaces">新检测到的人脸列表</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>每个人脸对应的 Person ID</returns>
    public async Task<string[]> IncrementalClusterAsync(List<FaceEmbedding> newFaces, string userId)
    {
        if (newFaces.Count == 0)
        {
            return [];
        }

        try
        {
            _logger.LogInformation("开始增量聚类，用户: {UserId}, 新人脸数: {Count}", userId, newFaces.Count);

            // 获取用户所有现有人物及其代表性嵌入向量
            var existingPersons = await _aiRepository.GetPersonsByOwnerWithEmbeddingAsync(userId);

            _logger.LogDebug("找到 {Count} 个现有人物", existingPersons.Count);

            // 解析现有人物的嵌入向量
            var personEmbeddings = new List<(Person Person, float[] Embedding)>();
            foreach (var person in existingPersons)
            {
                try
                {
                    var embedding = JsonSerializer.Deserialize<float[]>(person.RepresentativeEmbedding!);
                    if (embedding != null && embedding.Length > 0)
                    {
                        personEmbeddings.Add((person, embedding));
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "解析人物 {PersonId} 的嵌入向量失败", person.Id);
                }
            }

            var personIds = new string[newFaces.Count];

            // 对每个新人脸进行匹配
            for (int i = 0; i < newFaces.Count; i++)
            {
                var newFace = newFaces[i];
                
                // 验证嵌入向量有效性
                if (newFace.Embedding == null || newFace.Embedding.Length == 0)
                {
                    _logger.LogWarning("人脸 {Index} 的嵌入向量无效，跳过", i);
                    personIds[i] = string.Empty;
                    continue;
                }

                // 查找最匹配的现有人物
                var (HasMatch, PersonId, Distance) = FindBestMatchingPerson(newFace.Embedding, personEmbeddings);

                if (HasMatch)
                {
                    // 关联到现有人物
                    personIds[i] = PersonId!;
                    _logger.LogDebug("人脸 {Index} 匹配到现有人物 {PersonId}，距离: {Distance:F4}", 
                        i, PersonId, Distance);
                }
                else
                {
                    // 创建新人物
                    var newPerson = await CreateNewPersonAsync(newFace, userId);
                    personIds[i] = newPerson.Id;
                    
                    // 将新人物添加到匹配列表，以便后续人脸可以匹配到它
                    personEmbeddings.Add((newPerson, newFace.Embedding));
                    
                    _logger.LogDebug("人脸 {Index} 创建新人物 {PersonId}", i, newPerson.Id);
                }
            }

            var matchedCount = personIds.Count(id => !string.IsNullOrEmpty(id));
            var newPersonCount = personIds.Distinct().Count(id => !string.IsNullOrEmpty(id) && 
                !existingPersons.Any(p => p.Id == id));
            
            _logger.LogInformation("增量聚类完成，匹配 {MatchedCount} 个人脸，创建 {NewCount} 个新人物", 
                matchedCount, newPersonCount);

            return personIds;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "增量聚类失败，用户: {UserId}", userId);
            return new string[newFaces.Count];
        }
    }

    /// <summary>
    /// 查找最匹配的现有人物
    /// </summary>
    /// <param name="faceEmbedding">人脸嵌入向量</param>
    /// <param name="personEmbeddings">现有人物及其嵌入向量列表</param>
    /// <returns>匹配结果，包含是否匹配、人物 ID 和距离</returns>
    private (bool HasMatch, string? PersonId, float Distance) FindBestMatchingPerson(
        float[] faceEmbedding, 
        List<(Person Person, float[] Embedding)> personEmbeddings)
    {
        if (personEmbeddings.Count == 0)
        {
            return (false, null, float.MaxValue);
        }

        var bestMatch = (PersonId: (string?)null, Distance: float.MaxValue);

        foreach (var (person, embedding) in personEmbeddings)
        {
            var distance = CalculateCosineDistance(faceEmbedding, embedding);
            
            if (distance < bestMatch.Distance)
            {
                bestMatch = (person.Id, distance);
            }
        }

        // 检查是否满足阈值条件
        // 余弦距离 < 0.6 表示足够相似，应关联到该人物
        if (bestMatch.Distance < ClusteringEpsilon)
        {
            return (true, bestMatch.PersonId, bestMatch.Distance);
        }

        return (false, null, bestMatch.Distance);
    }

    /// <summary>
    /// 创建新人物
    /// </summary>
    /// <param name="face">人脸信息</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>新创建的人物实体</returns>
    private async Task<Person> CreateNewPersonAsync(FaceEmbedding face, string userId)
    {
        var newPerson = new Person
        {
            OwnerId = userId,
            CoverPhotoId = face.PhotoId,
            RepresentativeEmbedding = JsonSerializer.Serialize(face.Embedding),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _aiRepository.AddPersonAsync(newPerson);
        
        // 立即保存以获取 ID（如果使用数据库生成的 ID）
        // 由于我们使用 GUID，这里不需要立即保存
        
        return newPerson;
    }

    #region 私有方法

    private DenseTensor<float> PreprocessImageForDetection(Image<Rgb24> image)
    {
        // 调整大小
        image.Mutate(x => x.Resize(FaceDetectionInputSize, FaceDetectionInputSize));
        
        var tensor = new DenseTensor<float>([1, 3, FaceDetectionInputSize, FaceDetectionInputSize]);
        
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
        var tensor = new DenseTensor<float>([1, 3, FaceRecognitionInputSize, FaceRecognitionInputSize]);
        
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
        var tensor = new DenseTensor<float>([1, 3, ClipImageSize, ClipImageSize]);
        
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
        
        var scaleX = (float)originalWidth / FaceDetectionInputSize;
        var scaleY = (float)originalHeight / FaceDetectionInputSize;
        
        var dimensions = output.Dimensions.ToArray();
        _logger.LogDebug("YOLOv8-face 输出维度: [{Dims}]", string.Join(", ", dimensions));
        
        if (dimensions.Length < 2)
        {
            _logger.LogWarning("YOLOv8-face 输出维度不正确: {Length}", dimensions.Length);
            return faces;
        }
        
        // YOLOv8-face (lindevs) 输出格式: [1, 8400, 5] 或 [1, 5, 8400]
        // 每个检测: [x_center, y_center, width, height, confidence]
        int numDetections;
        int numAttributes;
        bool needsTranspose;
        
        if (dimensions.Length == 3)
        {
            // 判断是 [1, 8400, 5] 还是 [1, 5, 8400]
            if (dimensions[1] > dimensions[2])
            {
                // [1, 8400, 5] 格式
                numDetections = dimensions[1];
                numAttributes = dimensions[2];
                needsTranspose = false;
            }
            else
            {
                // [1, 5, 8400] 格式，需要转置
                numDetections = dimensions[2];
                numAttributes = dimensions[1];
                needsTranspose = true;
            }
        }
        else if (dimensions.Length == 2)
        {
            // [8400, 5] 格式
            numDetections = dimensions[0];
            numAttributes = dimensions[1];
            needsTranspose = false;
        }
        else
        {
            _logger.LogWarning("不支持的 YOLOv8-face 输出格式: [{Dims}]", string.Join(", ", dimensions));
            return faces;
        }
        
        _logger.LogDebug("解析参数: numDetections={NumDetections}, numAttributes={NumAttributes}, needsTranspose={NeedsTranspose}", 
            numDetections, numAttributes, needsTranspose);
        
        // 确保属性数量至少为 5 (x, y, w, h, confidence)
        if (numAttributes < 5)
        {
            _logger.LogWarning("YOLOv8-face 输出属性数量不足: {NumAttributes}", numAttributes);
            return faces;
        }
        
        for (int i = 0; i < numDetections; i++)
        {
            float xCenter, yCenter, width, height, confidence;
            
            if (dimensions.Length == 3)
            {
                if (needsTranspose)
                {
                    // [1, 5, 8400] 格式
                    xCenter = output[0, 0, i];
                    yCenter = output[0, 1, i];
                    width = output[0, 2, i];
                    height = output[0, 3, i];
                    confidence = output[0, 4, i];
                }
                else
                {
                    // [1, 8400, 5] 格式
                    xCenter = output[0, i, 0];
                    yCenter = output[0, i, 1];
                    width = output[0, i, 2];
                    height = output[0, i, 3];
                    confidence = output[0, i, 4];
                }
            }
            else
            {
                // [8400, 5] 格式
                xCenter = output[i, 0];
                yCenter = output[i, 1];
                width = output[i, 2];
                height = output[i, 3];
                confidence = output[i, 4];
            }
            
            if (confidence < FaceDetectionConfidenceThreshold)
                continue;
            
            // 将中心坐标转换为左上角坐标，并缩放到原始图像尺寸
            var x = (int)((xCenter - width / 2) * scaleX);
            var y = (int)((yCenter - height / 2) * scaleY);
            var w = (int)(width * scaleX);
            var h = (int)(height * scaleY);
            
            // 确保边界框在图像范围内
            x = Math.Max(0, x);
            y = Math.Max(0, y);
            w = Math.Min(w, originalWidth - x);
            h = Math.Min(h, originalHeight - y);
            
            if (w > 0 && h > 0)
            {
                faces.Add((new System.Drawing.Rectangle(x, y, w, h), confidence));
            }
        }
        
        _logger.LogDebug("检测到 {Count} 个候选人脸（NMS 前）", faces.Count);
        
        // NMS 去重
        faces = NonMaxSuppression(faces, FaceDetectionNmsThreshold);
        
        _logger.LogDebug("检测到 {Count} 个人脸（NMS 后）", faces.Count);
        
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
            return [];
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

    private async Task<string> GetOrCreatePersonForClusterAsync(List<FaceEmbedding> clusterFaces, string ownerId)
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
        
        // 查找是否有匹配的现有人物：只在该用户自己的人物里找，
        // 用全库匹配会把他人人脸并进本用户人物（跨用户人脸聚合）
        var existingPersons = await _aiRepository.GetPersonsByOwnerWithEmbeddingAsync(ownerId);
        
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
            OwnerId = ownerId,
            CoverPhotoId = clusterFaces.First().PhotoId,
            RepresentativeEmbedding = JsonSerializer.Serialize(avgEmbedding)
        };
        
        await _aiRepository.AddPersonAsync(newPerson);
        
        return newPerson.Id;
    }

    #endregion
}
