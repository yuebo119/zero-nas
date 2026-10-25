using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using Nexus.Tests.Integration.Repositories;
using PalORM;

namespace Nexus.Tests.Integration.Migration;

/// <summary>
/// 存储布局迁移与唯一索引的集成验证。
/// 覆盖：旧布局文件搬入 users/{ownerId}、重复运行幂等、唯一索引拒绝同名活跃记录。
/// </summary>
public class StorageLayoutMigratorTests : RepositoryTestBase
{
    private readonly string _rootDir;
    private readonly string _dataDir;
    private readonly string? _previousDataPath;

    public StorageLayoutMigratorTests()
    {
        _rootDir = Path.Combine(Path.GetTempPath(), "nexus-migrate-root-" + Guid.NewGuid().ToString("N")[..8]);
        _dataDir = Path.Combine(Path.GetTempPath(), "nexus-migrate-data-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_rootDir);
        Directory.CreateDirectory(_dataDir);

        _previousDataPath = Environment.GetEnvironmentVariable("NEXUS_DATA_PATH");
        Environment.SetEnvironmentVariable("NEXUS_DATA_PATH", _dataDir);
    }

    private StorageLayoutMigrator CreateMigrator()
    {
        var settings = new Mock<ISettingsService>();
        settings.Setup(s => s.GetRootDirectoryAsync())
            .ReturnsAsync(new RootDirectoryResponse(_rootDir, true));
        return new StorageLayoutMigrator(PalormPool, settings.Object, CreateLogger<StorageLayoutMigrator>());
    }

    private async Task<FileItem> InsertLegacyFileAsync(string ownerId, string name, string content)
    {
        var legacyDir = Path.Combine(_rootDir, "docs");
        Directory.CreateDirectory(legacyDir);
        var legacyPath = Path.Combine(legacyDir, name);
        await File.WriteAllTextAsync(legacyPath, content);

        var item = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            Path = $"docs/{name}",
            PhysicalPath = legacyPath,
            Size = content.Length,
            IsDirectory = false,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(item);
        return item;
    }

    private async Task<FileItem?> ReloadAsync(string id)
    {
        await using var db = await PalormPool.RentAsync();
        var rows = await db.From<FileItem>().Where($"Id = {id}").ToListAsync();
        return rows.FirstOrDefault();
    }

    [Fact]
    public async Task Migrate_ShouldMoveLegacyFileIntoUserRoot_AndUpdateDatabase()
    {
        var user = await CreateTestUserAsync();
        var item = await InsertLegacyFileAsync(user.Id, "a.txt", "hello");

        var migrated = await CreateMigrator().MigrateAsync();

        migrated.Should().Be(1);

        var expected = Path.Combine(_rootDir, "users", user.Id, "docs", "a.txt");
        File.Exists(expected).Should().BeTrue("文件应被搬入用户物理根");
        File.Exists(item.PhysicalPath!).Should().BeFalse("旧路径上的文件应已移走");

        var reloaded = await ReloadAsync(item.Id);
        reloaded!.PhysicalPath.Should().Be(expected);
    }

    [Fact]
    public async Task Migrate_SecondRun_ShouldBeNoOp()
    {
        var user = await CreateTestUserAsync();
        await InsertLegacyFileAsync(user.Id, "b.txt", "data");

        var first = await CreateMigrator().MigrateAsync();
        var second = await CreateMigrator().MigrateAsync();

        first.Should().Be(1);
        second.Should().Be(0, "标记文件存在时迁移应直接跳过");
    }

    [Fact]
    public async Task Migrate_WithPathAlreadyInUserRoot_ShouldNotMove()
    {
        var user = await CreateTestUserAsync();
        var userRoot = PathHelper.ResolveUserRoot(_rootDir, user.Id);
        var target = Path.Combine(userRoot, "docs", "c.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, "already");

        var item = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "c.txt",
            Path = "docs/c.txt",
            PhysicalPath = target,
            Size = 7,
            IsDirectory = false,
            OwnerId = user.Id,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await using (var db = await PalormPool.RentAsync())
        {
            await db.InsertAsync(item);
        }

        var migrated = await CreateMigrator().MigrateAsync();

        migrated.Should().Be(0);
        File.Exists(target).Should().BeTrue();
    }

    [Fact]
    public async Task ActiveNameUniqueIndex_ShouldRejectDuplicateActiveRecord()
    {
        var user = await CreateTestUserAsync();

        await using var db = await PalormPool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "CREATE UNIQUE INDEX IF NOT EXISTS UX_FileItems_ActiveName "
            + "ON FileItems(OwnerId, COALESCE(ParentId, ''), Name) WHERE IsDeleted = 0"));

        var first = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "same.txt",
            Path = "same.txt",
            PhysicalPath = "/storage/same.txt",
            IsDirectory = false,
            OwnerId = user.Id,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await db.InsertAsync(first);

        var duplicate = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "same.txt",
            Path = "same.txt",
            PhysicalPath = "/storage/same.txt",
            IsDirectory = false,
            OwnerId = user.Id,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var act = async () => await db.InsertAsync(duplicate);

        await act.Should().ThrowAsync<Exception>()
            .WithMessage("*UNIQUE*", "唯一索引应拒绝同一父目录下的同名活跃记录");
    }

    public override void Dispose()
    {
        Environment.SetEnvironmentVariable("NEXUS_DATA_PATH", _previousDataPath);
        try { Directory.Delete(_rootDir, recursive: true); } catch (IOException) { }
        try { Directory.Delete(_dataDir, recursive: true); } catch (IOException) { }
        base.Dispose();
    }
}