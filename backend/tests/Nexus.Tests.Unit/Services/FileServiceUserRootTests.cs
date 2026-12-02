using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 上传落盘位置回归：所有用户文件必须写入 配置根/users/{userId}，
/// 这是"跨用户物理路径碰撞"问题在布局层的根治手段。
/// </summary>
public class FileServiceUserRootTests : IDisposable
{
    private readonly string _testRoot;
    private readonly IFileRepository _mockFileRepository = Substitute.For<IFileRepository>();
    private readonly IUserRepository _mockUserRepository = Substitute.For<IUserRepository>();
    private readonly IStorageProvider _mockStorageProvider = Substitute.For<IStorageProvider>();
    private readonly ICurrentUserService _mockCurrentUserService = Substitute.For<ICurrentUserService>();
    private readonly ISettingsService _mockSettingsService = Substitute.For<ISettingsService>();
    private readonly ILogger<FileService> _mockLogger = Substitute.For<ILogger<FileService>>();

    private readonly string _userId = "user-root-" + Guid.NewGuid().ToString("N")[..8];

    public FileServiceUserRootTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusUserRootTests", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_testRoot);

        _mockSettingsService.GetRootDirectoryAsync()
            .Returns(Task.FromResult(new RootDirectoryResponse(_testRoot, true)));
        _mockSettingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns((string[]?)null);

        var user = new User
        {
            Id = _userId,
            Username = "root-user",
            Email = "root@test.local",
            StorageQuota = 10L * 1024 * 1024 * 1024,
            IsActive = true
        };
        _mockUserRepository.GetByIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(user);
        _mockCurrentUserService.UserId.Returns(_userId);
        _mockCurrentUserService.IsAuthenticated.Returns(true);

        _mockFileRepository.CalculateStorageUsedAsync(_userId).Returns(0L);
        _mockFileRepository.ExistsByNameInParentAsync(
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>())
            .Returns(false);
        _mockFileRepository.ExistsForeignPhysicalPathAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
    }

    private FileService CreateService() => new(
        _mockFileRepository,
        _mockUserRepository,
        _mockStorageProvider,
        _mockCurrentUserService,
        _mockSettingsService,
        _mockLogger);

    [Fact]
    public async Task UploadAsync_ShouldWriteUnderUserRoot()
    {
        string? savedPath = null;
        FileItem? created = null;

        _mockStorageProvider.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(callInfo =>
            {
                savedPath = callInfo.ArgAt<string>(0);
                return Task.CompletedTask;
            });
        _mockFileRepository.CreateAsync(Arg.Any<FileItem>())
            .Returns(callInfo =>
            {
                created = callInfo.ArgAt<FileItem>(0);
                return Task.FromResult(created);
            });

        var service = CreateService();
        await using var stream = new MemoryStream(new byte[128]);

        await service.UploadAsync(stream, "report.txt", null);

        var expected = Path.Combine(_testRoot, "users", _userId, "report.txt");
        savedPath.Should().Be(expected, "上传必须落在调用者的用户物理根内");
        created!.PhysicalPath.Should().Be(expected);
        created.OwnerId.Should().Be(_userId);
    }

    [Fact]
    public async Task UploadAsync_ShouldRejectForeignPhysicalPath()
    {
        _mockFileRepository.ExistsForeignPhysicalPathAsync(
                _userId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var service = CreateService();
        await using var stream = new MemoryStream(new byte[128]);

        var act = async () => await service.UploadAsync(stream, "taken.txt", null);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*占用*");
        await _mockStorageProvider.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>());
    }

    [Fact]
    public async Task UploadAsync_物理孤儿文件存在时应改名而非覆盖()
    {
        var expected = Path.Combine(_testRoot, "users", _userId, "report.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
        await File.WriteAllTextAsync(expected, "orphan");
        var storage = new Nexus.Infrastructure.Storage.LocalStorageProvider(
            Substitute.For<ILogger<Nexus.Infrastructure.Storage.LocalStorageProvider>>(),
            Substitute.For<IRecycleBin>());
        var service = new FileService(
            _mockFileRepository,
            _mockUserRepository,
            storage,
            _mockCurrentUserService,
            _mockSettingsService,
            _mockLogger);
        _mockFileRepository.CreateAsync(Arg.Any<FileItem>())
            .Returns(callInfo => Task.FromResult(callInfo.ArgAt<FileItem>(0)));
        await using var stream = new MemoryStream(new byte[128]);

        await service.UploadAsync(stream, "report.txt", null);

        (await File.ReadAllTextAsync(expected)).Should().Be("orphan");
        File.Exists(Path.Combine(Path.GetDirectoryName(expected)!, "report (1).txt")).Should().BeTrue();
    }

    public void Dispose()
    {
        if (Directory.Exists(_testRoot))
        {
            try { Directory.Delete(_testRoot, recursive: true); } catch (IOException) { }
        }
    }
}