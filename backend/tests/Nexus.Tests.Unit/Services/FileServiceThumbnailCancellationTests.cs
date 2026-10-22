using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 缩略图生成的取消语义测试。
/// 背景：GenerateThumbnailAsync 的兜底分支是「解码失败就返回整张原图」，
/// 一旦把取消也当成解码失败，客户端断开会触发「读入整张原图」这种更重的操作。
/// 因此取消必须在兜底 catch 之前重抛。
/// </summary>
public class FileServiceThumbnailCancellationTests : IDisposable
{
    // 1x1 透明 PNG
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private readonly string _imagePath;
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly User _user;
    private readonly FileItem _file;

    public FileServiceThumbnailCancellationTests()
    {
        _imagePath = Path.Combine(Path.GetTempPath(), $"nexus_thumb_{Guid.NewGuid():N}.png");
        File.WriteAllBytes(_imagePath, TinyPng);

        _user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "thumb-user",
            Email = "thumb@test.local",
            StorageQuota = -1,
            IsActive = true
        };

        _file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "photo.png",
            Path = "/photo.png",
            PhysicalPath = _imagePath,
            MimeType = "image/png",
            IsDirectory = false,
            IsDeleted = false,
            OwnerId = _user.Id,
            Size = TinyPng.Length,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _fileRepository = Substitute.For<IFileRepository>();
        _userRepository = Substitute.For<IUserRepository>();
        _currentUser = Substitute.For<ICurrentUserService>();

        _currentUser.UserId.Returns(_user.Id);
        _userRepository.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);
        _fileRepository.GetByIdAsync(_file.Id, Arg.Any<CancellationToken>()).Returns(_file);
    }

    public void Dispose()
    {
        try { File.Delete(_imagePath); } catch { /* 清理失败不影响结论 */ }
        // 清掉可能生成的缩略图缓存，避免影响后续运行
        var cachePath = Path.Combine(
            Path.GetTempPath(), "nexus-thumbnails", $"{_file.Id}_80x80.jpg");
        try { File.Delete(cachePath); } catch { /* 同上 */ }
    }

    private FileService CreateService() => new(
        _fileRepository,
        _userRepository,
        Substitute.For<IStorageProvider>(),
        _currentUser,
        Substitute.For<ISettingsService>(),
        NullLogger<FileService>.Instance);

    [Fact]
    public async Task 已取消的令牌_缩略图生成应抛出取消异常而非返回原图()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.GetThumbnailAsync(_file.Id, 80, 80, cts.Token);

        // 关键语义：必须抛取消，不能走「失败就返回整张原图」的兜底
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 未取消时_缩略图生成正常()
    {
        var service = CreateService();

        var result = await service.GetThumbnailAsync(_file.Id, 80, 80, CancellationToken.None);

        result.ContentType.Should().Be("image/jpeg");
        result.Size.Should().BeGreaterThan(0);
        result.Stream.Dispose();
    }

    /// <summary>
    /// 真正验证缩放行为：用 100x50 的源图请求 80x80，产物应是 80x40。
    /// 原先这条断言只存在于一组「自测自」的属性测试里（在测试内重算一遍宽高比
    /// 再断言自己的结果），对产品代码零保护，已随死代码一起删除。
    /// </summary>
    [Fact]
    public async Task 未取消时_缩略图应保持宽高比()
    {
        var widePath = Path.Combine(Path.GetTempPath(), $"nexus_wide_{Guid.NewGuid():N}.png");
        try
        {
            using (var src = new Image<Rgba32>(100, 50))
            {
                await src.SaveAsPngAsync(widePath);
            }

            var file = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "wide.png",
                Path = "/wide.png",
                PhysicalPath = widePath,
                MimeType = "image/png",
                IsDirectory = false,
                IsDeleted = false,
                OwnerId = _user.Id,
                Size = 100,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _fileRepository.GetByIdAsync(file.Id, Arg.Any<CancellationToken>()).Returns(file);

            var service = CreateService();
            var result = await service.GetThumbnailAsync(file.Id, 80, 80, CancellationToken.None);

            using var produced = await Image.LoadAsync(result.Stream);
            produced.Width.Should().Be(80);
            produced.Height.Should().Be(40);
        }
        finally
        {
            try { File.Delete(widePath); } catch { /* 清理失败不影响结论 */ }
        }
    }

    /// <summary>
    /// 不可解码的图片会走「返回原图」兜底。此时必须按文件真实 MIME 响应：
    /// 若仍声明 image/jpeg，而响应又带 X-Content-Type-Options: nosniff，
    /// 浏览器会拒绝渲染（实测：不可解码 PNG 被标为 image/jpeg，body 是 PNG 签名）。
    /// </summary>
    [Fact]
    public async Task 解码失败走兜底时_应按真实MIME响应且不写缓存()
    {
        var brokenPath = Path.Combine(Path.GetTempPath(), $"nexus_broken_{Guid.NewGuid():N}.png");
        File.WriteAllBytes(brokenPath, [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02, 0x03]);

        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "broken.png",
            Path = "/broken.png",
            PhysicalPath = brokenPath,
            MimeType = "image/png",
            IsDirectory = false,
            IsDeleted = false,
            OwnerId = _user.Id,
            Size = 8,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        try
        {
            _fileRepository.GetByIdAsync(file.Id, Arg.Any<CancellationToken>()).Returns(file);
            var service = CreateService();

            var result = await service.GetThumbnailAsync(file.Id, 64, 64, CancellationToken.None);

            result.ContentType.Should().Be("image/png");
            result.Size.Should().Be(8);

            // 兜底结果不应进入缓存，否则缓存命中分支会重现同一个 MIME 错标
            var cachePath = Path.Combine(
                Path.GetTempPath(), "nexus-thumbnails", $"{file.Id}_64x64.jpg");
            File.Exists(cachePath).Should().BeFalse();
            result.Stream.Dispose();
        }
        finally
        {
            try { File.Delete(brokenPath); } catch { /* 清理失败不影响结论 */ }
        }
    }
}