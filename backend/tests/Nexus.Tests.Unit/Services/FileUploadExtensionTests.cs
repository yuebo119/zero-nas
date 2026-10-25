using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 上传扩展名白名单测试
/// 锁定 storage.allowed_file_types 的 opt-in 语义：管理员从未保存过该列表时不限制
/// （保持存量行为），保存后按列表强制（普通上传与分片上传同一规则）。
/// 改造前该设置只有 DTO 没有任何消费方，配了也不生效。
/// </summary>
public class FileUploadExtensionTests
{
    private readonly IFileRepository _fileRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISettingsService _settingsService;
    private readonly User _user;

    public FileUploadExtensionTests()
    {
        _fileRepository = Substitute.For<IFileRepository>();
        _userRepository = Substitute.For<IUserRepository>();
        _storageProvider = Substitute.For<IStorageProvider>();
        _currentUserService = Substitute.For<ICurrentUserService>();
        _settingsService = Substitute.For<ISettingsService>();

        _user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "tester",
            IsActive = true,
            Role = UserRole.User,
        };
        _currentUserService.UserId.Returns(_user.Id);
        _currentUserService.IsAuthenticated.Returns(true);
        _userRepository.GetByIdAsync(_user.Id).Returns(Task.FromResult<User?>(_user));
        _fileRepository.ExistsByNameInParentAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>())
            .Returns(false);
        _fileRepository.GetBreadcrumbsAsync(Arg.Any<string?>(), Arg.Any<string>())
            .Returns(Task.FromResult<IEnumerable<FileItem>>([]));
    }

    private FileService CreateService() => new(
        _fileRepository,
        _userRepository,
        _storageProvider,
        _currentUserService,
        _settingsService,
        NullLogger<FileService>.Instance);

    /// <summary>未配置白名单（键不存在）时不限制，保持存量上传行为</summary>
    [Fact]
    public async Task UploadAsync_WhenWhitelistNotConfigured_ShouldNotRestrictExtension()
    {
        _settingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns((string[]?)null);

        using var stream = new MemoryStream([1, 2, 3]);

        // 不放行扩展名校验时会上传流程继续走下去（磁盘保存），不应抛扩展名错误
        var exception = await Record.ExceptionAsync(() =>
            CreateService().UploadAsync(stream, "anything.xyz", null));

        if (exception is ArgumentException argEx)
        {
            Assert.DoesNotContain("不允许上传", argEx.Message);
        }
    }

    /// <summary>配置白名单后，不在列表内的扩展名被拒绝（普通上传）</summary>
    [Fact]
    public async Task UploadAsync_WhenExtensionNotInWhitelist_ShouldThrow()
    {
        _settingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns([".txt"]);

        using var stream = new MemoryStream([1, 2, 3]);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateService().UploadAsync(stream, "malware.exe", null));
        Assert.Contains("不允许上传", ex.Message);
    }

    /// <summary>白名单匹配时大小写不敏感（.TXT 与 .txt 等价）</summary>
    [Fact]
    public async Task UploadAsync_WhitelistMatch_ShouldBeCaseInsensitive()
    {
        _settingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns([".TXT"]);

        using var stream = new MemoryStream([1, 2, 3]);

        var exception = await Record.ExceptionAsync(() =>
            CreateService().UploadAsync(stream, "notes.txt", null));

        if (exception is ArgumentException argEx)
        {
            Assert.DoesNotContain("不允许上传", argEx.Message);
        }
    }

    /// <summary>分片上传合并时同样校验（不能在合并时才放行）</summary>
    [Fact]
    public async Task MergeChunksAsync_WhenExtensionNotInWhitelist_ShouldThrow()
    {
        _settingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns([".txt"]);

        var request = new MergeChunksRequest(Guid.NewGuid().ToString(), "video.mp4");

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateService().MergeChunksAsync(request));
        Assert.Contains("不允许上传", ex.Message);
    }
}
