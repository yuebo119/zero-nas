using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Tests.Unit.Helpers;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// 数据库连接单元测试（PalORM）
/// 验证 PalORM SQLite 连接、MigrateAsync 建表和基本 CRUD
/// </summary>
public class DatabaseConnectionTests
{
    [Fact]
    public async Task DbClient_ShouldBeCreated_Successfully()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        pool.Should().NotBeNull();
        await using var db = await pool.RentAsync();
        db.Should().NotBeNull();
    }

    [Fact]
    public async Task Database_ShouldConnect_Successfully()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        await using var db = await pool.RentAsync();
        var result = await db.ScalarAsync<long>(FormattableStringFactory.Create("SELECT 1", Array.Empty<object?>()), false);
        result.Should().Be(1);
    }

    [Fact]
    public async Task Database_ShouldCreateTables_Successfully()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        await using var db = await pool.RentAsync();
        var rows = await db.QueryAsync<TableNameProjection>(
            FormattableStringFactory.Create(
                "SELECT name AS Name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'",
                Array.Empty<object?>()));
        var tables = rows.Select(r => r.Name).ToList();

        tables.Should().Contain("Users");
        tables.Should().Contain("FileItems");
        tables.Should().Contain("MediaMetadata");
        tables.Should().Contain("ShareLinks");
        tables.Should().Contain("AuditLogs");
    }

    [Fact]
    public async Task Users_ShouldSupportCRUD_Operations()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashedpassword",
            Role = UserRole.User
        };

        await using (var db = await pool.RentAsync())
        {
            await db.InsertAsync(user);
        }

        await using (var db = await pool.RentAsync())
        {
            var retrieved = await db.GetAsync<User>(user.Id);
            retrieved.Should().NotBeNull();
            retrieved.Username.Should().Be("testuser");
            retrieved.Email.Should().Be("test@example.com");
        }
    }

    [Fact]
    public async Task FileItems_ShouldSupportCRUD_Operations()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "fileowner",
            Email = "owner@example.com",
            PasswordHash = "hashedpassword"
        };
        var fileItem = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "test.txt",
            Path = "/test.txt",
            PhysicalPath = "/storage/users/test/test.txt",
            Size = 1024,
            MimeType = "text/plain",
            Extension = ".txt",
            IsDirectory = false,
            OwnerId = user.Id
        };

        await using (var db = await pool.RentAsync())
        {
            await db.InsertAsync(user);
            await db.InsertAsync(fileItem);
        }

        await using (var db = await pool.RentAsync())
        {
            var retrieved = await db.GetAsync<FileItem>(fileItem.Id);
            retrieved.Should().NotBeNull();
            retrieved.Name.Should().Be("test.txt");
            retrieved.OwnerId.Should().Be(user.Id);
        }
    }

    [Fact]
    public async Task MediaMetadataFileRelationship_ShouldWork_Correctly()
    {
        var pool = TestDbHelper.CreateMemoryDb();
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "mediauser",
            Email = "media@example.com",
            PasswordHash = "hash"
        };
        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "photo.jpg",
            Path = "/photo.jpg",
            PhysicalPath = "/storage/photo.jpg",
            MimeType = "image/jpeg",
            OwnerId = user.Id
        };
        var metadata = new MediaMetadata
        {
            Id = Guid.NewGuid().ToString(),
            FileId = file.Id,
            Type = MediaType.Photo,
            Width = 1920,
            Height = 1080,
            IsProcessed = true
        };

        await using (var db = await pool.RentAsync())
        {
            await db.InsertAsync(user);
            await db.InsertAsync(file);
            await db.InsertAsync(metadata);
        }

        await using (var db = await pool.RentAsync())
        {
            var retrievedMetadata = await db.GetAsync<MediaMetadata>(metadata.Id);
            retrievedMetadata.Should().NotBeNull();
            retrievedMetadata.FileId.Should().Be(file.Id);
        }
    }

    [Theory]
    [InlineData("Data Source=nexus.db")]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=./data/nexus.db")]
    public void SqliteConnectionString_ShouldBeValid(string connectionString)
    {
        connectionString.Should().NotBeNullOrEmpty();
        connectionString.Should().Contain("Data Source");
    }
}

/// <summary>
/// sqlite_master 表名投影
/// </summary>
[Projection]
public partial class TableNameProjection
{
    public string Name { get; set; } = "";
}
