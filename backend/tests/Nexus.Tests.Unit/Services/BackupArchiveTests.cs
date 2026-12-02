using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 备份归档测试（P0-3 锁定测试）
///
/// 覆盖：加密往返与防篡改、manifest 增量差异、zip 读写往返、
/// 恢复链规划、以及 BackupService 端到端（增量备份 + 加密 + 链式恢复）。
/// </summary>
public class BackupArchiveTests : IDisposable
{
    private readonly string _root;
    private bool _disposed;

    public BackupArchiveTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "nexus-backup-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    #region 加密

    [Fact]
    public async Task EncryptDecrypt_Roundtrip_ShouldRestoreOriginalBytes()
    {
        var source = Path.Combine(_root, "plain.bin");
        var original = new byte[1024 * 512]; // 512KB，跨多个哈希缓冲块
        RandomNumberGenerator.Fill(original);
        await File.WriteAllBytesAsync(source, original);

        var encrypted = Path.Combine(_root, "plain.bin.enc");
        var decrypted = Path.Combine(_root, "plain.bin.out");

        await BackupArchive.EncryptFileAsync(source, encrypted, "correct horse battery staple");
        await BackupArchive.DecryptFileAsync(encrypted, decrypted, "correct horse battery staple");

        (await File.ReadAllBytesAsync(decrypted)).Should().Equal(original);
    }

    [Fact]
    public async Task Decrypt_WithWrongPassword_ShouldThrowCryptographicException()
    {
        var source = Path.Combine(_root, "secret.txt");
        await File.WriteAllTextAsync(source, "备份内容");
        var encrypted = Path.Combine(_root, "secret.txt.enc");

        await BackupArchive.EncryptFileAsync(source, encrypted, "password-1");

        var act = async () => await BackupArchive.DecryptFileAsync(
            encrypted, Path.Combine(_root, "secret.out"), "password-2");

        await act.Should().ThrowAsync<CryptographicException>();
    }

    [Fact]
    public async Task Decrypt_WithTamperedCiphertext_ShouldThrowCryptographicException()
    {
        var source = Path.Combine(_root, "tamper.txt");
        await File.WriteAllTextAsync(source, "备份内容");
        var encrypted = Path.Combine(_root, "tamper.txt.enc");

        await BackupArchive.EncryptFileAsync(source, encrypted, "password-1");

        // 篡改密文区一个字节（头部之后）
        await using (var stream = File.Open(encrypted, FileMode.Open, FileAccess.ReadWrite))
        {
            stream.Position = 80;
            var original = (byte)stream.ReadByte();
            stream.Position = 80;
            stream.WriteByte((byte)(original ^ 0xFF));
        }

        var act = async () => await BackupArchive.DecryptFileAsync(
            encrypted, Path.Combine(_root, "tamper.out"), "password-1");

        await act.Should().ThrowAsync<CryptographicException>("MAC 校验必须发现篡改");
    }

    #endregion

    #region manifest 差异

    [Fact]
    public void BuildManifest_Full_ShouldIncludeAllFiles()
    {
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("sub/b.txt", "BBB"));

        var manifest = BackupArchive.BuildManifest(source, null, isFull: true);

