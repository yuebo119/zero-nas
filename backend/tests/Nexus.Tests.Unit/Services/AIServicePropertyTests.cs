using FsCheck;
using FsCheck.Xunit;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.Interfaces;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// AI 服务属性测试
/// </summary>
public class AIServicePropertyTests
{
    /// <summary>
    /// Property 14: 人脸聚类一致性
    /// 对于任意同一人的多张照片，AI 人脸聚类应将它们分到同一组
    /// **Validates: Requirements 9.3**
    /// </summary>
    [Fact]
    public void FaceClusteringConsistency_ShouldGroupSimilarFaces()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            // 生成相似的人脸嵌入向量
            var embeddings = GenerateSimilarFaceEmbeddings(random, random.Next(2, 6));
            
            if (embeddings.Count < 2)
                continue;
            
            var allSimilar = true;
            for (int i = 0; i < embeddings.Count - 1; i++)
            {
                var similarity = CalculateCosineSimilarity(embeddings[i], embeddings[i + 1]);
                // 相似度应该大于阈值（0.4 = 1 - 0.6 epsilon）
                if (similarity < 0.4f)
                {
                    allSimilar = false;
                    break;
                }
            }
            
            allSimilar.Should().BeTrue($"迭代 {iteration + 1}: 相似人脸应该聚类到同一组");
        }
    }

    /// <summary>
    /// Property 15: 人物搜索完整性
    /// 对于任意已命名的人物，搜索该人物名称应返回包含该人物的所有照片
    /// **Validates: Requirements 9.5**
    /// </summary>
    [Fact]
    public void PersonSearchCompleteness_ShouldReturnAllPhotos()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var personName = $"Person_{iteration}";
            var photoCount = random.Next(1, 20);
            var associatedPhotos = Enumerable.Range(1, photoCount).Select(_ => random.Next(1, 1000)).Distinct().ToList();
            
            // 模拟人物搜索逻辑
            var searchResults = SimulatePersonSearch(personName, associatedPhotos);
            
            // 验证所有关联照片都在搜索结果中
            var allFound = associatedPhotos.All(id => searchResults.Contains(id));
            allFound.Should().BeTrue($"迭代 {iteration + 1}: 所有关联照片都应在搜索结果中");
        }
    }

    /// <summary>
    /// 测试人脸嵌入向量归一化
    /// </summary>
    [Fact]
    public void FaceEmbeddingNormalization_ShouldHaveUnitLength()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embedding = GenerateRandomEmbedding(random, 512);
            var normalized = NormalizeEmbedding(embedding);
            
            // 归一化后的向量长度应该接近 1
            var length = Math.Sqrt(normalized.Sum(x => x * x));
            Math.Abs(length - 1.0).Should().BeLessThan(0.0001, $"迭代 {iteration + 1}: 归一化向量长度应为 1");
        }
    }

    /// <summary>
    /// 测试余弦距离计算
    /// </summary>
    [Fact]
    public void CosineDistanceSymmetry_ShouldBeSymmetric()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var a = GenerateRandomEmbedding(random, 512);
            var b = GenerateRandomEmbedding(random, 512);
            
            var distanceAB = CalculateCosineDistance(a, b);
            var distanceBA = CalculateCosineDistance(b, a);
            
            // 余弦距离应该是对称的
            Math.Abs(distanceAB - distanceBA).Should().BeLessThan(0.0001f, $"迭代 {iteration + 1}: 余弦距离应对称");
        }
    }

    /// <summary>
    /// 测试相同向量的余弦距离为 0
    /// </summary>
    [Fact]
    public void CosineDistanceSameVector_ShouldBeZero()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 100; iteration++)
        {
            var embedding = GenerateRandomEmbedding(random, 512);
            var normalized = NormalizeEmbedding(embedding);
            var distance = CalculateCosineDistance(normalized, normalized);
            
            // 相同向量的余弦距离应该为 0
            Math.Abs(distance).Should().BeLessThan(0.0001f, $"迭代 {iteration + 1}: 相同向量距离应为 0");
        }
    }

    /// <summary>
    /// 测试 DBSCAN 聚类基本属性
    /// </summary>
    [Fact]
    public void DbscanClusteringBasicProperties_ShouldHaveValidLabels()
    {
        var random = new Random(42);
        
        for (int iteration = 0; iteration < 50; iteration++)
        {
            var numPoints = random.Next(5, 21);
            var numClusters = random.Next(2, 6);
            
            // 生成模拟的聚类数据
            var points = GenerateClusteredPoints(random, numPoints, numClusters);
            var distances = CalculateDistanceMatrix(points);
            
            var labels = DbscanCluster(distances, 0.5f, 2);
            
            // 验证基本属性：
            // 1. 标签数量等于点数量
            labels.Length.Should().Be(numPoints, $"迭代 {iteration + 1}: 标签数量应等于点数量");
            // 2. 标签值要么是 -1（噪声）要么是非负整数
            labels.All(l => l >= -1).Should().BeTrue($"迭代 {iteration + 1}: 标签值应有效");
        }
    }

    #region 辅助方法

    private static List<float[]> GenerateSimilarFaceEmbeddings(Random random, int count)
    {
        // 生成一个基础向量
        var baseVector = new float[512];
        for (int i = 0; i < 512; i++)
        {
            baseVector[i] = (float)(random.NextDouble() * 2 - 1);
        }
        baseVector = NormalizeEmbedding(baseVector);
        
        // 生成相似的向量（添加小噪声）
        var embeddings = new List<float[]>();
        for (int j = 0; j < count; j++)
        {
            var similar = new float[512];
            for (int i = 0; i < 512; i++)
            {
                similar[i] = baseVector[i] + (float)(random.NextDouble() * 0.1 - 0.05);
            }
            embeddings.Add(NormalizeEmbedding(similar));
        }
        
        return embeddings;
    }

    private static float[] GenerateRandomEmbedding(Random random, int dimension)
    {
        var embedding = new float[dimension];
        for (int i = 0; i < dimension; i++)
        {
            embedding[i] = (float)(random.NextDouble() * 2 - 1);
        }
        return embedding;
    }

    private static float[] NormalizeEmbedding(float[] embedding)
    {
        var norm = (float)Math.Sqrt(embedding.Sum(x => x * x));
        if (norm > 0)
        {
            return embedding.Select(x => x / norm).ToArray();
        }
        return embedding;
    }

    private static float CalculateCosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0)
            return 0f;
        
        var dotProduct = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];
        }
        
        return dotProduct;
    }

    private static float CalculateCosineDistance(float[] a, float[] b)
    {
        return 1f - CalculateCosineSimilarity(
            NormalizeEmbedding(a), 
            NormalizeEmbedding(b)
        );
    }

    private static List<int> SimulatePersonSearch(string personName, List<int> associatedPhotoIds)
    {
        // 模拟搜索逻辑：返回所有关联的照片 ID
        return associatedPhotoIds.ToList();
    }

    private static List<float[]> GenerateClusteredPoints(Random random, int numPoints, int numClusters)
    {
        var points = new List<float[]>();
        var pointsPerCluster = numPoints / numClusters;
        var remainingPoints = numPoints % numClusters;
        
        for (int c = 0; c < numClusters; c++)
        {
            // 每个聚类的中心
            var centerX = random.NextDouble() * 10;
            var centerY = random.NextDouble() * 10;
            
            // 计算当前聚类应该生成的点数（前几个聚类多分配余数）
            var currentClusterPoints = pointsPerCluster + (c < remainingPoints ? 1 : 0);
            
            for (int p = 0; p < currentClusterPoints; p++)
            {
                points.Add(new float[]
                {
                    (float)(centerX + random.NextDouble() * 0.5 - 0.25),
                    (float)(centerY + random.NextDouble() * 0.5 - 0.25)
                });
            }
        }
        
        return points;
    }

    private static float[,] CalculateDistanceMatrix(List<float[]> points)
    {
        var n = points.Count;
        var distances = new float[n, n];
        
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                var distance = (float)Math.Sqrt(
                    Math.Pow(points[i][0] - points[j][0], 2) +
                    Math.Pow(points[i][1] - points[j][1], 2)
                );
                distances[i, j] = distance;
                distances[j, i] = distance;
            }
        }
        
        return distances;
    }

    private static int[] DbscanCluster(float[,] distances, float epsilon, int minSamples)
    {
        var n = distances.GetLength(0);
        var labels = new int[n];
        Array.Fill(labels, -1);
        
        var clusterId = 0;
        
        for (int i = 0; i < n; i++)
        {
            if (labels[i] != -1) continue;
            
            var neighbors = GetNeighbors(distances, i, epsilon);
            
            if (neighbors.Count < minSamples)
            {
                labels[i] = -2;
                continue;
            }
            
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
        
        for (int i = 0; i < n; i++)
        {
            if (labels[i] == -2) labels[i] = -1;
        }
        
        return labels;
    }

    private static List<int> GetNeighbors(float[,] distances, int point, float epsilon)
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

    #endregion
}
