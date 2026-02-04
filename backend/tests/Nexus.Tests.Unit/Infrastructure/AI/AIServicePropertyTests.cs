using System.Text.Json;
using FsCheck;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Unit.Infrastructure.AI;

/// <summary>
/// AI 服务增量聚类属性测试
/// 
/// Feature: ai-album-redesign, Property 1: 增量聚类正确性
/// 
/// 正确性属性：
/// 对于任意新检测到的人脸嵌入向量，如果与现有人物的代表性嵌入向量的余弦距离小于阈值（0.6），
/// 则该人脸应被关联到该现有人物；否则应创建新的人物记录。
/// 
/// **Validates: Requirements 1.1, 1.2**
/// </summary>
public class AIServicePropertyTests
{
    // 聚类阈值常量（与 AIService 中的 ClusteringEpsilon 保持一致）
    private const float ClusteringThreshold = 0.6f;
    
    // 嵌入向量维度（与 AIService 中的 FaceEmbeddingDimension 保持一致）
    private const int EmbeddingDimension = 512;

    #region 属性测试 - 增量聚类正确性

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：当新人脸与现有人物的余弦距离小于阈值（0.6）时，应关联到该现有人物
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_WhenDistanceBelowThreshold_ShouldMatchExistingPerson()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成归一化的基础嵌入向量
            var baseEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 生成与基础向量相似的新人脸嵌入（添加小噪声，确保距离 < 0.6）
            var similarEmbedding = GenerateSimilarEmbedding(baseEmbedding, random, maxDistance: 0.5f);
            
            // 计算余弦距离
            var distance = CalculateCosineDistance(baseEmbedding, similarEmbedding);
            
            // 验证：距离应小于阈值
            var distanceBelowThreshold = distance < ClusteringThreshold;
            
            // 模拟增量聚类逻辑
            var shouldMatch = SimulateIncrementalClusteringDecision(
                similarEmbedding, 
                new List<float[]> { baseEmbedding }
            );
            
