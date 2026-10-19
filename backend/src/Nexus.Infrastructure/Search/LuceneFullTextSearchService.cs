using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Net.Analysis;
using Lucene.Net.Analysis.Cjk;
using Lucene.Net.Analysis.Core;
using Lucene.Net.Analysis.Miscellaneous;
using Lucene.Net.Documents;
using Lucene.Net.Index;
using Lucene.Net.QueryParsers.Classic;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Search;

/// <summary>
/// 全文检索服务（Lucene.NET 4.8）
///
/// 索引用户名下文件的文件名（权重 3）与文本类文件内容；
/// 二进制文件与超过大小上限的文件跳过。上传时增量更新，夜间任务全量重建兜底。
/// </summary>
public partial class LuceneFullTextSearchService : IFullTextSearchService, IDisposable
{
    /// <summary>单文件内容索引大小上限（5MB，超出只索引文件名）</summary>
    private const long MaxIndexableFileSize = 5 * 1024 * 1024;

    /// <summary>内容读取上限（前 1MB 文本）</summary>
    private const int MaxContentReadBytes = 1024 * 1024;

    private static readonly string[] IndexableExtensions =
    [
        ".txt", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".log",
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".java", ".py", ".go", ".rs",
        ".c", ".h", ".cpp", ".sql", ".html", ".htm", ".css", ".yaml", ".yml", ".ini", ".toml"
    ];

    private readonly ILogger<LuceneFullTextSearchService> _logger;
    private readonly FSDirectory _directory;
    // 按字段选择分析器：name 用 SimpleAnalyzer（按字母切分+小写，photo.png → photo/png；
    // StandardAnalyzer 会把 photo.png 识别为 HOST 域名整词导致查不到），
    // content 用 CJK（中文二元切分，年度/度预/预算…）。CJKAnalyzer 同时输出 unigram
    // 以支持单字查询，单字跨文档命中是该分词器的已知取舍，词级查询不受影响。
    // ocr 与 content 共用 CJK：图片里的中文同样需要二元切分
    private readonly PerFieldAnalyzerWrapper _analyzer;
    private readonly object _writeGate = new();
    private bool _disposed;

    public LuceneFullTextSearchService(ILogger<LuceneFullTextSearchService> logger, string indexPath)
    {
        _logger = logger;
        System.IO.Directory.CreateDirectory(indexPath);
        _directory = FSDirectory.Open(indexPath);
        // name 用 SimpleAnalyzer：按字母切分并小写（photo.png → photo/png）。
        // 不用 StandardAnalyzer：它会把 photo.png 识别为 HOST 域名整词，导致按 photo 查不到。
        // nameCjk、content 与 ocr 用 CJKAnalyzer：中文二元切分（「预算」命中「年度预算报告」）
        _analyzer = new PerFieldAnalyzerWrapper(
            new SimpleAnalyzer(LuceneVersion.LUCENE_48),
            new Dictionary<string, Analyzer>
            {
                ["nameCjk"] = new CJKAnalyzer(LuceneVersion.LUCENE_48),
                ["content"] = new CJKAnalyzer(LuceneVersion.LUCENE_48),
                ["ocr"] = new CJKAnalyzer(LuceneVersion.LUCENE_48)
            });
    }

    public int IndexedDocumentCount
    {
        get
        {
            try
            {
                using var reader = DirectoryReader.Open(_directory);
                return reader.NumDocs;
            }
            catch (IndexNotFoundException)
            {
                // 尚未创建过索引（空目录）
                return 0;
            }
        }
    }

    /// <summary>
    /// 索引单个文件。
    /// ocrText 为图片 OCR 识别出的文字（无则传 null）：图片没有可读文本内容，
    ///  OCR 结果是让图片进入全文检索的唯一途径，故由调用方显式传入而不在此查库
    ///  （索引查询走的是不带导航属性的列清单，取不到 MediaMetadata）
    /// </summary>
    public void IndexFile(FileItem file, string? ocrText = null)
    {
        if (file.IsDeleted || string.IsNullOrEmpty(file.PhysicalPath)) return;

        try
        {
            var extension = Path.GetExtension(file.Name).ToLowerInvariant();
            var isIndexableExtension = IndexableExtensions.Contains(extension);

            string? content = null;
            if (isIndexableExtension && File.Exists(file.PhysicalPath))
            {
                var fileInfo = new FileInfo(file.PhysicalPath);
                if (fileInfo.Length <= MaxIndexableFileSize)
                {
                    content = ReadTextContent(file.PhysicalPath);
                }
            }

            var document = new Document
            {
                new StringField("fileId", file.Id, Field.Store.YES),
                new StringField("userId", file.OwnerId, Field.Store.NO),
                // 文件名建两个字段：name 走 Simple（拉丁按标点切分），nameCjk 走 CJK（中文二元切分）
                new TextField("name", file.Name, Field.Store.YES),
                new TextField("nameCjk", file.Name, Field.Store.NO),
                new TextField("content", content ?? string.Empty, Field.Store.NO),
                new TextField("ocr", ocrText ?? string.Empty, Field.Store.NO),
                new Int64Field("lastModified", new DateTimeOffset(file.UpdatedAt == default ? file.CreatedAt : file.UpdatedAt).ToUnixTimeSeconds(), Field.Store.NO)
            };

            lock (_writeGate)
            {
                using var writer = CreateWriter();
                // 按 fileId 更新（upsert），避免重复索引
                writer.UpdateDocument(new Term("fileId", file.Id), document);
                writer.Commit();
            }
        }
        catch (Exception ex)
        {
            // 索引失败不影响文件操作本身
            _logger.LogWarning(ex, "索引文件失败: {FileId}, {FileName}", file.Id, file.Name);
        }
    }

