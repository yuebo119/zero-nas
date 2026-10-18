using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// CLIP BPE 分词器（openai/clip-vit-base-patch32 词表格式）
///
/// 输入为 models 目录下的 vocab.json + merges.txt（openai CLIP 官方词表，
/// 与 immich-app/ViT-B-32__openai、Xenova/clip-vit-base-patch32 等 ONNX 导出同源）。
/// 实现字节级 BPE：任意 UTF-8 文本均可编码（未知字符按字节回退），
/// 但 openai CLIP 仅针对英文训练，中文查询的语义质量有限，搜索链路另有标签兜底。
/// </summary>
public sealed class ClipTokenizer
{
    /// <summary>CLIP 上下文长度（ViT-B/32 全系为 77）</summary>
    public const int ContextLength = 77;

    /// <summary>句起始 token id</summary>
    public const int BosTokenId = 49406;

    /// <summary>句结束 token id</summary>
    public const int EosTokenId = 49407;

    private const int PadTokenId = 0;

    // CLIP 官方预分词正则（先小写化再匹配）
    private static readonly Regex PretokenizePattern = new(
        @"'s|'t|'re|'ve|'m|'ll|'d| ?\p{L}+| ?\p{N}+| ?[^\s\p{L}\p{N}]+|\s+(?!\S)|\s+",
        RegexOptions.CultureInvariant);

    private readonly Dictionary<string, int> _vocab;
    private readonly Dictionary<string, int> _mergeRanks;
    private readonly Dictionary<int, char> _byteEncoder;
    private readonly ConcurrentDictionary<string, List<int>> _tokenCache = new();

    private ClipTokenizer(
        Dictionary<string, int> vocab,
        Dictionary<string, int> mergeRanks,
        Dictionary<int, char> byteEncoder)
    {
        _vocab = vocab;
        _mergeRanks = mergeRanks;
        _byteEncoder = byteEncoder;
    }