        manifest.Type.Should().Be(BackupTypes.Full);
        manifest.AllFiles.Should().HaveCount(2);
        manifest.Entries.Should().HaveCount(2, "完整备份全部入包");
        manifest.DeletedPaths.Should().BeEmpty();
    }

    [Fact]
    public void BuildManifest_Incremental_ShouldOnlyIncludeChangedFiles()
    {
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("b.txt", "BBB"), ("sub/c.txt", "CCC"));

        var baseline = BackupArchive.BuildManifest(source, null, isFull: true);

        // 修改一个文件、新增一个文件、删除一个文件
        File.WriteAllText(Path.Combine(source, "a.txt"), "AAA-modified");
        File.WriteAllText(Path.Combine(source, "d.txt"), "DDD");
        File.Delete(Path.Combine(source, "b.txt"));

        var incremental = BackupArchive.BuildManifest(source, baseline, isFull: false);

        incremental.Type.Should().Be(BackupTypes.Incremental);
        incremental.Entries.Select(e => e.Path.Replace('\\', '/'))
            .Should().BeEquivalentTo(new[] { "a.txt", "d.txt" }, "增量只含变更与新增");
        incremental.AllFiles.Should().HaveCount(3, "完整清单反映当前状态");
        incremental.DeletedPaths.Should().BeEquivalentTo(new[] { "b.txt" });
    }

    [Fact]
    public void BuildManifest_Incremental_WithoutChanges_ShouldHaveEmptyEntries()
    {
        var source = CreateSourceDirectory(("a.txt", "AAA"));

        var baseline = BackupArchive.BuildManifest(source, null, isFull: true);
        var incremental = BackupArchive.BuildManifest(source, baseline, isFull: false);

        incremental.Entries.Should().BeEmpty("无变更时增量包为空");
        incremental.AllFiles.Should().HaveCount(1);
    }

    #endregion

    #region 归档往返

    [Fact]
    public async Task WriteAndReadArchive_Unencrypted_ShouldRoundtrip()
    {
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("sub/b.txt", "BBB"));
        var manifest = BackupArchive.BuildManifest(source, null, isFull: true);
        var archivePath = Path.Combine(_root, "backup_test.zip");

        await BackupArchive.WriteArchiveAsync(source, manifest, archivePath, compress: true, password: null);

        File.Exists(archivePath).Should().BeTrue();

        var readBack = await BackupArchive.ReadManifestAsync(archivePath, null);
        readBack.Should().NotBeNull();
        readBack!.AllFiles.Should().HaveCount(2);

        var extractDir = Path.Combine(_root, "extract");
        var extracted = await BackupArchive.ExtractArchiveAsync(archivePath, extractDir, null);

        extracted.Should().Be(2);
        File.ReadAllText(Path.Combine(extractDir, "a.txt")).Should().Be("AAA");
        File.ReadAllText(Path.Combine(extractDir, "sub", "b.txt")).Should().Be("BBB");
    }

    [Fact]
    public async Task WriteAndReadArchive_Encrypted_ShouldRoundtrip_AndRejectWrongPassword()
    {
        var source = CreateSourceDirectory(("a.txt", "AAA"), ("sub/b.txt", "BBB"));
        var manifest = BackupArchive.BuildManifest(source, null, isFull: true);
        var archivePath = Path.Combine(_root, "backup_test.zip.enc");

        await BackupArchive.WriteArchiveAsync(source, manifest, archivePath, compress: true, password: "p@ssw0rd");

        BackupArchive.IsEncryptedFile(archivePath).Should().BeTrue();

        var readBack = await BackupArchive.ReadManifestAsync(archivePath, "p@ssw0rd");
        readBack!.AllFiles.Should().HaveCount(2);

        var act = async () => await BackupArchive.ReadManifestAsync(archivePath, "wrong");
        await act.Should().ThrowAsync<CryptographicException>();

        var extractDir = Path.Combine(_root, "extract-enc");
        var extracted = await BackupArchive.ExtractArchiveAsync(archivePath, extractDir, "p@ssw0rd");
        extracted.Should().Be(2);
        File.ReadAllText(Path.Combine(extractDir, "sub", "b.txt")).Should().Be("BBB");
    }

    [Fact]
    public async Task ReadManifest_WhenFileMissing_ShouldReturnNull()
    {
        var result = await BackupArchive.ReadManifestAsync(Path.Combine(_root, "not-exist.zip"), null);
        result.Should().BeNull();
    }

    #endregion

    #region 恢复链规划

    [Fact]
    public void PlanRestoreChain_ShouldReturnFullPlusIncrementals()
    {
        var histories = new List<BackupHistory>
        {
            NewHistory("v1", 1, BackupTypes.Full),
            NewHistory("v2", 2, BackupTypes.Incremental),
            NewHistory("v3", 3, BackupTypes.Incremental),
        };

        var chain = BackupArchive.PlanRestoreChain(histories, "v3");

        chain.Select(h => h.Id).Should().Equal("v1", "v2", "v3");
    }

    [Fact]
    public void PlanRestoreChain_ShouldStopAtRequestedVersion()
    {
        var histories = new List<BackupHistory>
        {
            NewHistory("v1", 1, BackupTypes.Full),
            NewHistory("v2", 2, BackupTypes.Incremental),
            NewHistory("v3", 3, BackupTypes.Incremental),
        };

        var chain = BackupArchive.PlanRestoreChain(histories, "v2");

        chain.Select(h => h.Id).Should().Equal("v1", "v2");
    }

    [Fact]
    public void PlanRestoreChain_ShouldSkipIncompleteVersions()
    {
        var histories = new List<BackupHistory>
        {
            NewHistory("v1", 1, BackupTypes.Full),
            NewHistory("v1-failed", 2, BackupTypes.Full, BackupStatuses.Failed),
            NewHistory("v3", 3, BackupTypes.Incremental),
        };

        var chain = BackupArchive.PlanRestoreChain(histories, "v3");

        chain.Select(h => h.Id).Should().Equal("v1", "v3");
    }

    [Fact]
    public void PlanRestoreChain_WithoutFullBackup_ShouldThrow()
    {
        var histories = new List<BackupHistory>
        {
            NewHistory("v1", 1, BackupTypes.Incremental),
            NewHistory("v2", 2, BackupTypes.Incremental),
        };

        var act = () => BackupArchive.PlanRestoreChain(histories, "v2");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void PlanRestoreChain_WithUnknownVersion_ShouldReturnEmpty()
    {
        var histories = new List<BackupHistory> { NewHistory("v1", 1, BackupTypes.Full) };

        BackupArchive.PlanRestoreChain(histories, "not-exist").Should().BeEmpty();
    }

    #endregion

    #region BackupService 端到端

    [Fact]
    public async Task BackupService_IncrementalEncryptedBackup_AndChainRestore_ShouldWorkEndToEnd()
    {
        var repository = new FakeBackupRepository();
        var service = new BackupService(repository, Substitute.For<IExecutionLogService>(), Substitute.For<ILogger<BackupService>>());

        var sourceDir = Path.Combine(_root, "src");
        Directory.CreateDirectory(Path.Combine(sourceDir, "sub"));
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "keep.txt"), "原始内容");
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "sub", "deep.txt"), "深层文件");
        var destDir = Path.Combine(_root, "dest");

        var plan = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = "端到端计划",
            SourcePath = sourceDir,
            DestinationPath = destDir,
            Type = BackupType.Incremental,
            CompressionEnabled = true,
            EncryptionPassword = "e2e-password"
        }, "user-1");

        plan.HasEncryptionPassword.Should().BeTrue("口令已设置标志必须暴露，口令本身不外泄");
        plan.CompressionEnabled.Should().BeTrue();

        // 第一次备份（无基线，退化为完整）
        var run1 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run1.Id);

        // 修改源：改一个文件、加一个文件
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "keep.txt"), "修改后内容");
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "new.txt"), "新文件");

        var run2 = await service.RunBackupAsync(plan.Id);
        var history2 = await WaitForCompletionAsync(service, run2.Id);

        history2.Status.Should().Be(BackupStatus.Completed);
        history2.FileCount.Should().Be(2, "增量只含变更与新增文件");

        var versions = await service.GetVersionsAsync(plan.Id);
        versions.Should().HaveCount(2);
        versions.First(v => v.Id == run2.Id).ChangesSummary.AddedFiles.Should().Be(1);
        versions.First(v => v.Id == run2.Id).ChangesSummary.ModifiedFiles.Should().Be(1);

        // 恢复到新目录（链式：完整 + 增量）
        var restore = await service.RestoreAsync(new RestoreRequest
        {
            BackupId = run2.Id,
            TargetPath = Path.Combine(_root, "restored"),
            OverwriteExisting = true
        });
        await WaitForRestoreAsync(service, restore.TaskId);

        var restoredDir = Path.Combine(_root, "restored");
        File.ReadAllText(Path.Combine(restoredDir, "keep.txt")).Should().Be("修改后内容");
        File.ReadAllText(Path.Combine(restoredDir, "sub", "deep.txt")).Should().Be("深层文件");
        File.ReadAllText(Path.Combine(restoredDir, "new.txt")).Should().Be("新文件");

        // 恢复到第一版（只含完整备份）
        var restoreV1 = await service.RestoreAsync(new RestoreRequest
        {
            BackupId = run1.Id,
            TargetPath = Path.Combine(_root, "restored-v1"),
            OverwriteExisting = true
        });
        await WaitForRestoreAsync(service, restoreV1.TaskId);

        File.ReadAllText(Path.Combine(_root, "restored-v1", "keep.txt")).Should().Be("原始内容");
        File.Exists(Path.Combine(_root, "restored-v1", "new.txt")).Should().BeFalse();
    }

    [Fact]
    public async Task BackupService_DeletedFiles_ShouldBeAppliedOnRestore()
    {
        var repository = new FakeBackupRepository();
        var service = new BackupService(repository, Substitute.For<IExecutionLogService>(), Substitute.For<ILogger<BackupService>>());

        var sourceDir = Path.Combine(_root, "src-del");
        Directory.CreateDirectory(sourceDir);
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "stay.txt"), "保留");
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "go.txt"), "将被删除");
        var destDir = Path.Combine(_root, "dest-del");

        var plan = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = "删除测试",
            SourcePath = sourceDir,
            DestinationPath = destDir,
            Type = BackupType.Incremental
        }, "user-1");

        var run1 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run1.Id);

        File.Delete(Path.Combine(sourceDir, "go.txt"));

        var run2 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run2.Id);

        var restore = await service.RestoreAsync(new RestoreRequest
        {
            BackupId = run2.Id,
            TargetPath = Path.Combine(_root, "restored-del"),
            OverwriteExisting = true
        });
        await WaitForRestoreAsync(service, restore.TaskId);

        File.Exists(Path.Combine(_root, "restored-del", "stay.txt")).Should().BeTrue();
        File.Exists(Path.Combine(_root, "restored-del", "go.txt")).Should().BeFalse("删除列表必须在恢复时生效");
    }

    [Fact]
    public async Task BackupService_VersionFileTree_ShouldReflectFullFileList()
    {
        var repository = new FakeBackupRepository();
        var service = new BackupService(repository, Substitute.For<IExecutionLogService>(), Substitute.For<ILogger<BackupService>>());

        var sourceDir = Path.Combine(_root, "src-tree");
        Directory.CreateDirectory(Path.Combine(sourceDir, "sub"));
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "A");
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "sub", "b.txt"), "B");
        var destDir = Path.Combine(_root, "dest-tree");

        var plan = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = "树测试",
            SourcePath = sourceDir,
            DestinationPath = destDir,
            Type = BackupType.Incremental
        }, "user-1");

        var run1 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run1.Id);

        // 增量只改一个文件，文件树仍应反映完整状态
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "A2");
        var run2 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run2.Id);

        var tree = await service.GetVersionFilesAsync(run2.Id);

        tree.Type.Should().Be("directory");
        tree.Children!.Select(c => c.Name).Should().BeEquivalentTo(new[] { "a.txt", "sub" });
        var sub = tree.Children!.First(c => c.Name == "sub");
        sub.Children!.Select(c => c.Name).Should().BeEquivalentTo(new[] { "b.txt" });
    }

    #endregion

    [Fact]
    public async Task 恢复链_文件删除后重建不应被旧删除列表移除()
    {
        var repository = new FakeBackupRepository();
        var service = new BackupService(repository, Substitute.For<IExecutionLogService>(), Substitute.For<ILogger<BackupService>>());
        var source = Path.Combine(_root, "recreate-src");
        Directory.CreateDirectory(source);
        var file = Path.Combine(source, "x.txt");
        await File.WriteAllTextAsync(file, "v1");
        var plan = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = "重建",
            SourcePath = source,
            DestinationPath = Path.Combine(_root, "recreate-dest"),
            Type = BackupType.Incremental
        }, "user-1");

        var run1 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run1.Id);
        File.Delete(file);
        var run2 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run2.Id);
        await File.WriteAllTextAsync(file, "v3");
        var run3 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run3.Id);

        var restore = await service.RestoreAsync(new RestoreRequest
        {
            BackupId = run3.Id,
            TargetPath = Path.Combine(_root, "recreate-out"),
            OverwriteExisting = true
        });
        await WaitForRestoreAsync(service, restore.TaskId);

        File.ReadAllText(Path.Combine(_root, "recreate-out", "x.txt")).Should().Be("v3");
    }

    [Fact]
    public async Task BackupService_MaxVersions不应删除恢复链所需完整基线()
    {
        var repository = new FakeBackupRepository();
        var service = new BackupService(repository, Substitute.For<IExecutionLogService>(), Substitute.For<ILogger<BackupService>>());
        var sourceDir = Path.Combine(_root, "retention-src");
        Directory.CreateDirectory(sourceDir);
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "v1");
        var plan = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = "保留链",
            SourcePath = sourceDir,
            DestinationPath = Path.Combine(_root, "retention-dest"),
            Type = BackupType.Incremental,
            MaxVersions = 1
        }, "user-1");

        var run1 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run1.Id);
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "v2");
        var run2 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run2.Id);
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "v3");
        var run3 = await service.RunBackupAsync(plan.Id);
        await WaitForCompletionAsync(service, run3.Id);

        var histories = await repository.GetHistoryByPlanAsync(plan.Id);
        histories.Should().Contain(h => h.Id == run1.Id, "最新完整基线必须保留");
        var restore = await service.RestoreAsync(new RestoreRequest
        {
            BackupId = run3.Id,
            TargetPath = Path.Combine(_root, "retention-restored"),
            OverwriteExisting = true
        });
        await WaitForRestoreAsync(service, restore.TaskId);
        File.ReadAllText(Path.Combine(_root, "retention-restored", "a.txt")).Should().Be("v3");
    }

    [Fact]
    public async Task ExtractArchive_内容被篡改时应拒绝且不发布目标文件()
    {
        var sourceDir = Path.Combine(_root, "tamper-src");
        Directory.CreateDirectory(sourceDir);
        await File.WriteAllTextAsync(Path.Combine(sourceDir, "a.txt"), "original");
        var manifest = BackupArchive.BuildManifest(sourceDir, null, true);
        var archivePath = Path.Combine(_root, "tamper.zip");
        await BackupArchive.WriteArchiveAsync(sourceDir, manifest, archivePath, false, null);
        using (var archive = System.IO.Compression.ZipFile.Open(archivePath, System.IO.Compression.ZipArchiveMode.Update))
        {
            var entry = archive.GetEntry("a.txt")!;
            using var writer = new StreamWriter(entry.Open());
            writer.Write("tampered");
        }
        var target = Path.Combine(_root, "tamper-out");

        var act = async () => await BackupArchive.ExtractArchiveAsync(archivePath, target, null);

        await act.Should().ThrowAsync<InvalidDataException>().WithMessage("*哈希*");
        File.Exists(Path.Combine(target, "a.txt")).Should().BeFalse();
    }

    #region 测试辅助

    private static BackupHistory NewHistory(string id, int versionNumber, string type, string status = BackupStatuses.Completed)
        => new()
        {
            Id = id,
            PlanId = "plan-1",
            VersionNumber = versionNumber,
            Type = type,
            Status = status,
            BackupPath = $"/fake/{id}.zip"
        };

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

    private static async Task<BackupHistoryDto> WaitForCompletionAsync(BackupService service, string historyId)
    {
        var timeout = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < timeout)
        {
            var history = await service.GetHistoryByIdAsync(historyId);
            if (history is { Status: BackupStatus.Completed })
            {
                return history;
            }
            if (history is { Status: BackupStatus.Failed })
            {
                throw new InvalidOperationException($"备份执行失败: {history.ErrorMessage}");
            }
            await Task.Delay(50);
        }

        throw new TimeoutException("备份未在 30 秒内完成");
    }

    private static async Task WaitForRestoreAsync(BackupService service, string taskId)
    {
        var timeout = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < timeout)
        {
            var progress = await service.GetRestoreProgressAsync(taskId);
            if (progress is { Status: RestoreStatus.Completed or RestoreStatus.Failed or RestoreStatus.Cancelled })
            {
                progress.Status.Should().Be(RestoreStatus.Completed, $"恢复失败: {progress.ErrorMessage}");
                return;
            }
            await Task.Delay(50);
        }

        throw new TimeoutException("恢复未在 30 秒内完成");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* 临时目录清理失败不影响测试结果 */ }
        }
        GC.SuppressFinalize(this);
    }

    #endregion
}

