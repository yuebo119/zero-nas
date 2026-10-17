using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 搜索服务属性测试
/// 验证搜索功能的正确性属性
/// </summary>
public class SearchServicePropertyTests
{
    private readonly ISearchRepository _searchRepository;
    private readonly IAuthService _authService;
    private readonly ILogger<SearchService> _logger;
    private readonly SearchService _searchService;
    private readonly User _testUser;

    public SearchServicePropertyTests()
    {
        _searchRepository = Substitute.For<ISearchRepository>();
        _authService = Substitute.For<IAuthService>();
        _logger = Substitute.For<ILogger<SearchService>>();

        _testUser = new User
        {
            Id = "test-user-id",
            Username = "testuser",
            Email = "test@example.com"
        };

        _authService.GetCurrentUserAsync().Returns(_testUser);

        _searchService = new SearchService(
            _searchRepository,
            _authService,
            _logger);
    }

    #region Property 16: 全局搜索覆盖性

    /// <summary>
    /// Property 16: 全局搜索覆盖性
    /// 对于任意存在的文件名关键词，搜索应返回包含该关键词的所有文件
    /// **Validates: Requirements 10.2**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Search_ShouldReturnAllMatchingFiles()
    {
        var random = new Random(42);
        var chars = "abcdefghijklmnopqrstuvwxyz";

        for (int i = 0; i < 100; i++)
        {
            // 生成随机搜索关键词
            var queryLength = random.Next(2, 8);
            var query = new string(Enumerable.Range(0, queryLength)
                .Select(_ => chars[random.Next(chars.Length)]).ToArray());

            // 生成包含关键词的文件列表
            var matchingFiles = GenerateMatchingFiles(query, random.Next(1, 10));
            var nonMatchingFiles = GenerateNonMatchingFiles(query, random.Next(0, 5));
            var allFiles = matchingFiles.Concat(nonMatchingFiles).ToList();

            // Arrange
            _searchRepository.SearchFilesAsync(
                _testUser.Id,
                query,
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<bool>())
                .Returns((matchingFiles, matchingFiles.Count));

            // Act
            var request = new SearchRequest(query);
            var result = await _searchService.SearchAsync(request);

            // Assert - 所有返回的文件应该包含搜索关键词
            foreach (var item in result.Items.Where(r => r.Type != "setting"))
            {
                item.Title.ToLower().Should().Contain(query.ToLower(),
                    $"迭代 {i + 1}: 搜索结果 '{item.Title}' 应包含关键词 '{query}'");
            }
        }
    }

