using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 备份路径策略：源/目标/恢复目标/归档文件必须落在受管存储根或备份目录内，
/// 目标不能位于源目录内部（否则备份会把自己包进去）。
/// </summary>
public class BackupPathPolicyTests
{
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "backup-policy-storage");
    private readonly string _backupDir = Path.Combine(Path.GetTempPath(), "backup-policy-backups");

    private BackupPathPolicy CreatePolicy()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.GetRootDirectoryAsync().Returns(new RootDirectoryResponse(_storageRoot, true));
        settings.GetDirectorySettingsAsync().Returns(new DirectorySettingsResponse(
            StorageRoot: _storageRoot,
            DownloadDirectory: null,
            BackupDirectory: _backupDir,
            AiModelsDirectory: null));
        return new BackupPathPolicy(settings, NullLogger<BackupPathPolicy>.Instance);
    }

    [Fact]
    public async Task SourceUnderStorage_DestinationUnderBackup_ShouldPass()
    {
        var policy = CreatePolicy();

        var act = async () => await policy.EnsureBackupLayoutAsync(
            Path.Combine(_storageRoot, "users", "u1", "photos"),
            Path.Combine(_backupDir, "plans", "p1"));

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task SourceOutsideAllowedRoots_ShouldBeRejected()
    {
        var policy = CreatePolicy();

        var act = async () => await policy.EnsureBackupLayoutAsync(
            Path.Combine(Path.GetTempPath(), "elsewhere", "secrets"),
            Path.Combine(_backupDir, "plans", "p1"));

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*存储根*");
    }

    [Fact]
    public async Task DestinationInsideSource_ShouldBeRejected()
    {
        var policy = CreatePolicy();
        var source = Path.Combine(_storageRoot, "users", "u1");

        var act = async () => await policy.EnsureBackupLayoutAsync(
            source,
            Path.Combine(source, "backup-out"));

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*递归*");
    }

    [Fact]
    public async Task RestoreTargetOutside_ShouldBeRejected()
    {
        var policy = CreatePolicy();

        var act = async () => await policy.EnsureAllowedAsync(
            Path.Combine(Path.GetTempPath(), "outside-target"), "恢复目标");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ArchiveUnderBackupDirectory_ShouldPass()
    {
        var policy = CreatePolicy();

        var act = async () => await policy.EnsureAllowedAsync(
            Path.Combine(_backupDir, "plans", "p1", "archive.zip"), "备份归档");

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task BackupDirectoryUnset_ShouldFallbackToStorageRoot()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.GetRootDirectoryAsync().Returns(new RootDirectoryResponse(_storageRoot, true));
        settings.GetDirectorySettingsAsync().Returns(new DirectorySettingsResponse(
            StorageRoot: null, DownloadDirectory: null, BackupDirectory: null, AiModelsDirectory: null));
        var policy = new BackupPathPolicy(settings, NullLogger<BackupPathPolicy>.Instance);

        var act = async () => await policy.EnsureAllowedAsync(
            Path.Combine(_storageRoot, "backups", "a.zip"), "备份归档");

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task WithOwnerScope_OtherUsersSubtree_ShouldBeRejected()
    {
        // 委托角色（ownerId 非空）不能借备份读他人目录
        var policy = CreatePolicy();
        var otherUserDir = Path.Combine(_storageRoot, "users", "user-2", "photos");

        var act = async () => await policy.EnsureAllowedAsync(otherUserDir, "备份源目录", "user-1");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task WithOwnerScope_OwnSubtreeAllowed_SharedBackupDirRejected()
    {
        var policy = CreatePolicy();

        var ownDir = Path.Combine(_storageRoot, "users", "user-1", "photos");
        var ownAct = async () => await policy.EnsureBackupLayoutAsync(
            ownDir, Path.Combine(_storageRoot, "users", "user-1", "backups"), "user-1");
        await ownAct.Should().NotThrowAsync();

        // 共享备份目录不在委托角色的允许根内（避免写到他人可读的共享位置）
        var sharedAct = async () => await policy.EnsureAllowedAsync(
            Path.Combine(_backupDir, "plans", "p1"), "备份目标目录", "user-1");
        await sharedAct.Should().ThrowAsync<InvalidOperationException>();
    }
}