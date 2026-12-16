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
/// 缩略图尺寸归一化与并发安全测试。
/// 背景：GetThumbnailAsync 接受 50..800 任意宽高并各生成一份缓存文件，
/// 恶意或异常调用可制造数十万缓存变体；尺寸收敛到标准档位后，
/// 133x77 应落到 128x80 并以归一化后的路径缓存。
/// </summary>
public class FileServiceThumbnailOptimizationTests : IDisposable
{
    private readonly string _imagePath;
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly User _user;
    private readonly FileItem _file;
    private readonly string _generatedCachePath;

    public FileServiceThumbnailOptimizationTests()
    {
        _imagePath = Path.Combine(Path.GetTempPath(), $"nexus_thumb_opt_{Guid.NewGuid():N}.png");
        using (var image = new Image<Rgba32>(100, 50))
        {
            image.SaveAsPng(_imagePath);
        }

        _user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "thumb-opt-user",
            Email = "thumb-opt@test.local",
            StorageQuota = -1,
            IsActive = true
        };
        _file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "opt.png",
            Path = "/opt.png",
            PhysicalPath = _imagePath,
            MimeType = "image/png",
            IsDirectory = false,
            IsDeleted = false,
            OwnerId = _user.Id,
            Size = new FileInfo(_imagePath).Length,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _generatedCachePath = Path.Combine(
            Path.GetTempPath(), "nexus-thumbnails", $"{_file.Id}_128x80.jpg");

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
        try { File.Delete(_generatedCachePath); } catch { /* 同上 */ }
    }

    private FileService CreateService() => new(
        _fileRepository,
        _userRepository,
        Substitute.For<IStorageProvider>(),
        _currentUser,
        Substitute.For<ISettingsService>(),
        NullLogger<FileService>.Instance);

    [Fact]
    public async Task 任意尺寸请求_应归一化到最近标准档位并按档位路径缓存()
    {
        var service = CreateService();

        var result = await service.GetThumbnailAsync(_file.Id, 133, 77, CancellationToken.None);
        result.Stream.Dispose();

        // 133 → 128（最近档位），77 → 80（最近档位）
        File.Exists(_generatedCachePath).Should().BeTrue();
    }

    [Fact]
    public async Task 并发请求同一缩略图_全部成功且只留一份完整缓存()
    {
        var service = CreateService();

        var tasks = Enumerable.Range(0, 6)
            .Select(_ => service.GetThumbnailAsync(_file.Id, 128, 80, CancellationToken.None))
            .ToArray();
        var results = await Task.WhenAll(tasks);
        try
        {
            foreach (var result in results)
            {
                result.ContentType.Should().Be("image/jpeg");
                result.Size.Should().BeGreaterThan(0);
            }
        }
        finally
        {
            foreach (var result in results) result.Stream.Dispose();
        }

        File.Exists(_generatedCachePath).Should().BeTrue();
        var tempFiles = Directory.GetFiles(Path.GetDirectoryName(_generatedCachePath)!, $"{_file.Id}_128x80.jpg.*.tmp");
        tempFiles.Should().BeEmpty();
    }
}