    public void RemoveFile(string fileId)
    {
        try
        {
            lock (_writeGate)
            {
                using var writer = CreateWriter();
                writer.DeleteDocuments(new Term("fileId", fileId));
                writer.Commit();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "从索引移除文件失败: {FileId}", fileId);
        }
    }

    public List<FullTextSearchHit> Search(string userId, string query, int limit = 50)
    {
        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        try
        {
            using var reader = DirectoryReader.Open(_directory);
            var searcher = new IndexSearcher(reader);
            var userFilter = new TermQuery(new Term("userId", userId));
            BooleanQuery combined;
            try
            {
                var parser = new QueryParser(LuceneVersion.LUCENE_48, "name", _analyzer)
                {
                    DefaultOperator = Lucene.Net.QueryParsers.Classic.Operator.OR
                };
                var nameQuery = parser.Parse(QueryParserBase.Escape(query));

                // 中文文件名的二元切分字段查询（「预算」命中「年度预算报告.txt」）
                var nameCjkParser = new QueryParser(LuceneVersion.LUCENE_48, "nameCjk", _analyzer)
                {
                    DefaultOperator = Lucene.Net.QueryParsers.Classic.Operator.OR
                };
                var nameCjkQuery = nameCjkParser.Parse(QueryParserBase.Escape(query));

                // 内容查询单独构造，避免特殊字符导致整体解析失败
                Query contentQuery;
                try
                {
                    var contentParser = new QueryParser(LuceneVersion.LUCENE_48, "content", _analyzer)
                    {
                        DefaultOperator = Lucene.Net.QueryParsers.Classic.Operator.OR
                    };
                    contentQuery = contentParser.Parse(QueryParserBase.Escape(query));
                }
                catch (ParseException)
                {
                    contentQuery = new TermQuery(new Term("content", query.ToLower(CultureInfo.InvariantCulture)));
                }

                // 图片 OCR 文字查询：与 content 同分词器，同样单独构造以防整体解析失败
                Query ocrQuery;
                try
                {
                    var ocrParser = new QueryParser(LuceneVersion.LUCENE_48, "ocr", _analyzer)
                    {
                        DefaultOperator = Lucene.Net.QueryParsers.Classic.Operator.OR
                    };
                    ocrQuery = ocrParser.Parse(QueryParserBase.Escape(query));
                }
                catch (ParseException)
                {
                    ocrQuery = new TermQuery(new Term("ocr", query.ToLower(CultureInfo.InvariantCulture)));
                }

                // 关键：查询条件本身必须作为 MUST 参与组合。
                // Lucene 语义下外层只要有 MUST，内层 SHOULD 会退化为可选加分，
                // 直接平铺会导致任何查询词都返回该用户全部文档
                var queryPart = new BooleanQuery
                {
                    { nameQuery, Occur.SHOULD },
                    { nameCjkQuery, Occur.SHOULD },
                    { contentQuery, Occur.SHOULD },
                    { ocrQuery, Occur.SHOULD }
                };

                combined = new BooleanQuery
                {
                    { userFilter, Occur.MUST },
                    { queryPart, Occur.MUST }
                };
            }
            catch (ParseException)
            {
                // 查询整体解析失败：退化为用户名过滤 + 文件名精确词
                combined = new BooleanQuery
                {
                    { userFilter, Occur.MUST },
                    { new TermQuery(new Term("name", query.ToLower(CultureInfo.InvariantCulture))), Occur.MUST }
                };
            }

            var topDocs = searcher.Search(combined, limit);
            var hits = new List<FullTextSearchHit>(topDocs.ScoreDocs.Length);

            foreach (var scoreDoc in topDocs.ScoreDocs)
            {
                var document = searcher.Doc(scoreDoc.Doc);
                var fileId = document.Get("fileId");
                var fileName = document.Get("name") ?? string.Empty;
                hits.Add(new FullTextSearchHit(fileId, fileName, scoreDoc.Score));
            }

            return hits;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "全文检索失败: UserId={UserId}, Query={Query}", userId, query);
            return [];
        }
    }

    public void ClearIndex()
    {
        lock (_writeGate)
        {
            using var writer = CreateWriter();
            writer.DeleteAll();
            writer.Commit();
        }

        _logger.LogInformation("全文索引已清空");
    }

    private IndexWriter CreateWriter() =>
        new(_directory, new IndexWriterConfig(LuceneVersion.LUCENE_48, _analyzer)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND
        });

    private static string? ReadTextContent(string physicalPath)
    {
        try
        {
            using var stream = new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            var buffer = new char[MaxContentReadBytes];
            var read = reader.ReadBlock(buffer, 0, buffer.Length);
            var text = new string(buffer, 0, read);

            // 含大量 NUL 字节按二进制处理
            if (text.Count(c => c == '\0') > text.Length / 10)
            {
                return null;
            }

            return NormalizeWhitespace(text);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string NormalizeWhitespace(string text) =>
        Regex.Replace(text, @"\s+", " ").Trim();

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _analyzer.Dispose();
            _directory.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
