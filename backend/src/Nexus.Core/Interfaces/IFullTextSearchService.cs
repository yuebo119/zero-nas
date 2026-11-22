using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 全文检索服务接口（Lucene.NET）
/// 索引文件名、文本类文件内容与图片 OCR 文字；上传时增量更新，夜间任务兜底全量重建
/// </summary>
public interface IFullTextSearchService
{
    /// <summary>
    /// 索引（或更新）单个文件；二进制/超大文件自动跳过。
    /// ocrText 为图片 OCR 文字（无则传 null），图片靠它才可被全文检索到
    /// </summary>
    void IndexFile(FileItem file, string? ocrText = null);

    /// <summary>从索引移除文件</summary>
    void RemoveFile(string fileId);

    /// <summary>检索（限定用户；命中文件名权重高于内容）</summary>
    List<FullTextSearchHit> Search(string userId, string query, int limit = 50);

    /// <summary>清空索引（重建由调用方遍历文件后逐条 IndexFile 完成）</summary>
    void ClearIndex();

    /// <summary>索引中的文档数</summary>
    int IndexedDocumentCount { get; }
}

/// <summary>
/// 全文检索命中结果
/// </summary>
public record FullTextSearchHit(string FileId, string FileName, float Score);
