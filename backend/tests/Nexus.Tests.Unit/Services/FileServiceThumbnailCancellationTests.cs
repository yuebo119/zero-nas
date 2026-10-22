using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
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
}