using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 回收站恢复的数据完整性锁定测试。
/// 回归背景（2026-10-24 审计 P1-2）：删除文件入回收站后再上传同名文件，
/// 恢复旧记录会用回收站里的旧内容覆盖新文件（WindowsRecycleBin 曾用
/// File.Move(..., overwrite: true)），随后 DB 唯一索引冲突让请求 500，
/// 新文件内容已不可恢复。
/// </summary>
public class FileServiceRestoreTests : IDisposable
{
    private const string UserId = "user-restore";

    private readonly string _testRoot;
    private readonly IFileRepository _fileRepository = Substitute.For<IFileRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IStorageProvider _storageProvider = Substitute.For<IStorageProvider>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ILogger<FileService> _logger = Substitute.For<ILogger<FileService>>();
    private readonly FileService _service;

    public FileServiceRestoreTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusRestoreTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testRoot);

        _settings.GetRootDirectoryAsync()
            .Returns(Task.FromResult(new RootDirectoryResponse(Path: _testRoot, IsConfigured: true)));
        _settings.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns((string[]?)null);

        _currentUser.UserId.Returns(UserId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsAdmin.Returns(false);

        _userRepository.GetByIdAsync(UserId)
            .Returns(Task.FromResult<User?>(new User
            {
                Id = UserId,
                Username = "restore-user",
                Role = UserRole.User,
                IsActive = true
            }));

        _service = new FileService(
            _fileRepository,
            _userRepository,
            _storageProvider,
            _currentUser,
            _settings,
            _logger);
    }

    private static FileItem DeletedFile() => new()
    {
        Id = "old-file-id",
        OwnerId = UserId,
        Name = "report.txt",
        Path = "report.txt",
        PhysicalPath = $"users/{UserId}/report.txt",
        IsDeleted = true,
        DeletedAt = DateTime.UtcNow.AddHours(-1),
        Size = 11,
        IsDirectory = false
    };

    [Fact]
    public async Task RestoreFromRecycleBinAsync_WithActiveSibling_ShouldThrowConflictAndNotTouchStorage()
    {
        var file = DeletedFile();
        _fileRepository.GetByIdAsync(file.Id).Returns(Task.FromResult<FileItem?>(file));
        _fileRepository.ExistsByNameInParentAsync(file.Name, file.ParentId, UserId, file.Id)
            .Returns(true);

        var act = async () => await _service.RestoreFromRecycleBinAsync(file.Id);

        await act.Should().ThrowAsync<FileRestoreConflictException>(
            "同名活跃文件存在时恢复会覆盖其内容");
        await _storageProvider.DidNotReceive().RestoreFromRecycleBinAsync(Arg.Any<string>());
        await _fileRepository.DidNotReceive().UpdateAsync(Arg.Any<FileItem>());
    }

    [Fact]
    public async Task RestoreFromRecycleBinAsync_WithoutConflict_ShouldRestoreAndClearDeletedFlag()
    {
        var file = DeletedFile();
        _fileRepository.GetByIdAsync(file.Id).Returns(Task.FromResult<FileItem?>(file));
        _fileRepository.ExistsByNameInParentAsync(file.Name, file.ParentId, UserId, file.Id)
            .Returns(false);

        var result = await _service.RestoreFromRecycleBinAsync(file.Id);

        result.Should().NotBeNull();
        file.IsDeleted.Should().BeFalse();
        file.DeletedAt.Should().BeNull();
        await _storageProvider.Received(1).RestoreFromRecycleBinAsync(file.PhysicalPath);
        await _fileRepository.Received(1).UpdateAsync(file);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testRoot))
        {
            try { Directory.Delete(_testRoot, true); } catch { /* 清理失败不影响结论 */ }
        }
        GC.SuppressFinalize(this);
    }
}