    /// <summary>
    /// 从模型目录加载分词器；vocab.json 或 merges.txt 缺失/损坏时返回 null（调用方降级）
    /// </summary>
    public static ClipTokenizer? TryLoad(string modelsPath, ILogger? logger = null)
    {
        var vocabPath = Path.Combine(modelsPath, "vocab.json");
        var mergesPath = Path.Combine(modelsPath, "merges.txt");

        if (!File.Exists(vocabPath) || !File.Exists(mergesPath))
        {
            logger?.LogWarning(
                "CLIP 分词器文件缺失（需要 vocab.json 与 merges.txt 位于 {ModelsPath}），语义搜索将降级为标签匹配",
                modelsPath);
            return null;
        }

        try
        {
            var vocab = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(vocabPath));
            if (vocab is null || vocab.Count == 0)
            {
                logger?.LogWarning("CLIP vocab.json 为空或格式不正确: {Path}", vocabPath);
                return null;
            }

            var mergeRanks = new Dictionary<string, int>();
            var lines = File.ReadAllLines(mergesPath);
            var rank = 0;
            foreach (var line in lines)
            {
                // 首行是 "#version: 0.2" 版本头，跳过
                if (line.Length == 0 || line.StartsWith('#')) continue;

                var separatorIndex = line.IndexOf(' ');
                if (separatorIndex <= 0 || separatorIndex == line.Length - 1) continue;

                var pair = string.Concat(line.AsSpan(0, separatorIndex), " ", line.AsSpan(separatorIndex + 1));
                mergeRanks.TryAdd(pair, rank);
                rank++;
            }

            if (mergeRanks.Count == 0)
            {
                logger?.LogWarning("CLIP merges.txt 未解析到任何合并规则: {Path}", mergesPath);
                return null;
            }

            logger?.LogInformation(
                "CLIP 分词器加载成功：词表 {VocabCount} 项，合并规则 {MergeCount} 条",
                vocab.Count, mergeRanks.Count);

            return new ClipTokenizer(vocab, mergeRanks, BytesToUnicode());
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "CLIP 分词器加载失败");
            return null;
        }
    }

    /// <summary>
    /// 编码文本为 CLIP 输入
    /// </summary>
    /// <returns>定长 ContextLength 的 token id 与注意力掩码，Length 为真实 token 数（含 BOS/EOS）</returns>
    public (long[] InputIds, long[] AttentionMask, int Length) Encode(string text)
    {
        var inputIds = new long[ContextLength];
        var attentionMask = new long[ContextLength];

        if (string.IsNullOrWhiteSpace(text))
        {
            inputIds[0] = BosTokenId;
            inputIds[1] = EosTokenId;
            attentionMask[0] = 1;
            attentionMask[1] = 1;
            return (inputIds, attentionMask, 2);
        }

        var tokens = new List<int> { BosTokenId };
        foreach (var pretoken in PretokenizePattern.Matches(text.ToLowerInvariant())
                     .Select(m => m.Value)
                     .Where(t => t.Length > 0))
        {
            tokens.AddRange(EncodeWord(pretoken));
            if (tokens.Count >= ContextLength - 1) break;
        }

        // 截断到 上下文长度-1，为 EOS 留位
        if (tokens.Count > ContextLength - 1)
        {
            tokens = tokens.Take(ContextLength - 1).ToList();
        }

        tokens.Add(EosTokenId);

        for (var i = 0; i < tokens.Count && i < ContextLength; i++)
        {
            inputIds[i] = tokens[i];
            attentionMask[i] = 1;
        }

        return (inputIds, attentionMask, Math.Min(tokens.Count, ContextLength));
    }

    /// <summary>
    /// 编码单个预分词片段（字节级 BPE）
    /// </summary>
    private List<int> EncodeWord(string word)
    {
        if (_tokenCache.TryGetValue(word, out var cached)) return cached;

        var symbols = new List<string>();
        foreach (var b in Encoding.UTF8.GetBytes(word))
        {
            symbols.Add(_byteEncoder[b].ToString());
        }

        // 迭代合并秩最小的相邻对，直至无可用合并
        while (symbols.Count > 1)
        {
            var bestRank = int.MaxValue;
            var bestIndex = -1;

            for (var i = 0; i < symbols.Count - 1; i++)
            {
                if (_mergeRanks.TryGetValue(symbols[i] + " " + symbols[i + 1], out var rank) && rank < bestRank)
                {
                    bestRank = rank;
                    bestIndex = i;
                }
            }

            if (bestIndex < 0) break;

            var first = symbols[bestIndex];
            var second = symbols[bestIndex + 1];
            var merged = new List<string>(symbols.Count - 1);
            var i2 = 0;
            while (i2 < symbols.Count)
            {
                if (i2 < symbols.Count - 1 && symbols[i2] == first && symbols[i2 + 1] == second)
                {
                    merged.Add(first + second);
                    i2 += 2;
                }
                else
                {
                    merged.Add(symbols[i2]);
                    i2++;
                }
            }

            symbols = merged;
        }

        var ids = new List<int>(symbols.Count);
        foreach (var symbol in symbols)
        {
            if (_vocab.TryGetValue(symbol, out var id))
            {
                ids.Add(id);
            }
            else
            {
                // 字节级词表理论上全覆盖；兜底拆回单字节查表，仍缺失则跳过
                foreach (var c in symbol)
                {
                    if (_vocab.TryGetValue(c.ToString(), out var byteId)) ids.Add(byteId);
                }
            }
        }

        _tokenCache[word] = ids;
        return ids;
    }

    /// <summary>
    /// CLIP 字节到 Unicode 映射（256 个字节全部映射到可见字符，避免空白字符干扰 BPE）
    /// </summary>
    private static Dictionary<int, char> BytesToUnicode()
    {
        var bs = new List<int>();
        for (var b = (int)'!'; b <= '~'; b++) bs.Add(b);
        for (var b = (int)'¡'; b <= '¬'; b++) bs.Add(b);
        for (var b = (int)'®'; b <= 'ÿ'; b++) bs.Add(b);

        var cs = new List<int>(bs);
        var n = 0;
        for (var b = 0; b < 256; b++)
        {
            if (!bs.Contains(b))
            {
                bs.Add(b);
                cs.Add(256 + n);
                n++;
            }
        }

        var result = new Dictionary<int, char>(bs.Count);
        for (var i = 0; i < bs.Count; i++)
        {
            result[bs[i]] = (char)cs[i];
        }

        return result;
    }
}
