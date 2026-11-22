using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 目录快照测试（P0-4 锁定测试）
///
/// 覆盖：硬链接快照创建与内容一致、源文件删除后恢复、WORM 锁定拒绝删除、
/// 保留期清理（锁定期内跳过、锁满后清理）。
/// </summary>
public class SnapshotServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _previousDataPath;
    private bool _disposed;

    public SnapshotServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "nexus-snapshot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        // 快照根目录走 NEXUS_DATA_PATH，测试重定向到临时目录
        _previousDataPath = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH") ?? string.Empty;
        Environment.SetEnvironmentVariable("NEXUS_DATA_PATH", _root);
    }

    [Fact]
    public async Task CreateAsync_ShouldHardLinkAllFiles()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("sub/b.txt", "BBB"));

        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source, RetentionDays = 7 }, "user-1", isAdmin: true);

        snapshot.Status.Should().Be(SnapshotStatuses.Completed);
        snapshot.FileCount.Should().Be(2);
        snapshot.TotalSize.Should().Be(6);
        snapshot.StorageMode.Should().BeOneOf(SnapshotStorageModes.HardLink, SnapshotStorageModes.Copy);

        // 快照内容与源一致
        File.ReadAllText(Path.Combine(snapshot.SnapshotPath, "a.txt")).Should().Be("AAA");
        File.ReadAllText(Path.Combine(snapshot.SnapshotPath, "sub", "b.txt")).Should().Be("BBB");

        // 快照默认未锁定，7 天后到期
        snapshot.IsLocked.Should().BeFalse();
        snapshot.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddDays(7), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task RestoreAsync_AfterSourceFileDeleted_ShouldRestoreContent()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("keep.txt", "原始内容"), ("doomed.txt", "将被删除"));

        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1", isAdmin: true);

        // 模拟误删/勒索：一个文件被删、另一个被「删除后写入新文件」覆盖（改名覆盖模式）
        File.Delete(Path.Combine(source, "doomed.txt"));
        File.Delete(Path.Combine(source, "keep.txt"));
        File.WriteAllText(Path.Combine(source, "keep.txt"), "已被篡改");

        var result = await service.RestoreAsync(snapshot.Id, new RestoreSnapshotRequest(), "user-1", isAdmin: true);

        result.RestoredFiles.Should().Be(2);
        File.ReadAllText(Path.Combine(source, "doomed.txt")).Should().Be("将被删除", "快照必须能恢复被删文件");
        File.ReadAllText(Path.Combine(source, "keep.txt")).Should().Be("原始内容");
    }

    [Fact]
    public async Task RestoreAsync_ToCustomTarget_ShouldNotTouchSource()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("a.txt", "AAA"));
        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1", isAdmin: true);

        var target = Path.Combine(_root, "restore-target");
        var result = await service.RestoreAsync(
            snapshot.Id, new RestoreSnapshotRequest { TargetPath = target }, "user-1", isAdmin: true);

        result.TargetPath.Should().Be(target);
        File.ReadAllText(Path.Combine(target, "a.txt")).Should().Be("AAA");
        File.ReadAllText(Path.Combine(source, "a.txt")).Should().Be("AAA", "源目录内容不受影响");
    }

    [Fact]
    public async Task DeleteAsync_WhileLocked_ShouldBeRefused()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("a.txt", "AAA"));
        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source, LockDays = 30 }, "user-1", isAdmin: true);

        snapshot.IsLocked.Should().BeTrue();
        snapshot.LockedUntil.Should().NotBeNull();

        var act = async () => await service.DeleteAsync(snapshot.Id, "user-1", isAdmin: true);
        await act.Should().ThrowAsync<InvalidOperationException>("WORM 锁定期间禁止删除");

        // 目录仍在
        Directory.Exists(snapshot.SnapshotPath).Should().BeTrue();
    }

    [Fact]
    public async Task LockUnlock_ThenDelete_ShouldSucceed()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("a.txt", "AAA"));
        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1", isAdmin: true);

        var locked = await service.LockAsync(snapshot.Id, lockDays: null, "user-1", isAdmin: true);
        locked.IsLocked.Should().BeTrue();
        locked.LockedUntil.Should().BeNull("null 表示永久锁定");

        var unlocked = await service.UnlockAsync(snapshot.Id, "user-1", isAdmin: true);
        unlocked.IsLocked.Should().BeFalse();

        await service.DeleteAsync(snapshot.Id, "user-1", isAdmin: true);
        Directory.Exists(snapshot.SnapshotPath).Should().BeFalse();
    }

    [Fact]
    public async Task CleanupExpiredAsync_ShouldDeleteExpiredUnlocked_AndSkipActiveLock()
    {
        var repository = new FakeSnapshotRepository();
        var service = CreateService(repository);

        var now = DateTime.UtcNow;
        var expired = NewSnapshot("expired", now.AddDays(-1), isLocked: false, lockedUntil: null);
        var lockedActive = NewSnapshot("locked-active", now.AddDays(-1), isLocked: true, lockedUntil: now.AddDays(10));
        var lockedExpired = NewSnapshot("locked-expired", now.AddDays(-1), isLocked: true, lockedUntil: now.AddDays(-1));
        var fresh = NewSnapshot("fresh", now.AddDays(5), isLocked: false, lockedUntil: null);

        foreach (var s in new[] { expired, lockedActive, lockedExpired, fresh })
        {
            await repository.CreateAsync(s);
        }

        var deleted = await service.CleanupExpiredAsync();

        deleted.Should().Be(2, "过期未锁定 + 锁定期已过的删除");
        (await repository.GetByIdAsync(expired.Id)).Should().BeNull();
        (await repository.GetByIdAsync(lockedExpired.Id)).Should().BeNull("锁定期满后允许清理");
        (await repository.GetByIdAsync(lockedActive.Id)).Should().NotBeNull("锁定期内的快照必须保留");
        (await repository.GetByIdAsync(fresh.Id)).Should().NotBeNull("未过期的快照必须保留");
    }

    [Fact]
    public async Task CreateAsync_WithInvalidInput_ShouldThrow()
    {
        var service = CreateService();

        var emptyPath = async () => await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = "" }, "user-1", isAdmin: true);
        await emptyPath.Should().ThrowAsync<ArgumentException>();

        var missingDir = async () => await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = Path.Combine(_root, "not-exist") }, "user-1", isAdmin: true);
        await missingDir.Should().ThrowAsync<DirectoryNotFoundException>();

        var badRetention = async () => await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = _root, RetentionDays = 0 }, "user-1", isAdmin: true);
        await badRetention.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetFilesAsync_ShouldListRelativePathsWithSizes()
    {
        var service = CreateService();
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("sub/b.txt", "BBBB"));

        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1", isAdmin: true);

        var files = await service.GetFilesAsync(snapshot.Id, "user-1", isAdmin: true);

        files.Should().HaveCount(2);
        files.First(f => f.Path.Replace('\\', '/') == "a.txt").Size.Should().Be(3);
        files.First(f => f.Path.Replace('\\', '/') == "sub/b.txt").Size.Should().Be(4);
    }

    #region 越权与路径约束（安全回归）

    [Fact]
    public async Task CreateAsync_NonAdmin_OutsideStorageRoot_ShouldBeRejected()
    {
        var service = CreateService();
        // _root 是系统临时目录，不在 StorageRoot/users/{userId} 之下
        var source = CreateSourceDirectory(("a.txt", "AAA"));

        var act = async () => await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1");

        await act.Should().ThrowAsync<UnauthorizedAccessException>(
            "非管理员不能对存储根之外的任意目录建快照");
    }

    [Fact]
    public async Task AccessAsync_NonAdmin_OtherOwnersSnapshot_ShouldBeDenied()
    {
        var repository = new FakeSnapshotRepository();
        var service = CreateService(repository);
        var foreign = NewSnapshot("foreign", DateTime.UtcNow.AddDays(5), isLocked: false, lockedUntil: null);
        foreign.CreatedBy = "user-2";
        await repository.CreateAsync(foreign);

        // 详情不可见
        (await service.GetByIdAsync(foreign.Id, "user-1")).Should().BeNull();

        // 删除/解锁被拒
        var delete = async () => await service.DeleteAsync(foreign.Id, "user-1");
        await delete.Should().ThrowAsync<InvalidOperationException>();

        var unlock = async () => await service.UnlockAsync(foreign.Id, "user-1");
        await unlock.Should().ThrowAsync<InvalidOperationException>();

        // 列表按创建者过滤：非管理员看不到他人的快照
        var list = await service.GetListAsync(1, 20, "user-1");
        list.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task RestoreAsync_NonAdmin_TargetOutsideStorageRoot_ShouldBeRejected()
    {
        var service = CreateService();
        // 以管理员身份创建（源在存储根外也允许），快照归属 user-1
        var source = CreateSourceDirectory(("a.txt", "AAA"));
        var snapshot = await service.CreateAsync(
            new CreateSnapshotRequest { SourcePath = source }, "user-1", isAdmin: true);

        // 恢复目标在存储根之外：非管理员必须被拒
        var outside = Path.Combine(_root, "outside");
        var act = async () => await service.RestoreAsync(
            snapshot.Id, new RestoreSnapshotRequest { TargetPath = outside }, "user-1");

        await act.Should().ThrowAsync<UnauthorizedAccessException>(
            "非管理员不能把快照恢复到存储根之外的任意路径");
    }

    #endregion

    #region 测试辅助

    private SnapshotService CreateService(ISnapshotRepository? repository = null) =>
        new(repository ?? new FakeSnapshotRepository(), Substitute.For<ILogger<SnapshotService>>());

    private string CreateSourceDirectory(params (string Name, string Content)[] files)
    {
        var dir = Path.Combine(_root, "src-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);

        foreach (var (name, content) in files)
        {
            var path = Path.Combine(dir, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        return dir;
    }

    private static Snapshot NewSnapshot(string id, DateTime expiresAt, bool isLocked, DateTime? lockedUntil) => new()
    {
        Id = id,
        Name = id,
        SourcePath = $"/fake/{id}",
        SnapshotPath = $"/fake/snapshots/{id}",
        ExpiresAt = expiresAt,
        IsLocked = isLocked,
        LockedUntil = lockedUntil
    };

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            Environment.SetEnvironmentVariable("NEXUS_DATA_PATH", _previousDataPath);
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* 临时目录清理失败不影响测试结果 */ }
        }
        GC.SuppressFinalize(this);
    }

    #endregion
}