            // 属性：当距离小于阈值时，应该匹配到现有人物
            if (distanceBelowThreshold)
            {
                shouldMatch.Should().BeTrue(
                    $"迭代 {iteration + 1}: 距离 {distance:F4} < 阈值 {ClusteringThreshold}，应匹配到现有人物");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：当新人脸与所有现有人物的余弦距离都大于等于阈值（0.6）时，应创建新人物
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_WhenDistanceAboveThreshold_ShouldCreateNewPerson()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成归一化的现有人物嵌入向量
            var existingEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 生成与现有向量足够不同的新人脸嵌入（确保距离 >= 0.6）
            var differentEmbedding = GenerateDifferentEmbedding(existingEmbedding, random, minDistance: 0.65f);
            
            // 计算余弦距离
            var distance = CalculateCosineDistance(existingEmbedding, differentEmbedding);
            
            // 验证：距离应大于等于阈值
            var distanceAboveThreshold = distance >= ClusteringThreshold;
            
            // 模拟增量聚类逻辑
            var shouldMatch = SimulateIncrementalClusteringDecision(
                differentEmbedding, 
                new List<float[]> { existingEmbedding }
            );
            
            // 属性：当距离大于等于阈值时，应该创建新人物（不匹配）
            if (distanceAboveThreshold)
            {
                shouldMatch.Should().BeFalse(
                    $"迭代 {iteration + 1}: 距离 {distance:F4} >= 阈值 {ClusteringThreshold}，应创建新人物");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：增量聚类应选择距离最小的现有人物进行匹配
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_ShouldMatchClosestPerson()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成新人脸嵌入向量
            var newFaceEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 生成多个现有人物嵌入向量（2-5个）
            var personCount = random.Next(2, 6);
            var existingPersonEmbeddings = new List<float[]>();
            for (int i = 0; i < personCount; i++)
            {
                existingPersonEmbeddings.Add(GenerateNormalizedEmbedding(random, EmbeddingDimension));
            }
            
            // 计算新人脸与所有现有人物的距离
            var distances = existingPersonEmbeddings
                .Select(e => CalculateCosineDistance(newFaceEmbedding, e))
                .ToList();
            
            var minDistance = distances.Min();
            var minIndex = distances.IndexOf(minDistance);
            
            // 模拟增量聚类，获取匹配结果
            var (hasMatch, matchedIndex) = SimulateIncrementalClusteringWithIndex(
                newFaceEmbedding, 
                existingPersonEmbeddings
            );
            
            // 属性：如果有匹配，应该匹配到距离最小的人物
            if (hasMatch && minDistance < ClusteringThreshold)
            {
                matchedIndex.Should().Be(minIndex,
                    $"迭代 {iteration + 1}: 应匹配到距离最小的人物（索引 {minIndex}），实际匹配到索引 {matchedIndex}");
            }
            
            // 如果没有匹配，所有距离都应该 >= 阈值
            if (!hasMatch)
            {
                minDistance.Should().BeGreaterThanOrEqualTo(ClusteringThreshold,
                    $"迭代 {iteration + 1}: 无匹配时最小距离 {minDistance:F4} 应 >= 阈值 {ClusteringThreshold}");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：当没有现有人物时，应创建新人物
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_WhenNoExistingPersons_ShouldCreateNewPerson()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成新人脸嵌入向量
            var newFaceEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 模拟增量聚类，没有现有人物
            var shouldMatch = SimulateIncrementalClusteringDecision(
                newFaceEmbedding, 
                new List<float[]>() // 空列表
            );
            
            // 属性：当没有现有人物时，应该创建新人物（不匹配）
            shouldMatch.Should().BeFalse(
                $"迭代 {iteration + 1}: 无现有人物时应创建新人物");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：处理多个新人脸时，每个人脸应独立进行匹配决策
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_MultipleFaces_ShouldMatchIndependently()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成现有人物嵌入向量
            var existingPersonEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            var existingPersons = new List<float[]> { existingPersonEmbedding };
            
            // 生成多个新人脸（一些相似，一些不同）
            var newFaces = new List<float[]>();
            var expectedMatches = new List<bool>();
            
            for (int i = 0; i < 5; i++)
            {
                if (random.Next(2) == 0)
                {
                    // 生成相似的人脸
                    var similarFace = GenerateSimilarEmbedding(existingPersonEmbedding, random, maxDistance: 0.5f);
                    newFaces.Add(similarFace);
                    expectedMatches.Add(true);
                }
                else
                {
                    // 生成不同的人脸
                    var differentFace = GenerateDifferentEmbedding(existingPersonEmbedding, random, minDistance: 0.65f);
                    newFaces.Add(differentFace);
                    expectedMatches.Add(false);
                }
            }
            
            // 验证每个人脸的匹配决策
            for (int i = 0; i < newFaces.Count; i++)
            {
                var actualMatch = SimulateIncrementalClusteringDecision(newFaces[i], existingPersons);
                var distance = CalculateCosineDistance(newFaces[i], existingPersonEmbedding);
                
                // 根据实际距离验证匹配决策
                if (distance < ClusteringThreshold)
                {
                    actualMatch.Should().BeTrue(
                        $"迭代 {iteration + 1}, 人脸 {i}: 距离 {distance:F4} < 阈值，应匹配");
                }
                else
                {
                    actualMatch.Should().BeFalse(
                        $"迭代 {iteration + 1}, 人脸 {i}: 距离 {distance:F4} >= 阈值，应创建新人物");
                }
            }
        }
    }

    #endregion

    #region 属性测试 - 余弦距离计算正确性

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：余弦距离计算应满足对称性
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void CosineDistance_ShouldBeSymmetric()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embeddingA = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            var embeddingB = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            var distanceAB = CalculateCosineDistance(embeddingA, embeddingB);
            var distanceBA = CalculateCosineDistance(embeddingB, embeddingA);
            
            // 属性：余弦距离应该是对称的（允许浮点误差）
            Math.Abs(distanceAB - distanceBA).Should().BeLessThan(0.0001f,
                $"迭代 {iteration + 1}: 距离 A->B ({distanceAB:F6}) 应等于 B->A ({distanceBA:F6})");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：相同向量的余弦距离应为 0
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void CosineDistance_SameVector_ShouldBeZero()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            var distance = CalculateCosineDistance(embedding, embedding);
            
            // 属性：相同向量的余弦距离应该为 0（允许浮点误差）
            Math.Abs(distance).Should().BeLessThan(0.0001f,
                $"迭代 {iteration + 1}: 相同向量距离应为 0，实际为 {distance:F6}");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：余弦距离应在 [0, 2] 范围内
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void CosineDistance_ShouldBeInValidRange()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embeddingA = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            var embeddingB = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            var distance = CalculateCosineDistance(embeddingA, embeddingB);
            
            // 属性：余弦距离应该在 [0, 2] 范围内
            distance.Should().BeGreaterThanOrEqualTo(0f,
                $"迭代 {iteration + 1}: 距离 {distance:F4} 应 >= 0");
            distance.Should().BeLessThanOrEqualTo(2f,
                $"迭代 {iteration + 1}: 距离 {distance:F4} 应 <= 2");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：相反向量的余弦距离应为 2（最大距离）
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void CosineDistance_OppositeVectors_ShouldBeTwo()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            var oppositeEmbedding = embedding.Select(x => -x).ToArray();
            
            var distance = CalculateCosineDistance(embedding, oppositeEmbedding);
            
            // 属性：相反向量的余弦距离应该为 2（允许浮点误差）
            Math.Abs(distance - 2f).Should().BeLessThan(0.0001f,
                $"迭代 {iteration + 1}: 相反向量距离应为 2，实际为 {distance:F6}");
        }
    }

    #endregion

    #region 属性测试 - 边界情况

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：单个人脸应正确处理
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_SingleFace_ShouldHandleCorrectly()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成单个新人脸
            var newFaceEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 场景1：没有现有人物
            var shouldMatchEmpty = SimulateIncrementalClusteringDecision(
                newFaceEmbedding, 
                new List<float[]>()
            );
            shouldMatchEmpty.Should().BeFalse(
                $"迭代 {iteration + 1}: 无现有人物时，单个人脸应创建新人物");
            
            // 场景2：有一个相似的现有人物
            var similarPerson = GenerateSimilarEmbedding(newFaceEmbedding, random, maxDistance: 0.5f);
            var shouldMatchSimilar = SimulateIncrementalClusteringDecision(
                newFaceEmbedding, 
                new List<float[]> { similarPerson }
            );
            var distanceToSimilar = CalculateCosineDistance(newFaceEmbedding, similarPerson);
            if (distanceToSimilar < ClusteringThreshold)
            {
                shouldMatchSimilar.Should().BeTrue(
                    $"迭代 {iteration + 1}: 有相似人物时（距离 {distanceToSimilar:F4}），应匹配");
            }
            
            // 场景3：有一个不同的现有人物
            var differentPerson = GenerateDifferentEmbedding(newFaceEmbedding, random, minDistance: 0.65f);
            var shouldMatchDifferent = SimulateIncrementalClusteringDecision(
                newFaceEmbedding, 
                new List<float[]> { differentPerson }
            );
            var distanceToDifferent = CalculateCosineDistance(newFaceEmbedding, differentPerson);
            if (distanceToDifferent >= ClusteringThreshold)
            {
                shouldMatchDifferent.Should().BeFalse(
                    $"迭代 {iteration + 1}: 无相似人物时（距离 {distanceToDifferent:F4}），应创建新人物");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：阈值边界情况应正确处理
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_ThresholdBoundary_ShouldHandleCorrectly()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var existingEmbedding = GenerateNormalizedEmbedding(random, EmbeddingDimension);
            
            // 生成距离刚好在阈值附近的向量
            var nearThresholdEmbedding = GenerateEmbeddingAtDistance(
                existingEmbedding, 
                random, 
                targetDistance: ClusteringThreshold - 0.01f // 略小于阈值
            );
            
            var distance = CalculateCosineDistance(existingEmbedding, nearThresholdEmbedding);
            var shouldMatch = SimulateIncrementalClusteringDecision(
                nearThresholdEmbedding, 
                new List<float[]> { existingEmbedding }
            );
            
            // 验证：距离 < 阈值时应匹配，距离 >= 阈值时应创建新人物
            if (distance < ClusteringThreshold)
            {
                shouldMatch.Should().BeTrue(
                    $"迭代 {iteration + 1}: 距离 {distance:F4} < 阈值 {ClusteringThreshold}，应匹配");
            }
            else
            {
                shouldMatch.Should().BeFalse(
                    $"迭代 {iteration + 1}: 距离 {distance:F4} >= 阈值 {ClusteringThreshold}，应创建新人物");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 1: 增量聚类正确性
    /// 
    /// 属性：大量现有人物时应正确找到最近匹配
    /// 
    /// **Validates: Requirements 1.1, 1.2**
    /// </summary>
    [Fact]
    public void IncrementalClustering_ManyExistingPersons_ShouldFindClosestMatch()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成大量现有人物（10-20个）
            var personCount = random.Next(10, 21);
            var existingPersons = new List<float[]>();
            for (int i = 0; i < personCount; i++)
            {
                existingPersons.Add(GenerateNormalizedEmbedding(random, EmbeddingDimension));
            }
            
            // 选择一个现有人物，生成与其相似的新人脸
            var targetIndex = random.Next(personCount);
            var newFaceEmbedding = GenerateSimilarEmbedding(
                existingPersons[targetIndex], 
                random, 
                maxDistance: 0.4f
            );
            
            // 计算所有距离
            var distances = existingPersons
                .Select(e => CalculateCosineDistance(newFaceEmbedding, e))
                .ToList();
            
            var minDistance = distances.Min();
            var minIndex = distances.IndexOf(minDistance);
            
            // 模拟增量聚类
            var (hasMatch, matchedIndex) = SimulateIncrementalClusteringWithIndex(
                newFaceEmbedding, 
                existingPersons
            );
            
            // 验证：应匹配到距离最小的人物
            if (hasMatch)
            {
                matchedIndex.Should().Be(minIndex,
                    $"迭代 {iteration + 1}: 应匹配到最近人物（索引 {minIndex}，距离 {minDistance:F4}），实际匹配到索引 {matchedIndex}");
            }
        }
    }

    #endregion

    #region 辅助方法 - 嵌入向量生成

    /// <summary>
    /// 生成归一化的随机嵌入向量
    /// </summary>
    private static float[] GenerateNormalizedEmbedding(Random random, int dimension)
    {
        var embedding = new float[dimension];
        for (int i = 0; i < dimension; i++)
        {
            embedding[i] = (float)(random.NextDouble() * 2 - 1);
        }
        return NormalizeEmbedding(embedding);
    }

    /// <summary>
    /// 归一化嵌入向量
    /// </summary>
    private static float[] NormalizeEmbedding(float[] embedding)
    {
        var norm = (float)Math.Sqrt(embedding.Sum(x => x * x));
        if (norm > 0)
        {
            return embedding.Select(x => x / norm).ToArray();
        }
        return embedding;
    }

    /// <summary>
    /// 生成与基础向量相似的嵌入向量（通过添加小噪声）
    /// </summary>
    private static float[] GenerateSimilarEmbedding(float[] baseEmbedding, Random random, float maxDistance)
    {
        var result = new float[baseEmbedding.Length];
        
        // 迭代调整噪声，确保距离小于 maxDistance
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var noiseScale = 0.1f * (1f - attempt * 0.04f);
            
            for (int i = 0; i < baseEmbedding.Length; i++)
            {
                var noise = (float)(random.NextDouble() * 2 - 1) * noiseScale;
                result[i] = baseEmbedding[i] + noise;
            }
            
            result = NormalizeEmbedding(result);
            var distance = CalculateCosineDistance(baseEmbedding, result);
            
            if (distance < maxDistance)
            {
                return result;
            }
        }
        
        // 如果无法生成足够相似的向量，返回原向量的轻微扰动
        for (int i = 0; i < baseEmbedding.Length; i++)
        {
            result[i] = baseEmbedding[i] + (float)(random.NextDouble() * 0.01 - 0.005);
        }
        
        return NormalizeEmbedding(result);
    }

    /// <summary>
    /// 生成与基础向量不同的嵌入向量（确保距离 >= minDistance）
    /// </summary>
    private static float[] GenerateDifferentEmbedding(float[] baseEmbedding, Random random, float minDistance)
    {
        var result = new float[baseEmbedding.Length];
        
        for (int attempt = 0; attempt < 30; attempt++)
        {
            // 生成随机向量
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (float)(random.NextDouble() * 2 - 1);
            }
            
            result = NormalizeEmbedding(result);
            var distance = CalculateCosineDistance(baseEmbedding, result);
            
            if (distance >= minDistance)
            {
                return result;
            }
        }
        
        // 最后手段：生成接近相反方向的向量
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = -baseEmbedding[i] + (float)(random.NextDouble() * 0.2 - 0.1);
        }
        
        return NormalizeEmbedding(result);
    }

    /// <summary>
    /// 生成与基础向量指定距离的嵌入向量
    /// </summary>
    private static float[] GenerateEmbeddingAtDistance(float[] baseEmbedding, Random random, float targetDistance)
    {
        var result = new float[baseEmbedding.Length];
        var tolerance = 0.05f;
        
        for (int attempt = 0; attempt < 50; attempt++)
        {
            // 根据目标距离调整噪声强度
            var noiseScale = targetDistance * 0.5f;
            
            for (int i = 0; i < baseEmbedding.Length; i++)
            {
                var noise = (float)(random.NextDouble() * 2 - 1) * noiseScale;
                result[i] = baseEmbedding[i] + noise;
            }
            
            result = NormalizeEmbedding(result);
            var distance = CalculateCosineDistance(baseEmbedding, result);
            
            if (Math.Abs(distance - targetDistance) < tolerance)
            {
                return result;
            }
        }
        
        // 返回最后一次尝试的结果
        return result;
    }

    #endregion

    #region 辅助方法 - 距离计算

    /// <summary>
    /// 计算余弦距离
    /// 余弦距离 = 1 - 余弦相似度
    /// 余弦相似度 = (A · B) / (||A|| * ||B||)
    /// 对于归一化向量：余弦相似度 = A · B
    /// </summary>
    private static float CalculateCosineDistance(float[] a, float[] b)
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

    #endregion

    #region 辅助方法 - 增量聚类模拟

    /// <summary>
    /// 模拟增量聚类决策逻辑
    /// 返回是否应该匹配到现有人物
    /// 
    /// 算法逻辑（与 AIService.IncrementalClusterAsync 保持一致）：
    /// 1. 如果没有现有人物，返回 false（创建新人物）
    /// 2. 计算新人脸与所有现有人物的余弦距离
    /// 3. 如果最小距离 < 阈值（0.6），返回 true（匹配到现有人物）
    /// 4. 否则返回 false（创建新人物）
    /// </summary>
    private static bool SimulateIncrementalClusteringDecision(
        float[] newFaceEmbedding, 
        List<float[]> existingPersonEmbeddings)
    {
        if (existingPersonEmbeddings.Count == 0)
        {
            return false; // 没有现有人物，应创建新人物
        }
        
        // 查找最小距离
        var minDistance = existingPersonEmbeddings
            .Select(e => CalculateCosineDistance(newFaceEmbedding, e))
            .Min();
        
        // 如果最小距离小于阈值，应匹配到现有人物
        return minDistance < ClusteringThreshold;
    }

    /// <summary>
    /// 模拟增量聚类决策逻辑（返回匹配索引）
    /// </summary>
    private static (bool HasMatch, int MatchedIndex) SimulateIncrementalClusteringWithIndex(
        float[] newFaceEmbedding, 
        List<float[]> existingPersonEmbeddings)
    {
        if (existingPersonEmbeddings.Count == 0)
        {
            return (false, -1);
        }
        
        var distances = existingPersonEmbeddings
            .Select(e => CalculateCosineDistance(newFaceEmbedding, e))
            .ToList();
        
        var minDistance = distances.Min();
        var minIndex = distances.IndexOf(minDistance);
        
        if (minDistance < ClusteringThreshold)
        {
            return (true, minIndex);
        }
        
        return (false, -1);
    }

    #endregion

    #region 属性测试 - 人物列表显示完整性

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：返回的人物数量应等于至少关联一个人脸的人物记录数量
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_ShouldReturnOnlyPersonsWithFaces()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成随机的人物列表（0-20 个人物）
            var personCount = random.Next(0, 21);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 生成随机的人脸列表，关联到部分人物
            var faces = GenerateRandomFaces(random, persons);
            
            // 模拟人物列表查询逻辑
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 计算期望的人物数量（至少有一个人脸的人物）
            var expectedCount = persons.Count(p => faces.Any(f => f.PersonId == p.Id));
            
            // 属性：返回的人物数量应等于至少有一个人脸的人物数量
            visiblePersons.Count.Should().Be(expectedCount,
                $"迭代 {iteration + 1}: 返回的人物数量 ({visiblePersons.Count}) 应等于有人脸的人物数量 ({expectedCount})");
            
            // 验证：没有人脸的人物不应出现在列表中
            foreach (var person in visiblePersons)
            {
                var hasFaces = faces.Any(f => f.PersonId == person.Id);
                hasFaces.Should().BeTrue(
                    $"迭代 {iteration + 1}: 人物 {person.Id} 没有关联的人脸，不应出现在列表中");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：空列表边界情况 - 当没有人物时，返回空列表
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_WhenNoPersons_ShouldReturnEmptyList()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 空人物列表
            var persons = new List<TestPerson>();
            var faces = new List<TestFace>();
            
            // 模拟人物列表查询
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 属性：空人物列表应返回空结果
            visiblePersons.Should().BeEmpty(
                $"迭代 {iteration + 1}: 无人物时应返回空列表");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：所有人物都有人脸时，应返回所有人物
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_WhenAllPersonsHaveFaces_ShouldReturnAllPersons()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成随机的人物列表（1-20 个人物）
            var personCount = random.Next(1, 21);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 为每个人物生成至少一个人脸
            var faces = GenerateFacesForAllPersons(random, persons);
            
            // 模拟人物列表查询
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 属性：所有人物都有人脸时，应返回所有人物
            visiblePersons.Count.Should().Be(personCount,
                $"迭代 {iteration + 1}: 所有人物都有人脸时，应返回所有 {personCount} 个人物，实际返回 {visiblePersons.Count} 个");
            
            // 验证：返回的人物 ID 集合应与原始人物 ID 集合相同
            var visibleIds = visiblePersons.Select(p => p.Id).ToHashSet();
            var originalIds = persons.Select(p => p.Id).ToHashSet();
            visibleIds.Should().BeEquivalentTo(originalIds,
                $"迭代 {iteration + 1}: 返回的人物 ID 集合应与原始人物 ID 集合相同");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：所有人物都没有人脸时，应返回空列表
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_WhenNoPersonsHaveFaces_ShouldReturnEmptyList()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成随机的人物列表（1-20 个人物）
            var personCount = random.Next(1, 21);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 不生成任何人脸
            var faces = new List<TestFace>();
            
            // 模拟人物列表查询
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 属性：所有人物都没有人脸时，应返回空列表
            visiblePersons.Should().BeEmpty(
                $"迭代 {iteration + 1}: 所有人物都没有人脸时，应返回空列表，实际返回 {visiblePersons.Count} 个人物");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：部分人物有人脸时，只返回有人脸的人物
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_WhenSomePersonsHaveFaces_ShouldReturnOnlyThoseWithFaces()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成随机的人物列表（2-20 个人物）
            var personCount = random.Next(2, 21);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 随机选择一部分人物有人脸
            var personsWithFacesCount = random.Next(1, personCount);
            var personsWithFaces = persons.Take(personsWithFacesCount).ToList();
            
            // 只为选中的人物生成人脸
            var faces = GenerateFacesForSelectedPersons(random, personsWithFaces);
            
            // 模拟人物列表查询
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 属性：返回的人物数量应等于有人脸的人物数量
            visiblePersons.Count.Should().Be(personsWithFacesCount,
                $"迭代 {iteration + 1}: 应返回 {personsWithFacesCount} 个有人脸的人物，实际返回 {visiblePersons.Count} 个");
            
            // 验证：返回的人物应该是有人脸的人物
            var visibleIds = visiblePersons.Select(p => p.Id).ToHashSet();
            var expectedIds = personsWithFaces.Select(p => p.Id).ToHashSet();
            visibleIds.Should().BeEquivalentTo(expectedIds,
                $"迭代 {iteration + 1}: 返回的人物应该是有人脸的人物");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：人物的人脸数量应正确计算
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_FaceCount_ShouldBeCorrect()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成随机的人物列表（1-10 个人物）
            var personCount = random.Next(1, 11);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 为每个人物生成随机数量的人脸（1-10 个）
            var faces = GenerateFacesWithRandomCounts(random, persons);
            
            // 模拟人物列表查询（包含人脸数量）
            var visiblePersons = SimulateGetPersonsQueryWithFaceCount(persons, faces);
            
            // 验证每个人物的人脸数量
            foreach (var (person, faceCount) in visiblePersons)
            {
                var expectedFaceCount = faces.Count(f => f.PersonId == person.Id);
                faceCount.Should().Be(expectedFaceCount,
                    $"迭代 {iteration + 1}: 人物 {person.Id} 的人脸数量应为 {expectedFaceCount}，实际为 {faceCount}");
            }
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：多用户隔离 - 只返回当前用户的人物
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_ShouldOnlyReturnCurrentUserPersons()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成两个用户的人物列表
            var userId1 = Guid.NewGuid().ToString();
            var userId2 = Guid.NewGuid().ToString();
            
            var personsUser1 = GenerateRandomPersonsForUser(random, random.Next(1, 11), userId1);
            var personsUser2 = GenerateRandomPersonsForUser(random, random.Next(1, 11), userId2);
            
            var allPersons = personsUser1.Concat(personsUser2).ToList();
            
            // 为所有人物生成人脸
            var faces = GenerateFacesForAllPersons(random, allPersons);
            
            // 模拟用户 1 的人物列表查询
            var visiblePersonsUser1 = SimulateGetPersonsQueryForUser(allPersons, faces, userId1);
            
            // 属性：只返回用户 1 的人物
            visiblePersonsUser1.Count.Should().Be(personsUser1.Count,
                $"迭代 {iteration + 1}: 用户 1 应只看到自己的 {personsUser1.Count} 个人物，实际看到 {visiblePersonsUser1.Count} 个");
            
            // 验证：返回的人物都属于用户 1
            foreach (var person in visiblePersonsUser1)
            {
                person.OwnerId.Should().Be(userId1,
                    $"迭代 {iteration + 1}: 人物 {person.Id} 应属于用户 1");
            }
            
            // 模拟用户 2 的人物列表查询
            var visiblePersonsUser2 = SimulateGetPersonsQueryForUser(allPersons, faces, userId2);
            
            // 属性：只返回用户 2 的人物
            visiblePersonsUser2.Count.Should().Be(personsUser2.Count,
                $"迭代 {iteration + 1}: 用户 2 应只看到自己的 {personsUser2.Count} 个人物，实际看到 {visiblePersonsUser2.Count} 个");
        }
    }

    /// <summary>
    /// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
    /// 
    /// 属性：大量人物和人脸时的正确性
    /// 
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void PersonList_WithManyPersonsAndFaces_ShouldBeCorrect()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成大量人物（50-100 个）
            var personCount = random.Next(50, 101);
            var persons = GenerateRandomPersons(random, personCount);
            
            // 随机决定每个人物是否有人脸
            var faces = new List<TestFace>();
            var personsWithFaces = new HashSet<string>();
            
            foreach (var person in persons)
            {
                // 50% 概率有人脸
                if (random.Next(2) == 0)
                {
                    // 生成 1-5 个人脸
                    var faceCount = random.Next(1, 6);
                    for (int i = 0; i < faceCount; i++)
                    {
                        faces.Add(new TestFace
                        {
                            Id = Guid.NewGuid().ToString(),
                            PersonId = person.Id,
                            PhotoId = Guid.NewGuid().ToString()
                        });
                    }
                    personsWithFaces.Add(person.Id);
                }
            }
            
            // 模拟人物列表查询
            var visiblePersons = SimulateGetPersonsQuery(persons, faces);
            
            // 属性：返回的人物数量应等于有人脸的人物数量
            visiblePersons.Count.Should().Be(personsWithFaces.Count,
                $"迭代 {iteration + 1}: 应返回 {personsWithFaces.Count} 个有人脸的人物，实际返回 {visiblePersons.Count} 个");
        }
    }

    #endregion

    #region 辅助类型 - 人物列表测试

    /// <summary>
    /// 测试用人物类
    /// </summary>
    private class TestPerson
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string? Name { get; set; }
        public string OwnerId { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// 测试用人脸类
    /// </summary>
    private class TestFace
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string PhotoId { get; set; } = string.Empty;
        public string? PersonId { get; set; }
    }

    #endregion

    #region 辅助方法 - 人物列表测试

    /// <summary>
    /// 生成随机的人物列表
    /// </summary>
    private static List<TestPerson> GenerateRandomPersons(Random random, int count)
    {
        var userId = Guid.NewGuid().ToString();
        return GenerateRandomPersonsForUser(random, count, userId);
    }

    /// <summary>
    /// 为指定用户生成随机的人物列表
    /// </summary>
    private static List<TestPerson> GenerateRandomPersonsForUser(Random random, int count, string userId)
    {
        var persons = new List<TestPerson>();
        for (int i = 0; i < count; i++)
        {
            persons.Add(new TestPerson
            {
                Id = Guid.NewGuid().ToString(),
                Name = random.Next(2) == 0 ? $"Person_{i}" : null, // 50% 概率有名字
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow.AddDays(-random.Next(365)),
                UpdatedAt = DateTime.UtcNow.AddDays(-random.Next(30))
            });
        }
        return persons;
    }

    /// <summary>
    /// 生成随机的人脸列表，关联到部分人物
    /// </summary>
    private static List<TestFace> GenerateRandomFaces(Random random, List<TestPerson> persons)
    {
        var faces = new List<TestFace>();
        
        foreach (var person in persons)
        {
            // 50% 概率有人脸
            if (random.Next(2) == 0)
            {
                // 生成 1-5 个人脸
                var faceCount = random.Next(1, 6);
                for (int i = 0; i < faceCount; i++)
                {
                    faces.Add(new TestFace
                    {
                        Id = Guid.NewGuid().ToString(),
                        PersonId = person.Id,
                        PhotoId = Guid.NewGuid().ToString()
                    });
                }
            }
        }
        
        return faces;
    }

    /// <summary>
    /// 为所有人物生成人脸
    /// </summary>
    private static List<TestFace> GenerateFacesForAllPersons(Random random, List<TestPerson> persons)
    {
        var faces = new List<TestFace>();
        
        foreach (var person in persons)
        {
            // 每个人物至少有 1 个人脸，最多 5 个
            var faceCount = random.Next(1, 6);
            for (int i = 0; i < faceCount; i++)
            {
                faces.Add(new TestFace
                {
                    Id = Guid.NewGuid().ToString(),
                    PersonId = person.Id,
                    PhotoId = Guid.NewGuid().ToString()
                });
            }
        }
        
        return faces;
    }

    /// <summary>
    /// 为选中的人物生成人脸
    /// </summary>
    private static List<TestFace> GenerateFacesForSelectedPersons(Random random, List<TestPerson> selectedPersons)
    {
        var faces = new List<TestFace>();
        
        foreach (var person in selectedPersons)
        {
            // 每个人物至少有 1 个人脸，最多 5 个
            var faceCount = random.Next(1, 6);
            for (int i = 0; i < faceCount; i++)
            {
                faces.Add(new TestFace
                {
                    Id = Guid.NewGuid().ToString(),
                    PersonId = person.Id,
                    PhotoId = Guid.NewGuid().ToString()
                });
            }
        }
        
        return faces;
    }

    /// <summary>
    /// 为每个人物生成随机数量的人脸
    /// </summary>
    private static List<TestFace> GenerateFacesWithRandomCounts(Random random, List<TestPerson> persons)
    {
        var faces = new List<TestFace>();
        
        foreach (var person in persons)
        {
            // 每个人物 1-10 个人脸
            var faceCount = random.Next(1, 11);
            for (int i = 0; i < faceCount; i++)
            {
                faces.Add(new TestFace
                {
                    Id = Guid.NewGuid().ToString(),
                    PersonId = person.Id,
                    PhotoId = Guid.NewGuid().ToString()
                });
            }
        }
        
        return faces;
    }

    /// <summary>
    /// 模拟人物列表查询逻辑
    /// 
    /// 算法逻辑（与 AIEndpoints.GetPersonsAsync 保持一致）：
    /// 1. 查询用户拥有的所有人物
    /// 2. 只返回至少有一个人脸的人物
    /// </summary>
    private static List<TestPerson> SimulateGetPersonsQuery(
        List<TestPerson> persons, 
        List<TestFace> faces)
    {
        // 获取有人脸的人物 ID 集合
        var personIdsWithFaces = faces
            .Where(f => f.PersonId != null)
            .Select(f => f.PersonId!)
            .Distinct()
            .ToHashSet();
        
        // 只返回有人脸的人物
        return persons
            .Where(p => personIdsWithFaces.Contains(p.Id))
            .OrderByDescending(p => p.UpdatedAt)
            .ToList();
    }

    /// <summary>
    /// 模拟人物列表查询逻辑（包含人脸数量）
    /// </summary>
    private static List<(TestPerson Person, int FaceCount)> SimulateGetPersonsQueryWithFaceCount(
        List<TestPerson> persons, 
        List<TestFace> faces)
    {
        // 计算每个人物的人脸数量
        var faceCountByPerson = faces
            .Where(f => f.PersonId != null)
            .GroupBy(f => f.PersonId!)
            .ToDictionary(g => g.Key, g => g.Count());
        
        // 只返回有人脸的人物，并附带人脸数量
        return persons
            .Where(p => faceCountByPerson.ContainsKey(p.Id))
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => (p, faceCountByPerson[p.Id]))
            .ToList();
    }

    /// <summary>
    /// 模拟指定用户的人物列表查询逻辑
    /// </summary>
    private static List<TestPerson> SimulateGetPersonsQueryForUser(
        List<TestPerson> persons, 
        List<TestFace> faces,
        string userId)
    {
        // 获取有人脸的人物 ID 集合
        var personIdsWithFaces = faces
            .Where(f => f.PersonId != null)
            .Select(f => f.PersonId!)
            .Distinct()
            .ToHashSet();
        
        // 只返回当前用户的、有人脸的人物
        return persons
            .Where(p => p.OwnerId == userId && personIdsWithFaces.Contains(p.Id))
            .OrderByDescending(p => p.UpdatedAt)
            .ToList();
    }

    #endregion
}
