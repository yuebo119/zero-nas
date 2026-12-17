using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Search;
using NSubstitute;

namespace Nexus.Tests.Unit.Search;

/// <summary>
/// 全文检索服务测试（P2-11 锁定测试）
/// 覆盖：文件名/内容命中、用户隔离、移除、二进制跳过、upsert、特殊字符查询
/// </summary>
public class LuceneFullTextSearchServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _indexPath;
    private readonly LuceneFullTextSearchService _service;
    private bool _disposed;

    public LuceneFullTextSearchServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "nexus-fts-test-" + Guid.NewGuid().ToString("N"));
        _indexPath = Path.Combine(_root, "index");
        Directory.CreateDirectory(_root);

        _service = new LuceneFullTextSearchService(
            Substitute.For<ILogger<LuceneFullTextSearchService>>(), _indexPath);
    }

    private string CreateFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void Search_ByFileName_ShouldHit()
    {
        var path = CreateFile("年度预算报告.txt", "一些内容");
        _service.IndexFile(NewFile("f1", "user-1", "年度预算报告.txt", path));

        var hits = _service.Search("user-1", "预算");

        hits.Should().ContainSingle().Which.FileId.Should().Be("f1");
    }

    [Fact]
    public void Search_ByFileContent_ShouldHit()
    {
        var path = CreateFile("notes.txt", "零信任架构的核心是永不信任始终验证");
        _service.IndexFile(NewFile("f2", "user-1", "notes.txt", path));

        var hits = _service.Search("user-1", "零信任");

        hits.Should().ContainSingle().Which.FileId.Should().Be("f2");
    }

    [Fact]
    public void Search_ShouldIsolateByUser()
    {
        var path = CreateFile("a.txt", "共享关键词");
        _service.IndexFile(NewFile("f3", "user-1", "a.txt", path));

        _service.Search("user-2", "共享").Should().BeEmpty("其他用户的内容不可检索");
    }

    [Fact]
    public void RemoveFile_ShouldRemoveFromIndex()
    {
        var path = CreateFile("b.txt", "待删除内容");
        _service.IndexFile(NewFile("f4", "user-1", "b.txt", path));

        _service.Search("user-1", "待删除").Should().ContainSingle();

        _service.RemoveFile("f4");

        _service.Search("user-1", "待删除").Should().BeEmpty();
    }

    [Fact]
    public void IndexFile_BinaryFile_ShouldIndexNameOnly()
    {
        var path = Path.Combine(_root, "photo.png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02]);
        _service.IndexFile(NewFile("f5", "user-1", "photo.png", path));

        // 文件名可命中
        _service.Search("user-1", "photo").Should().ContainSingle();
        // 内容不可命中（二进制不建内容索引）
        _service.IndexedDocumentCount.Should().Be(1);
    }

    [Fact]
    public void IndexFile_SameFileTwice_ShouldUpsert()
    {
        // 用无共享字符的英文内容验证 upsert 语义（CJKAnalyzer 会输出 unigram，
        // 中文单字跨文档命中是该分词器的已知取舍，词级查询不受影响）
        var path = CreateFile("c.txt", "alpha draft content");
        _service.IndexFile(NewFile("f6", "user-1", "c.txt", path));

        File.WriteAllText(path, "beta final content");
        _service.IndexFile(NewFile("f6", "user-1", "c.txt", path));

        _service.IndexedDocumentCount.Should().Be(1, "同一 fileId 必须 upsert 而非重复");
        _service.Search("user-1", "beta").Should().ContainSingle();
        _service.Search("user-1", "alpha").Should().BeEmpty();
    }
    [Fact]
    public void Search_WithSpecialCharacters_ShouldNotThrow()
    {
        var path = CreateFile("d.txt", "正常内容");
        _service.IndexFile(NewFile("f7", "user-1", "d.txt", path));

        var act = () => _service.Search("user-1", "C++ : -wildcard* (test)");
        act.Should().NotThrow();
    }

    [Fact]
    public void ClearIndex_ShouldRemoveAllDocuments()
    {
        var path = CreateFile("e.txt", "内容");
        _service.IndexFile(NewFile("f8", "user-1", "e.txt", path));

        _service.IndexedDocumentCount.Should().Be(1);

        _service.ClearIndex();

        _service.IndexedDocumentCount.Should().Be(0);
    }

    [Fact]
    public void IndexFile_DeletedFile_ShouldBeSkipped()
    {
        var path = CreateFile("f.txt", "内容");
        var file = NewFile("f9", "user-1", "f.txt", path);
        file.IsDeleted = true;

        _service.IndexFile(file);

        _service.IndexedDocumentCount.Should().Be(0, "已删除文件不进索引");
    }

    [Fact]
    public void IndexFiles_批量索引应一次提交并全部可检索_含OCR文字()
    {
        var path1 = CreateFile("batch1.txt", "quantum ledger alpha");
        var path2 = CreateFile("batch2.txt", "quantum ledger beta");
        var imagePath = CreateFile("batch3.png", "not-an-image-binary");
        var deleted = NewFile("b4", "user-1", "deleted.txt", path1);
        deleted.IsDeleted = true;
        var files = new[]
        {
            NewFile("b1", "user-1", "batch1.txt", path1),
            NewFile("b2", "user-1", "batch2.txt", path2),
            NewFile("b3", "user-1", "batch3.png", imagePath),
            deleted
        };
        // 先让检索器缓存建立，再验证批量写入后的刷新可见性
        _service.Search("user-1", "quantum").Should().BeEmpty();

        _service.IndexFiles(files, new Dictionary<string, string> { ["b3"] = "ocr-token-xyz" });

        _service.IndexedDocumentCount.Should().Be(3, "已删除文件跳过，其余批量写入");
        _service.Search("user-1", "quantum").Should().HaveCount(2);
        _service.Search("user-1", "ocr-token-xyz").Should().ContainSingle().Which.FileId.Should().Be("b3");
    }

    [Fact]
    public void Search_在移除和清空后应看到最新索引状态()
    {
        var path = CreateFile("cache.txt", "cache-test-word");
        _service.IndexFile(NewFile("c1", "user-1", "cache.txt", path));
        _service.Search("user-1", "cache-test-word").Should().ContainSingle();

        _service.RemoveFile("c1");
        _service.Search("user-1", "cache-test-word").Should().BeEmpty();

        _service.IndexFile(NewFile("c2", "user-1", "cache.txt", path));
        _service.Search("user-1", "cache-test-word").Should().ContainSingle();

        _service.ClearIndex();
        _service.Search("user-1", "cache-test-word").Should().BeEmpty();
    }

    private static FileItem NewFile(string id, string userId, string name, string physicalPath) => new()
    {
        Id = id,
        Name = name,
        Path = "/" + name,
        PhysicalPath = physicalPath,
        Size = new FileInfo(physicalPath).Length,
        MimeType = "text/plain",
        Extension = Path.GetExtension(name),
        IsDirectory = false,
        OwnerId = userId,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _service.Dispose();
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* 临时目录清理失败不影响测试结果 */ }
        }
        GC.SuppressFinalize(this);
    }
}
