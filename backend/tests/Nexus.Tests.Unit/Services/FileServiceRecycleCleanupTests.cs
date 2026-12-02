using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 回收站保留期清理的契约锁定测试。
/// 背景（2026-10-24 审计 P2）：回收站里的物理文件不占配额也没有上限，
/// 长期无人清理会持续占用磁盘；新增后台任务按 recycle.retention_days 永久删除过期项。
/// </summary>
public class FileServiceRecycleCleanupTests : IDisposable
{
    private readonly string _testRoot;
    private readonly IFileRepository _fileRepository = Substitute.For<IFileRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IStorageProvider _storageProvider = Substitute.For<IStorageProvider>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ILogger<FileService> _logger = Substitute.For<ILogger<FileService>>();
    private readonly FileService _service;

    public FileServiceRecycleCleanupTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusRecycleCleanupTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testRoot);

        _settings.GetRootDirectoryAsync()
            .Returns(Task.FromResult(new RootDirectoryResponse(Path: _testRoot, IsConfigured: true)));

        _service = new FileService(
            _fileRepository,
            _userRepository,
            _storageProvider,
            _currentUser,
            _settings,
            _logger);
    }

    private static FileItem RecycledFile(string id = "recycled-1") => new()
    {
        Id = id,
        OwnerId = "user-1",
        Name = "old.txt",
        Path = "old.txt",
        PhysicalPath = Path.Combine(Path.GetTempPath(), id + ".txt"),
        IsDeleted = true,
        DeletedAt = DateTime.UtcNow.AddDays(-60),
        Size = 10,
        IsDirectory = false
    };

    [Fact]
    public async Task CleanupExpiredRecycleBinAsync_WithRetentionDisabled_ShouldNotQueryRepository()
    {
        _settings.GetSettingAsync(SystemSettingKeys.RecycleBinRetentionDays, 30)
            .Returns(Task.FromResult(0));

        var deleted = await _service.CleanupExpiredRecycleBinAsync();

        deleted.Should().Be(0);
        await _fileRepository.DidNotReceive().GetExpiredRecycledAsync(
            Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CleanupExpiredRecycleBinAsync_ShouldCascadeAndDeletePhysicalFile()
    {
        _settings.GetSettingAsync(SystemSettingKeys.RecycleBinRetentionDays, 30)
            .Returns(Task.FromResult(30));

        var item = RecycledFile();
        _fileRepository.GetExpiredRecycledAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<FileItem> { item }));

        var deleted = await _service.CleanupExpiredRecycleBinAsync();

        deleted.Should().Be(1);
        await _fileRepository.Received(1).DeleteCascadeByFileIdsAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.Contains(item.Id)), Arg.Any<CancellationToken>());
        await _storageProvider.Received(1).DeleteFromRecycleBinAsync(item.PhysicalPath);
        await _storageProvider.DidNotReceive().DeleteAsync(item.PhysicalPath);
        await _fileRepository.Received(1).DeleteManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.Contains(item.Id)));
    }

    [Fact]
    public async Task CleanupExpiredRecycleBinAsync_WhenOneItemFails_ShouldContinueAndReturnRemainingCount()
    {
        _settings.GetSettingAsync(SystemSettingKeys.RecycleBinRetentionDays, 30)
            .Returns(Task.FromResult(30));

        var failing = RecycledFile("recycled-fail");
        var ok = RecycledFile("recycled-ok");
        _fileRepository.GetExpiredRecycledAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<FileItem> { failing, ok }));

        _fileRepository.DeleteCascadeByFileIdsAsync(
                Arg.Is<IEnumerable<string>>(ids => ids.Contains(failing.Id)), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("锁表失败")));

        var deleted = await _service.CleanupExpiredRecycleBinAsync();

        deleted.Should().Be(1, "失败条目跳过，其余条目照常清理");
        await _fileRepository.Received(1).DeleteManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.Contains(ok.Id)));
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