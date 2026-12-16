using System.Text;
using System.Text.RegularExpressions;

namespace Nexus.Core.Helpers;

/// <summary>
/// 文本类文件读取约定：全文索引与 AI 知识库问答共用同一份扩展名白名单、
/// 大小上限与读取逻辑，避免两处分别演化导致「搜得到但问答读不到」。
/// </summary>
public static partial class IndexableTextReader
{
    /// <summary>单文件内容处理大小上限（5MB，超出只按文件名处理）</summary>
    public const long MaxIndexableFileSize = 5 * 1024 * 1024;

    /// <summary>正文读取上限（前 1M 字符）</summary>
    public const int MaxContentReadChars = 1024 * 1024;

    private static readonly HashSet<string> IndexableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".log",
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".java", ".py", ".go", ".rs",
        ".c", ".h", ".cpp", ".sql", ".html", ".htm", ".css", ".yaml", ".yml", ".ini", ".toml"
    };

    public static bool IsIndexable(string fileName) =>
        IndexableExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>
    /// 读取文本文件正文；文件不可读或疑似二进制（NUL 占比过高）返回 null。
    /// </summary>
    public static string? ReadTextContent(string physicalPath)
    {
        try
        {
            using var stream = new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            var buffer = new char[MaxContentReadChars];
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

    public static string NormalizeWhitespace(string text) =>
        WhitespaceRegex().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