    /// <summary>
    /// Property 16: 搜索应返回正确数量的结果
    /// **Validates: Requirements 10.2**
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(50)]
    public async Task Search_ShouldReturnCorrectCount(int expectedCount)
    {
        // Arrange
        var query = "test";
        var files = GenerateMatchingFiles(query, expectedCount);

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, expectedCount));

        // Act
        var request = new SearchRequest(query);
        var result = await _searchService.SearchAsync(request);

        // Assert - 文件结果数量应该正确（不包括设置项）
        var fileResults = result.Items.Where(r => r.Type != "setting").ToList();
        fileResults.Count.Should().Be(expectedCount,
            $"搜索应返回 {expectedCount} 个文件结果");
    }

    /// <summary>
    /// Property 16: 搜索应支持不同类型过滤
    /// **Validates: Requirements 10.2**
    /// </summary>
    [Theory]
    [InlineData("file")]
    [InlineData("folder")]
    [InlineData("image")]
    [InlineData("video")]
    [InlineData("audio")]
    [InlineData("setting")]
    public async Task Search_ShouldFilterByType(string type)
    {
        // Arrange
        var query = "test";
        var files = type switch
        {
            "folder" => new List<FileItem>
            {
                new() { Id = "1", Name = "test-folder", IsDirectory = true, OwnerId = _testUser.Id }
            },
            "image" => new List<FileItem>
            {
                new() { Id = "1", Name = "test.jpg", MimeType = "image/jpeg", IsDirectory = false, OwnerId = _testUser.Id }
            },
            "video" => new List<FileItem>
            {
                new() { Id = "1", Name = "test.mp4", MimeType = "video/mp4", IsDirectory = false, OwnerId = _testUser.Id }
            },
            "audio" => new List<FileItem>
            {
                new() { Id = "1", Name = "test.mp3", MimeType = "audio/mpeg", IsDirectory = false, OwnerId = _testUser.Id }
            },
            "setting" => new List<FileItem>(), // 设置项不从仓储返回
            _ => new List<FileItem>
            {
                new() { Id = "1", Name = "test.txt", MimeType = "text/plain", IsDirectory = false, OwnerId = _testUser.Id }
            }
        };

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            type == "setting" ? null : type,
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, files.Count));

        // Act
        var request = new SearchRequest(query, type);
        var result = await _searchService.SearchAsync(request);

        // Assert - 结果类型应该匹配
        if (type == "setting")
        {
            result.Items.All(r => r.Type == "setting").Should().BeTrue(
                "设置类型过滤应只返回设置项");
        }
        else
        {
            var fileResults = result.Items.Where(r => r.Type != "setting");
            fileResults.All(r => r.Type == type || 
                (type == "file" && r.Type != "folder")).Should().BeTrue(
                $"类型过滤 '{type}' 应只返回匹配类型的结果");
        }
    }

    /// <summary>
    /// Property 16: 搜索结果应包含高亮信息
    /// **Validates: Requirements 10.3**
    /// </summary>
    [Theory]
    [InlineData("test", "test-file.txt")]
    [InlineData("doc", "document.pdf")]
    [InlineData("photo", "my-photo.jpg")]
    public async Task Search_ShouldIncludeHighlight(string query, string fileName)
    {
        // Arrange
        var files = new List<FileItem>
        {
            new() { Id = "1", Name = fileName, IsDirectory = false, OwnerId = _testUser.Id }
        };

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, 1));

        // Act
        var request = new SearchRequest(query);
        var result = await _searchService.SearchAsync(request);

        // Assert - 高亮应包含 <mark> 标签
        var fileResult = result.Items.FirstOrDefault(r => r.Type != "setting");
        fileResult.Should().NotBeNull();
        fileResult!.Highlight.Should().Contain("<mark>",
            $"高亮文本应包含 <mark> 标签");
    }

    #endregion

    #region Property 17: 搜索响应时间

    /// <summary>
    /// Property 17: 搜索响应时间
    /// 对于任意搜索请求，响应时间应在 500ms 以内
    /// **Validates: Requirements 10.6, 16.3**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Search_ShouldRespondWithin500ms()
    {
        var random = new Random(42);
        var chars = "abcdefghijklmnopqrstuvwxyz";

        for (int i = 0; i < 100; i++)
        {
            // 生成随机搜索关键词
            var queryLength = random.Next(2, 10);
            var query = new string(Enumerable.Range(0, queryLength)
                .Select(_ => chars[random.Next(chars.Length)]).ToArray());

            // 生成随机数量的结果
            var resultCount = random.Next(0, 100);
            var files = GenerateMatchingFiles(query, resultCount);

            // Arrange
            _searchRepository.SearchFilesAsync(
                _testUser.Id,
                query,
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<bool>())
                .Returns((files, resultCount));

            // Act
            var stopwatch = Stopwatch.StartNew();
            var request = new SearchRequest(query);
            var result = await _searchService.SearchAsync(request);
            stopwatch.Stop();

            // Assert - 响应时间应在 500ms 以内
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(500,
                $"迭代 {i + 1}: 搜索 '{query}' 响应时间应在 500ms 以内，实际 {stopwatch.ElapsedMilliseconds}ms");
        }
    }

    /// <summary>
    /// Property 17: 搜索响应应包含耗时信息
    /// **Validates: Requirements 10.6**
    /// </summary>
    [Fact]
    public async Task Search_ShouldIncludeElapsedTime()
    {
        // Arrange
        var query = "test";
        var files = GenerateMatchingFiles(query, 10);

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, 10));

        // Act
        var request = new SearchRequest(query);
        var result = await _searchService.SearchAsync(request);

        // Assert - 响应应包含耗时信息
        result.ElapsedMs.Should().BeGreaterThanOrEqualTo(0,
            "搜索响应应包含非负的耗时信息");
    }

    /// <summary>
    /// Property 17: 大量结果搜索也应在合理时间内完成
    /// **Validates: Requirements 10.6, 16.3**
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(500)]
    [InlineData(1000)]
    public async Task Search_ShouldHandleLargeResultsEfficiently(int resultCount)
    {
        // Arrange
        var query = "test";
        var files = GenerateMatchingFiles(query, resultCount);

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, resultCount));

        // Act
        var stopwatch = Stopwatch.StartNew();
        var request = new SearchRequest(query, PageSize: resultCount);
        var result = await _searchService.SearchAsync(request);
        stopwatch.Stop();

        // Assert - 即使大量结果也应在 500ms 内完成
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(500,
            $"搜索 {resultCount} 个结果应在 500ms 以内完成");
    }

    #endregion

    #region 搜索建议测试

    /// <summary>
    /// 搜索建议应返回相关结果
    /// **Validates: Requirements 10.5**
    /// </summary>
    [Theory]
    [InlineData("te", new[] { "test.txt", "template.doc", "temp.pdf" })]
    [InlineData("doc", new[] { "document.pdf", "docs.zip" })]
    [InlineData("img", new[] { "image.jpg", "img_001.png" })]
    public async Task GetSuggestions_ShouldReturnRelevantResults(string prefix, string[] expectedSuggestions)
    {
        // Arrange
        _searchRepository.GetFileNameSuggestionsAsync(_testUser.Id, prefix, Arg.Any<int>())
            .Returns(expectedSuggestions.AsEnumerable());

        // Act
        var result = await _searchService.GetSuggestionsAsync(prefix);

        // Assert
        result.Suggestions.Should().NotBeEmpty();
        result.Suggestions.Select(s => s.Text).Should().Contain(expectedSuggestions);
    }

    /// <summary>
    /// 空查询应返回最近搜索和热门搜索
    /// **Validates: Requirements 10.4, 10.5**
    /// </summary>
    [Fact]
    public async Task GetSuggestions_EmptyQuery_ShouldReturnRecentAndPopular()
    {
        // Arrange
        var recentSearches = new List<SearchHistory>
        {
            new() { Id = "1", Query = "recent1", UserId = _testUser.Id, ResultCount = 5 },
            new() { Id = "2", Query = "recent2", UserId = _testUser.Id, ResultCount = 3 }
        };
        var popularSearches = new List<(string Query, int Count)>
        {
            ("popular1", 100),
            ("popular2", 50)
        };

        _searchRepository.GetSearchHistoryAsync(_testUser.Id, Arg.Any<int>())
            .Returns(recentSearches);
        _searchRepository.GetPopularSearchesAsync(Arg.Any<int>())
            .Returns(popularSearches);

        // Act
        var result = await _searchService.GetSuggestionsAsync("");

        // Assert
        result.Suggestions.Should().Contain(s => s.Type == "recent");
        result.Suggestions.Should().Contain(s => s.Type == "popular");
    }

    #endregion

    #region 搜索历史测试

    /// <summary>
    /// 搜索历史应正确记录
    /// **Validates: Requirements 10.4**
    /// </summary>
    [Fact]
    public async Task Search_ShouldSaveHistory()
    {
        // Arrange
        var query = "test-query";
        var files = GenerateMatchingFiles(query, 5);

        _searchRepository.SearchFilesAsync(
            _testUser.Id,
            query,
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<bool>())
            .Returns((files, 5));

        // Act
        var request = new SearchRequest(query);
        await _searchService.SearchAsync(request);

        // Assert - 应该保存搜索历史
        await _searchRepository.Received(1).SaveSearchHistoryAsync(
            Arg.Is<SearchHistory>(h => h.Query == query && h.UserId == _testUser.Id));
    }

    /// <summary>
    /// 获取搜索历史应返回正确数量
    /// **Validates: Requirements 10.4**
    /// </summary>
    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(20)]
    public async Task GetHistory_ShouldReturnCorrectCount(int limit)
    {
        // Arrange
        var histories = Enumerable.Range(1, limit)
            .Select(i => new SearchHistory
            {
                Id = i.ToString(),
                Query = $"query-{i}",
                UserId = _testUser.Id,
                SearchedAt = DateTime.UtcNow.AddMinutes(-i),
                ResultCount = i
            })
            .ToList();

        _searchRepository.GetSearchHistoryAsync(_testUser.Id, limit)
            .Returns(histories);

        // Act
        var result = await _searchService.GetHistoryAsync(limit);

        // Assert
        result.Items.Count().Should().Be(limit);
    }

    /// <summary>
    /// 清除搜索历史应成功
    /// **Validates: Requirements 10.4**
    /// </summary>
    [Fact]
    public async Task ClearHistory_ShouldSucceed()
    {
        // Act
        await _searchService.ClearHistoryAsync();

        // Assert
        await _searchRepository.Received(1).ClearSearchHistoryAsync(_testUser.Id);
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 生成包含关键词的文件列表
    /// </summary>
    private static List<FileItem> GenerateMatchingFiles(string query, int count)
    {
        return Enumerable.Range(1, count)
            .Select(i => new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"{query}-file-{i}.txt",
                Path = $"/files/{query}-file-{i}.txt",
                MimeType = "text/plain",
                Size = 1024 * i,
                IsDirectory = false,
                OwnerId = "test-user-id",
                UpdatedAt = DateTime.UtcNow.AddMinutes(-i)
            })
            .ToList();
    }

    /// <summary>
    /// 生成不包含关键词的文件列表
    /// </summary>
    private static List<FileItem> GenerateNonMatchingFiles(string query, int count)
    {
        // 确保生成的文件名不包含查询关键词
        var safePrefix = query.Length > 0 ? 
            new string(query.Select(c => (char)(c + 1)).ToArray()) : 
            "other";
            
        return Enumerable.Range(1, count)
            .Select(i => new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"{safePrefix}-file-{i}.txt",
                Path = $"/files/{safePrefix}-file-{i}.txt",
                MimeType = "text/plain",
                Size = 1024 * i,
                IsDirectory = false,
                OwnerId = "test-user-id",
                UpdatedAt = DateTime.UtcNow.AddMinutes(-i)
            })
            .ToList();
    }

    #endregion
}
