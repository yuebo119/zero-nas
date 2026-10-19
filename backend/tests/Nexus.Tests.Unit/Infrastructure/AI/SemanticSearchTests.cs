using System.Text.Json;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;

namespace Nexus.Tests.Unit.Infrastructure.AI;

/// <summary>
/// CLIP 语义搜索链路测试（P0-1 锁定测试）
///
/// 覆盖：分词器 BPE 正确性与边界、余弦排序纯函数、输出张量形状解析、
/// 模型/分词器缺失时的降级行为（不得抛异常，返回空由调用方走标签兜底）。
/// </summary>
public class SemanticSearchTests
{
    private const int ContextLength = 77;
    private const int BosId = 49406;
    private const int EosId = 49407;

    #region ClipTokenizer 加载

    [Fact]
    public void TryLoad_WhenFilesMissing_ShouldReturnNull()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), "nexus-clip-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(emptyDir);
        try
        {
            var tokenizer = ClipTokenizer.TryLoad(emptyDir);

            tokenizer.Should().BeNull("vocab.json/merges.txt 缺失时应返回 null 让调用方降级");
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public void TryLoad_WhenVocabCorrupted_ShouldReturnNull()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nexus-clip-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), "{ not valid json");
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\na b\n");

            var tokenizer = ClipTokenizer.TryLoad(dir);

            tokenizer.Should().BeNull("vocab.json 损坏时应返回 null 而非抛出");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    #endregion

    #region ClipTokenizer 编码

    [Fact]
    public void Encode_ShouldWrapWithBosEosAndPadToContextLength()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), """{"a":10,"b":11,"ab":12}""");
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\na b\n");
        });

        var (inputIds, attentionMask, length) = tokenizer!.Encode("ab");

        inputIds.Should().HaveCount(ContextLength);
        inputIds[0].Should().Be(BosId, "首个 token 必须是 BOS");
        inputIds[1].Should().Be(12, "a 与 b 应按 merges 规则合并为 ab");
        inputIds[2].Should().Be(EosId, "真实 token 之后必须是 EOS");
        length.Should().Be(3);
        attentionMask.Take(3).Should().AllBeEquivalentTo(1L);
        attentionMask.Skip(3).Should().AllBeEquivalentTo(0L, "padding 位置掩码必须为 0");
    }

    [Fact]
    public void Encode_WithoutMergeRule_ShouldKeepSingleChars()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), """{"a":10,"b":11,"ab":12}""");
            // 仅版本头 + 一条与测试词无关的合并规则（验证无可用合并时保留单字）
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\nx y\n");
        });

        var (inputIds, _, length) = tokenizer!.Encode("ab");

        length.Should().Be(4, "无合并规则时应保留 BOS + a + b + EOS");
        inputIds[1].Should().Be(10);
        inputIds[2].Should().Be(11);
    }

    [Fact]
    public void Encode_ShouldBeCaseInsensitive_AndDeterministic()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), """{"a":10,"b":11,"ab":12}""");
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\na b\n");
        });

        var lower = tokenizer!.Encode("ab");
        var upper = tokenizer.Encode("AB");
        var repeat = tokenizer.Encode("ab");

        upper.InputIds.Should().Equal(lower.InputIds, "CLIP 编码前统一小写化");
        repeat.InputIds.Should().Equal(lower.InputIds, "同一输入必须得到确定输出");
    }

    [Fact]
    public void Encode_EmptyOrWhitespace_ShouldReturnBosEosOnly()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), """{"a":10,"b":11,"ab":12}""");
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\na b\n");
        });

        foreach (var text in new[] { "", "   ", "\t\n" })
        {
            var (inputIds, attentionMask, length) = tokenizer!.Encode(text);

            length.Should().Be(2);
            inputIds[0].Should().Be(BosId);
            inputIds[1].Should().Be(EosId);
            attentionMask[1].Should().Be(1);
        }
    }

    [Fact]
    public void Encode_VeryLongText_ShouldTruncateToContextLength()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            File.WriteAllText(Path.Combine(dir, "vocab.json"), """{"a":10,"b":11,"ab":12}""");
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\na b\n");
        });

        var longText = string.Concat(Enumerable.Repeat("ab ", 200));

        var (inputIds, attentionMask, length) = tokenizer!.Encode(longText);

        inputIds.Should().HaveCount(ContextLength, "超长文本必须截断为定长");
        length.Should().BeLessThanOrEqualTo(ContextLength);
        inputIds[length - 1].Should().Be(EosId, "截断后末位仍是 EOS");
        attentionMask.Sum().Should().Be(length, "掩码 1 的数量应等于真实长度");
    }

    [Fact]
    public void Encode_ChineseText_ShouldNotThrow_AndStayInVocabRange()
    {
        var tokenizer = CreateTokenizer(dir =>
        {
            // 真实 CLIP 词表的字节级回退保证任意 UTF-8 文本可编码；
            // 这里用含全部单字节符号的小词表验证字节回退路径不抛异常
            var vocab = new Dictionary<string, int>();
            for (var b = 0; b < 256; b++)
            {
                var ch = ByteToUnicodeChar(b);
                vocab[ch.ToString()] = b;
            }
            File.WriteAllText(Path.Combine(dir, "vocab.json"), JsonSerializer.Serialize(vocab));
            File.WriteAllText(Path.Combine(dir, "merges.txt"), "#version: 0.2\nx y\n");
        });

        var (inputIds, attentionMask, length) = tokenizer!.Encode("海边的日落，a photo of sunset");

        length.Should().BeGreaterThan(2);
        inputIds.Take(length).Should().OnlyContain(id => id >= 0 && id < 49408, "字节回退产生的 id 必须落在词表范围内");
        inputIds[0].Should().Be(BosId);
        inputIds[length - 1].Should().Be(EosId);
    }

    #endregion

    #region 余弦排序纯函数

    [Fact]
    public void RankByCosine_ShouldRankBySimilarity_AndApplyThreshold()
    {
        var query = new float[] { 1f, 0f, 0f };

        var candidates = new List<ImageEmbedding>
        {
            New("high", [0.9f, 0.1f, 0f]),   // 相似度约 0.994
            New("low", [0f, 1f, 0f]),        // 相似度 0，低于阈值
            New("mid", [0.5f, 0.5f, 0f]),    // 相似度约 0.707
        };

        var ranked = AIService.RankByCosine(query, candidates, threshold: 0.20f, limit: 10);

        ranked.Should().HaveCount(2, "低于阈值的候选必须被过滤");
        ranked[0].FileId.Should().Be("high");
        ranked[1].FileId.Should().Be("mid");
        ranked[0].Score.Should().BeGreaterThan(ranked[1].Score);
    }

    [Fact]
    public void RankByCosine_ShouldSkipDimensionMismatch_AndInvalidJson()
    {
        var query = new float[] { 1f, 0f };

        var candidates = new List<ImageEmbedding>
        {
            New("ok", [0.8f, 0.2f]),
            New("dim-mismatch", [1f, 0f, 0f]),
            new() { FileId = "broken-json", Embedding = "{ not json" },
            new() { FileId = "empty", Embedding = "" },
        };

        var ranked = AIService.RankByCosine(query, candidates, threshold: 0.20f, limit: 10);

        ranked.Should().ContainSingle().Which.FileId.Should().Be("ok");
    }

    [Fact]
    public void RankByCosine_ShouldRespectLimit()
    {
        var query = new float[] { 1f };
        var candidates = Enumerable.Range(0, 50)
            .Select(i => New($"f{i}", [1f]))
            .ToList();

        var ranked = AIService.RankByCosine(query, candidates, threshold: 0.20f, limit: 5);

        ranked.Should().HaveCount(5);
    }

    #endregion

    #region 输出张量解析

    [Fact]
    public void ExtractTokenRow_ShouldExtractRequestedRow()
    {
        var tensor = new Microsoft.ML.OnnxRuntime.Tensors.DenseTensor<float>([1, 3, 2]);
        tensor[0, 0, 0] = 1; tensor[0, 0, 1] = 2;
        tensor[0, 1, 0] = 3; tensor[0, 1, 1] = 4;
        tensor[0, 2, 0] = 5; tensor[0, 2, 1] = 6;

        var row = AIService.ExtractTokenRow(tensor, tokenIndex: 2);

        row.Should().Equal(5f, 6f);
    }

    [Fact]
    public void ExtractTokenRow_WhenIndexOutOfRange_ShouldReturnNull()
    {
        var tensor = new Microsoft.ML.OnnxRuntime.Tensors.DenseTensor<float>([1, 2, 2]);

        AIService.ExtractTokenRow(tensor, tokenIndex: 5).Should().BeNull();
        AIService.ExtractTokenRow(tensor, tokenIndex: -1).Should().BeNull();
    }

    #endregion

    #region 降级行为（无模型环境）

    [Fact]
    public async Task GetTextEmbedding_WhenModelUnavailable_ShouldReturnEmpty_NotThrow()
    {
        var service = CreateServiceWithoutModels();

        var embedding = await service.GetTextEmbeddingAsync("a photo of a cat");

        embedding.Should().BeEmpty("文本编码器缺失时必须返回空数组，由调用方降级为标签匹配");
    }

    [Fact]
    public async Task RankPhotosBySemantic_WhenModelUnavailable_ShouldReturnEmpty_NotThrow()
    {
        var service = CreateServiceWithoutModels();

        var ranked = await service.RankPhotosBySemanticAsync("user-1", "海边的日落", 10);

        ranked.Should().BeEmpty();
    }

    #endregion

    #region 场景分类（CLIP zero-shot）

    [Fact]
    public void SelectSceneLabels_WhenTopClearlyAboveFloor_ShouldReturnTopLabel()
    {
        // 风景（索引 1）明显领先，其余接近基线
        var similarities = new float[] { 0.18f, 0.30f, 0.19f, 0.18f, 0.18f, 0.18f, 0.18f, 0.18f, 0.18f, 0.18f };

        var tags = AIService.SelectSceneLabels(similarities);

        tags.Should().ContainSingle().Which.Should().Be("风景");
    }

    [Fact]
    public void SelectSceneLabels_WhenTopBelowAbsoluteFloor_ShouldReturnEmpty()
    {
        // 全部低于绝对相关性地板 0.20：不输出任何标签（宁可无标签也不错标）
        var similarities = new float[] { 0.15f, 0.16f, 0.15f, 0.15f, 0.15f, 0.15f, 0.15f, 0.15f, 0.15f, 0.15f };

        var tags = AIService.SelectSceneLabels(similarities);

        tags.Should().BeEmpty();
    }

    [Fact]
    public void SelectSceneLabels_WhenSecondLabelClose_ShouldIncludeBoth()
    {
        // 风景 0.30 与海洋 0.295 接近：海滩照片应同时得到两个标签
        var similarities = new float[] { 0.18f, 0.30f, 0.19f, 0.18f, 0.18f, 0.18f, 0.18f, 0.295f, 0.18f, 0.18f };

        var tags = AIService.SelectSceneLabels(similarities);

        tags.Should().HaveCount(2);
        tags[0].Should().Be("风景");
        tags[1].Should().Be("海洋");
    }

    [Fact]
    public void SelectSceneLabels_ShouldCapAtThreeTags()
    {
        var similarities = new float[] { 0.30f, 0.299f, 0.298f, 0.297f, 0.18f, 0.18f, 0.18f, 0.18f, 0.18f, 0.18f };

        var tags = AIService.SelectSceneLabels(similarities);

        tags.Should().HaveCount(3, "最多输出 3 个标签，避免标签泛滥");
    }

    [Fact]
    public void SelectSceneLabels_WhenLengthMismatch_ShouldReturnEmpty()
    {
        AIService.SelectSceneLabels(new float[] { 0.9f, 0.9f }).Should().BeEmpty();
    }

    [Fact]
    public void AverageAndNormalize_ShouldProduceUnitLengthVector()
    {
        var embeddings = new List<float[]>
        {
            new[] { 1f, 0f, 0f },
            new[] { 0f, 1f, 0f },
        };

        var averaged = AIService.AverageAndNormalize(embeddings);

        averaged.Should().HaveCount(3);
        var length = Math.Sqrt(averaged.Sum(x => x * x));
        Math.Abs(length - 1.0).Should().BeLessThan(0.0001);
        averaged[0].Should().BeApproximately(0.7071f, 0.001f);
        averaged[1].Should().BeApproximately(0.7071f, 0.001f);
    }

    [Fact]
    public void AverageAndNormalize_WhenEmpty_ShouldReturnEmpty()
    {
        AIService.AverageAndNormalize([]).Should().BeEmpty();
    }

    [Fact]
    public async Task ClassifyImage_WhenModelUnavailable_ShouldReturnEmpty_NotHeuristicTags()
    {
        var service = CreateServiceWithoutModels();

        var tagsFromBytes = await service.ClassifyImageAsync(CreateTinyJpeg());
        var tagsFromEmbedding = await service.ClassifyImageAsync(new float[512]);

        tagsFromBytes.Should().BeEmpty("CLIP 不可用时不得输出宽高比/主色启发式伪标签");
        tagsFromEmbedding.Should().BeEmpty();
    }

    /// <summary>
    /// 构造一张最小合法 JPEG（ImageSharp 可解析即可，内容无关）
    /// </summary>
    private static byte[] CreateTinyJpeg()
    {
        using var image = new SixLabors.ImageSharp.Image<Rgb24>(8, 8, new Rgb24(120, 130, 140));
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    #endregion

    #region 测试辅助

    private static AIService CreateServiceWithoutModels()
    {
        var logger = Substitute.For<ILogger<AIService>>();
        var modelManager = new OnnxModelManager(Substitute.For<ILogger<OnnxModelManager>>());
        var aiRepository = Substitute.For<IAIRepository>();

        // OCR/索引是可选出参（模型缺失时降级），测试用接口替身即可
        return new AIService(
            logger,
            modelManager,
            aiRepository,
            Substitute.For<IOcrService>(),
            Substitute.For<IFileRepository>());
    }

    private static ClipTokenizer CreateTokenizer(Action<string> writeFiles)
    {
        var dir = Path.Combine(Path.GetTempPath(), "nexus-clip-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            writeFiles(dir);
            var tokenizer = ClipTokenizer.TryLoad(dir);
            tokenizer.Should().NotBeNull("测试词表应能正常加载");
            return tokenizer!;
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static ImageEmbedding New(string fileId, float[] embedding) => new()
    {
        FileId = fileId,
        Embedding = JsonSerializer.Serialize(embedding)
    };

    /// <summary>
    /// 复刻 ClipTokenizer.BytesToUnicode 的字节到 Unicode 映射（用于构造全覆盖词表）。
    /// 可见区字节映射到自身，其余字节按字节序映射到 256+n（n 为排在它前面的不可见字节数）。
    /// </summary>
    private static char ByteToUnicodeChar(int b)
    {
        if (IsVisibleByte(b)) return (char)b;

        var n = 0;
        for (var i = 0; i < b; i++)
        {
            if (!IsVisibleByte(i)) n++;
        }

        return (char)(256 + n);
    }

    private static bool IsVisibleByte(int b) =>
        b is >= 33 and <= 126 or >= 161 and <= 172 or >= 174 and <= 255;

    #endregion
}