/// <summary>
/// 内存版快照仓储（测试用）
/// </summary>
internal class FakeSnapshotRepository : ISnapshotRepository
{
    private readonly List<Snapshot> _snapshots = [];

    public Task<Snapshot> CreateAsync(Snapshot snapshot, CancellationToken ct = default)
    {
        _snapshots.Add(snapshot);
        return Task.FromResult(snapshot);
    }

    public Task<Snapshot?> GetByIdAsync(string id, CancellationToken ct = default) =>
        Task.FromResult(_snapshots.FirstOrDefault(s => s.Id == id));

    public Task<(List<Snapshot> Items, int Total)> GetPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var ordered = _snapshots.OrderByDescending(s => s.CreatedAt).ToList();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult((items, ordered.Count));
    }

    public Task<(List<Snapshot> Items, int Total)> GetPagedByCreatorAsync(
        int page, int pageSize, string createdBy, CancellationToken ct = default)
    {
        var mine = _snapshots
            .Where(s => s.CreatedBy == createdBy)
            .OrderByDescending(s => s.CreatedAt)
            .ToList();
        var items = mine.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult((items, mine.Count));
    }

    public Task<List<Snapshot>> GetBySourcePathAsync(string sourcePath, CancellationToken ct = default) =>
        Task.FromResult(_snapshots.Where(s => s.SourcePath == sourcePath).ToList());

    public Task<List<Snapshot>> GetExpiredAsync(DateTime now, CancellationToken ct = default) =>
        Task.FromResult(_snapshots.Where(s => s.ExpiresAt < now).ToList());

    public Task<Snapshot> UpdateAsync(Snapshot snapshot, CancellationToken ct = default) =>
        Task.FromResult(snapshot);

    public Task DeleteAsync(string id, CancellationToken ct = default)
    {
        _snapshots.RemoveAll(s => s.Id == id);
        return Task.CompletedTask;
    }

    public Task<int> GetCountAsync(CancellationToken ct = default) =>
        Task.FromResult(_snapshots.Count);
}
