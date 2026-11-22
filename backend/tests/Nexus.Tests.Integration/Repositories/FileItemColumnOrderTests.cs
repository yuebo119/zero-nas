using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// FileItem 列序兼容集成测试。
///
/// 背景：存量库的 FileItems 表经 DbInitializerPalorm.FillMissingColumnsAsync 的
/// ALTER TABLE 补列后，Hash 列位于表尾，与实体声明序（第 8 位）不一致。
/// PalORM 按结果集序号映射并校验列序，SELECT * 直接踩雷：
/// "Query column order mismatch for 'FileItem': result column 7 is 'IsDirectory'
/// but entity declaration order expects 'Hash'"。
///
/// 本测试把 FileItems 重建成存量库形态（Hash 在表尾）后跑各查询路径，
/// 锁定"显式列清单按实体声明序"这一修复；修复前这些用例全部抛
/// InvalidOperationException。
/// </summary>
public class FileItemColumnOrderTests : RepositoryTestBase
{
    private readonly AIRepository _aiRepository;
    private readonly FileRepository _fileRepository;

    public FileItemColumnOrderTests()
    {
        _aiRepository = new AIRepository(PalormPool);
        _fileRepository = new FileRepository(PalormPool);
    }

    /// <summary>
    /// 把 FileItems 重建成存量库形态：实体属性里 Hash 之后的列序不变，
    /// Hash 被 ALTER TABLE 追加到表尾（FillMissingColumnsAsync 的产物）。
    /// </summary>
    private async Task RebuildFileItemsAsLegacyOrderAsync()
    {
        await using var db = await PalormPool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create("DROP TABLE IF EXISTS FileItems"));
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "CREATE TABLE FileItems (" +
            "Id TEXT NOT NULL PRIMARY KEY, " +
            "Name TEXT NOT NULL, " +
            "Path TEXT NOT NULL, " +
            "PhysicalPath TEXT NOT NULL, " +
            "Size INTEGER NOT NULL, " +
            "MimeType TEXT NULL, " +
            "Extension TEXT NULL, " +
            "IsDirectory INTEGER NOT NULL, " +
            "ParentId TEXT NULL, " +
            "OwnerId TEXT NOT NULL, " +
            "ThumbnailPath TEXT NULL, " +
            "IsDeleted INTEGER NOT NULL, " +
            "DeletedAt TEXT NULL, " +
            "CreatedAt TEXT NOT NULL, " +
            "UpdatedAt TEXT NOT NULL, " +
            "Hash TEXT NULL, " +
            "LastAccessAt TEXT NULL)")); // Hash 与 LastAccessAt 追加在表尾，即 ALTER 补列后的位置
    }

    /// <summary>创建测试文件（基类只有文件夹助手）</summary>
    private async Task<FileItem> CreateTestFileAsync(
        string ownerId,
        string name,
        string hash,
        string? parentId = null)
    {
        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            Path = $"/{name}",
            PhysicalPath = $"/storage/{name}",
            Size = 2048,
            MimeType = "image/jpeg",
            Extension = ".jpg",
            Hash = hash,
            IsDirectory = false,
            OwnerId = ownerId,
            ParentId = parentId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(file);
        return file;
    }

    [Fact]
    public async Task GetPendingPhotosAsync_存量库Hash列在表尾_应正常返回且字段不错位()
    {
        // Arrange
        await RebuildFileItemsAsLegacyOrderAsync();
        var user = await CreateTestUserAsync();
        var photo = await CreateTestFileAsync(user.Id, "photo.jpg", "hash-abc123");

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(new MediaMetadata
        {
            FileId = photo.Id,
            Type = MediaType.Photo,
            IsProcessed = false
        });

        // Act
        var result = await _aiRepository.GetPendingPhotosAsync(10);

        // Assert
        result.Should().ContainSingle();
        var item = result[0];
        item.Id.Should().Be(photo.Id);
        item.Name.Should().Be("photo.jpg");
        // 列序不错位的核心断言：Hash 必须落在 Hash 属性，而不是被 IsDirectory 吃掉
        item.Hash.Should().Be("hash-abc123");
        item.IsDirectory.Should().BeFalse();
    }

    [Fact]
    public async Task GetFilesAsync_存量库Hash列在表尾_分页查询应正常()
    {
        // Arrange
        await RebuildFileItemsAsLegacyOrderAsync();
        var user = await CreateTestUserAsync();
        var file = await CreateTestFileAsync(user.Id, "doc.jpg", "hash-def456");

        // Act
        var (items, total) = await _fileRepository.GetFilesAsync(
            user.Id, null, null, null, "name", "asc", 1, 10);

        // Assert
        total.Should().Be(1);
        var item = items.Should().ContainSingle().Subject;
        item.Hash.Should().Be("hash-def456");
        item.IsDirectory.Should().BeFalse();
        item.Size.Should().Be(2048);
    }

    [Fact]
    public async Task GetBreadcrumbsAsync_存量库Hash列在表尾_递归CTE应正常()
    {
        // Arrange
        await RebuildFileItemsAsLegacyOrderAsync();
        var user = await CreateTestUserAsync();
        var folder = await CreateTestFolderAsync(user.Id, name: "docs");
        var file = await CreateTestFileAsync(user.Id, "readme.jpg", "hash-ghi789", parentId: folder.Id);

        // Act
        var breadcrumbs = (await _fileRepository.GetBreadcrumbsAsync(file.Id, file.OwnerId)).ToList();

        // Assert
        breadcrumbs.Should().HaveCount(2);
        breadcrumbs[0].Id.Should().Be(folder.Id);
        breadcrumbs[1].Id.Should().Be(file.Id);
        breadcrumbs[1].Hash.Should().Be("hash-ghi789");
    }

    [Fact]
    public async Task GetAllChildrenAsync_存量库Hash列在表尾_递归CTE应正常()
    {
        // Arrange
        await RebuildFileItemsAsLegacyOrderAsync();
        var user = await CreateTestUserAsync();
        var root = await CreateTestFolderAsync(user.Id, name: "root");
        var child = await CreateTestFolderAsync(user.Id, name: "child", parentId: root.Id);
        var file = await CreateTestFileAsync(user.Id, "deep.jpg", "hash-jkl012", parentId: child.Id);

        // Act
        var descendants = (await _fileRepository.GetAllChildrenAsync(root.Id)).ToList();

        // Assert
        descendants.Should().HaveCount(2);
        descendants.Single(d => d.Id == file.Id).Hash.Should().Be("hash-jkl012");
        descendants.Single(d => d.Id == child.Id).IsDirectory.Should().BeTrue();
    }

    [Fact]
    public async Task SearchPhotosByTagAsync_存量库Hash列在表尾_JOIN查询应正常()
    {
        // Arrange
        await RebuildFileItemsAsLegacyOrderAsync();
        var user = await CreateTestUserAsync();
        var photo = await CreateTestFileAsync(user.Id, "tagged.jpg", "hash-mno345");

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(new MediaMetadata
        {
            FileId = photo.Id,
            Type = MediaType.Photo,
            IsProcessed = true,
            Tags = "cat,animal"
        });

        // Act
        var result = await _aiRepository.SearchPhotosByTagAsync(user.Id, "cat", 10);

        // Assert
        var item = result.Should().ContainSingle().Subject;
        item.Id.Should().Be(photo.Id);
        item.Hash.Should().Be("hash-mno345");
    }
}
