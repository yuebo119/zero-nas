using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using Xunit;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// SearchRepository 集成测试。
/// 覆盖 GetFileNameSuggestionsAsync 的 SQL 生成（曾生成含非法 ASC 列名的 SQL 直接抛错）。
/// </summary>
public class SearchRepositoryTests : RepositoryTestBase
{
    [Fact]
    public async Task GetFileNameSuggestionsAsync_Should_Return_Matching_File_Names()
    {
        var user = await CreateTestUserAsync();
        await using var db = await PalormPool.RentAsync();
        await db.BulkInsertAsync(new List<FileItem>
        {
            NewFile("file-alpha.bin", user.Id),
            NewFile("file-beta.bin", user.Id),
            NewFile("other.bin", user.Id)
        }, 100);

        var repo = new SearchRepository(PalormPool, CreateLogger<SearchRepository>());

        var suggestions = (await repo.GetFileNameSuggestionsAsync(user.Id, "file", 10)).ToList();

        Assert.Contains("file-alpha.bin", suggestions);
        Assert.Contains("file-beta.bin", suggestions);
        Assert.DoesNotContain("other.bin", suggestions);
    }

    [Fact]
    public async Task GetFileNameSuggestionsAsync_Should_Not_Throw_And_Respect_Limit()
    {
        var user = await CreateTestUserAsync();
        await using var db = await PalormPool.RentAsync();
        await db.BulkInsertAsync(new List<FileItem>
        {
            NewFile("file-a.bin", user.Id),
            NewFile("file-b.bin", user.Id),
            NewFile("file-c.bin", user.Id)
        }, 100);

        var repo = new SearchRepository(PalormPool, CreateLogger<SearchRepository>());

        var suggestions = (await repo.GetFileNameSuggestionsAsync(user.Id, "file", 2)).ToList();

        Assert.Equal(2, suggestions.Count);
    }

    private static FileItem NewFile(string name, string ownerId) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Name = name,
        Path = $"/{name}",
        PhysicalPath = $"/storage/{name}",
        Size = 1024,
        MimeType = "application/octet-stream",
        Extension = ".bin",
        IsDirectory = false,
        OwnerId = ownerId,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };
}
