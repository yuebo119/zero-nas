using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Services;

/// <summary>
/// MediaService 单元测试 — 相册管理
/// </summary>
public class MediaServiceTests
{
    private readonly Mock<IMediaRepository> _mediaRepoMock = new();
    private readonly Mock<IFileRepository> _fileRepoMock = new();
    private readonly Mock<IStorageProvider> _storageProviderMock = new();
    private readonly Mock<IHttpContextAccessor> _httpContextAccessorMock = new();
    private readonly Mock<ISettingsRepository> _settingsRepoMock = new();
    private readonly Mock<IServiceScopeFactory> _scopeFactoryMock = new();
    private readonly Mock<ILogger<MediaService>> _loggerMock = new();
    private readonly MediaMetadataExtractor _metadataExtractor = new(new Mock<ILogger<MediaMetadataExtractor>>().Object);

    private MediaService CreateService(string userId = "user1")
    {
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId) };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);
        var context = new DefaultHttpContext { User = principal };
        _httpContextAccessorMock.Setup(a => a.HttpContext).Returns(context);

        return new MediaService(
            _mediaRepoMock.Object,
            _fileRepoMock.Object,
            _storageProviderMock.Object,
            _httpContextAccessorMock.Object,
            _settingsRepoMock.Object,
            _scopeFactoryMock.Object,
            _loggerMock.Object,
            _metadataExtractor);
    }

    [Fact]
    public async Task GetAlbumsAsync_ReturnsAlbumDtos()
    {
        // Arrange
        var albums = new List<Album>
        {
            new()
            {
                Id = "a1", Name = "旅行", OwnerId = "user1",
                CoverPhotoId = "p1",
                Photos = new List<AlbumPhoto> { new() { AlbumId = "a1", PhotoId = "p1" } }
            },
            new()
            {
                Id = "a2", Name = "家庭", OwnerId = "user1",
                CoverPhotoId = null,
                Photos = new List<AlbumPhoto>()
            }
        };
        _mediaRepoMock.Setup(r => r.GetAlbumsByOwnerAsync("user1")).ReturnsAsync(albums);
        var svc = CreateService();

        // Act
        var result = (await svc.GetAlbumsAsync()).ToList();

        // Assert
        result.Should().HaveCount(2);
        result[0].Name.Should().Be("旅行");
        result[0].PhotoCount.Should().Be(1);
        result[0].CoverUrl.Should().Contain("p1");
        result[1].Name.Should().Be("家庭");
        result[1].CoverUrl.Should().BeNull();
    }

    [Fact]
    public async Task CreateAlbumAsync_WithPhotos_CreatesAndAddsPhotos()
    {
        // Arrange
        _mediaRepoMock.Setup(r => r.CreateAlbumAsync(It.IsAny<Album>()))
            .ReturnsAsync((Album a, CancellationToken _) => a);
        _mediaRepoMock.Setup(r => r.AddPhotosToAlbumAsync(It.IsAny<string>(), It.IsAny<IEnumerable<AlbumPhoto>>()))
            .Returns(Task.CompletedTask);
        _mediaRepoMock.Setup(r => r.GetAlbumPhotoCountAsync(It.IsAny<string>())).ReturnsAsync(3);
        var svc = CreateService();

        // Act
        var result = await svc.CreateAlbumAsync("新相册", new[] { "p1", "p2", "p3" });

        // Assert
        result.Name.Should().Be("新相册");
        result.PhotoCount.Should().Be(3);
        _mediaRepoMock.Verify(r => r.CreateAlbumAsync(It.Is<Album>(a => a.Name == "新相册")), Times.Once);
        _mediaRepoMock.Verify(r => r.AddPhotosToAlbumAsync(It.IsAny<string>(), It.IsAny<IEnumerable<AlbumPhoto>>()), Times.Once);
    }

    [Fact]
    public async Task CreateAlbumAsync_EmptyName_ThrowsArgumentException()
    {
        var svc = CreateService();

        await svc.Invoking(s => s.CreateAlbumAsync("", Array.Empty<string>()))
            .Should().ThrowAsync<ArgumentException>()
            .WithMessage("*不能为空*");
    }

    [Fact]
    public async Task CreateAlbumAsync_NoPhotos_SkipsAddPhotos()
    {
        // Arrange
        _mediaRepoMock.Setup(r => r.CreateAlbumAsync(It.IsAny<Album>()))
            .ReturnsAsync((Album a, CancellationToken _) => a);
        _mediaRepoMock.Setup(r => r.GetAlbumPhotoCountAsync(It.IsAny<string>())).ReturnsAsync(0);
        var svc = CreateService();

        // Act
        var result = await svc.CreateAlbumAsync("空相册", Array.Empty<string>());

        // Assert
        result.PhotoCount.Should().Be(0);
        _mediaRepoMock.Verify(r => r.AddPhotosToAlbumAsync(It.IsAny<string>(), It.IsAny<IEnumerable<AlbumPhoto>>()), Times.Never);
    }
}