/// <summary>
/// 内存版备份仓储（端到端测试用）
/// </summary>
internal class FakeBackupRepository : IBackupRepository
{
    private readonly List<BackupPlan> _plans = [];
    private readonly List<BackupHistory> _histories = [];
    private readonly Lock _lock = new();

    public Task<List<BackupPlan>> GetPlansAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_plans.ToList());
    }

    public Task<(List<BackupPlan> Items, int Total)> GetPlansPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var items = _plans.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult((items, _plans.Count));
        }
    }

    public Task<BackupPlan?> GetPlanByIdAsync(string id, CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_plans.FirstOrDefault(p => p.Id == id));
    }

    public Task<BackupPlan> CreatePlanAsync(BackupPlan plan, CancellationToken ct = default)
    {
        lock (_lock) _plans.Add(plan);
        return Task.FromResult(plan);
    }

    public Task<BackupPlan> UpdatePlanAsync(BackupPlan plan, CancellationToken ct = default) => Task.FromResult(plan);

    public Task DeletePlanAsync(string id, CancellationToken ct = default)
    {
        lock (_lock) _plans.RemoveAll(p => p.Id == id);
        return Task.CompletedTask;
    }

    public Task<List<BackupPlan>> GetEnabledPlansAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_plans.Where(p => p.IsEnabled).ToList());
    }

    public Task<List<BackupPlan>> GetDuePlansAsync(DateTime now, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_plans
                .Where(p => p.IsEnabled && p.NextRunTime.HasValue && p.NextRunTime.Value <= now)
                .ToList());
        }
    }

    public Task<(List<BackupHistory> Items, int Total)> GetHistoryAsync(
        string? planId = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var query = planId == null ? _histories.AsEnumerable() : _histories.Where(h => h.PlanId == planId);
            var ordered = query.OrderByDescending(h => h.VersionNumber).ToList();
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult((items, ordered.Count));
        }
    }

    public Task<BackupHistory?> GetHistoryByIdAsync(string id, CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.FirstOrDefault(h => h.Id == id));
    }

    public Task<BackupHistory> CreateHistoryAsync(BackupHistory history, CancellationToken ct = default)
    {
        lock (_lock) _histories.Add(history);
        return Task.FromResult(history);
    }

    public Task<BackupHistory> UpdateHistoryAsync(BackupHistory history, CancellationToken ct = default)
        => Task.FromResult(history);

    public Task DeleteHistoryAsync(string id, CancellationToken ct = default)
    {
        lock (_lock) _histories.RemoveAll(h => h.Id == id);
        return Task.CompletedTask;
    }

    public Task<int> GetHistoryCountAsync(string planId, CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.Count(h => h.PlanId == planId));
    }

    public Task<List<BackupHistory>> GetHistoryByPlanAsync(string planId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_histories
                .Where(h => h.PlanId == planId)
                .OrderBy(h => h.VersionNumber)
                .ToList());
        }
    }

    public Task<BackupHistory?> GetLatestHistoryAsync(string planId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_histories
                .Where(h => h.PlanId == planId)
                .OrderByDescending(h => h.VersionNumber)
                .FirstOrDefault());
        }
    }

    public Task<List<BackupHistory>> GetOldHistoriesAsync(string planId, int keepCount, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ordered = _histories
                .Where(h => h.PlanId == planId)
                .OrderByDescending(h => h.VersionNumber)
                .ToList();
            return Task.FromResult(ordered.Skip(keepCount).ToList());
        }
    }

    public Task<int> GetTotalPlansCountAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_plans.Count);
    }

    public Task<int> GetActivePlansCountAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_plans.Count(p => p.IsEnabled));
    }

    public Task<int> GetTotalBackupsCountAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.Count);
    }

    public Task<long> GetTotalBackupSizeAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.Sum(h => h.TotalSize));
    }

    public Task<int> GetSuccessfulBackupsCountAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.Count(h => h.Status == BackupStatuses.Completed));
    }

    public Task<int> GetFailedBackupsCountAsync(CancellationToken ct = default)
    {
        lock (_lock) return Task.FromResult(_histories.Count(h => h.Status == BackupStatuses.Failed));
    }
}
