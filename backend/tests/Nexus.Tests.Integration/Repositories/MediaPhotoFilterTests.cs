using FluentAssertions;
using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// 照片筛选（相册 / 人物）的语义锁定测试。
/// 回归背景（2026-10-24 审计 P2）：
/// - albumId 参数被调用方直接丢弃，按相册筛选静默返回全部照片；
/// - personId 用 `m.Faces LIKE %id%` 匹配，而 Faces 列存的是框坐标/置信度 JSON，
///   不含 PersonId，命中恒为空。
/// 两者都表现为“接口成功但结果错误”，用户无法察觉。
/// </summary>
public class MediaPhotoFilterTests : RepositoryTestBase
{
    private readonly MediaRepository _repository;

    public MediaPhotoFilterTests()
    {
        _repository = new MediaRepository(PalormPool);
    }

    private async Task<FileItem> CreatePhotoAsync(string ownerId, string name)
    {
        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            Path = $"/{name}",
            PhysicalPath = $"/storage/{name}",
            Size = 1024,
            MimeType = "image/jpeg",
            Extension = ".jpg",
            IsDirectory = false,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(file);
        await db.InsertAsync(new MediaMetadata
        {
            FileId = file.Id,
            Type = MediaType.Photo,
            IsProcessed = true
        });

        return file;
    }

    [Fact]
    public async Task GetPhotosAsync_WithAlbumFilter_ShouldReturnOnlyAlbumPhotos()
    {
        const string owner = "filter-owner-1";
        var inAlbum = await CreatePhotoAsync(owner, "in-album.jpg");
        var notInAlbum = await CreatePhotoAsync(owner, "not-in-album.jpg");

        await using (var db = await PalormPool.RentAsync())
        {
            // AlbumPhotos 未注册到测试池的实体映射，直接走原生 SQL 播种
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES ({0}, {1}, {2}, {3})",
                "album-1", inAlbum.Id, 0, DateTime.UtcNow));
        }

        var (albumItems, albumTotal) = await _repository.GetPhotosAsync(
            owner, "album-1", null, null, null, 1, 20);
        var (allItems, allTotal) = await _repository.GetPhotosAsync(
            owner, null, null, null, null, 1, 20);

        albumItems.Select(m => m.FileId).Should().Equal(inAlbum.Id);
        albumTotal.Should().Be(1);
        allTotal.Should().Be(2, "不带筛选时两张照片都应返回");
        allItems.Select(m => m.FileId).Should().Contain(notInAlbum.Id);
    }

    [Fact]
    public async Task GetPhotosAsync_WithPersonFilter_ShouldReturnOnlyPhotosOfThatPerson()
    {
        const string owner = "filter-owner-2";
        var photoOfPerson = await CreatePhotoAsync(owner, "person.jpg");
        var otherPhoto = await CreatePhotoAsync(owner, "other.jpg");

        await using (var db = await PalormPool.RentAsync())
        {
            await db.InsertAsync(new Face
            {
                PhotoId = photoOfPerson.Id,
                PersonId = "person-1",
                X = 1,
                Y = 1,
                Width = 10,
                Height = 10,
                Confidence = 0.9f
            });
        }

        var (personItems, personTotal) = await _repository.GetPhotosAsync(
            owner, null, null, null, "person-1", 1, 20);

        personItems.Select(m => m.FileId).Should().Equal(photoOfPerson.Id);
        personTotal.Should().Be(1);
        personItems.Select(m => m.FileId).Should().NotContain(otherPhoto.Id);
    }

    [Fact]
    public async Task GetPhotosAsync_WithUnknownAlbum_ShouldReturnEmpty()
    {
        const string owner = "filter-owner-3";
        await CreatePhotoAsync(owner, "lonely.jpg");

        var (items, total) = await _repository.GetPhotosAsync(
            owner, "album-does-not-exist", null, null, null, 1, 20);

        items.Should().BeEmpty();
        total.Should().Be(0);
    }
}