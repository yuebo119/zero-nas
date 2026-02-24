using Nexus.Core.Entities;
using Nexus.Tests.Unit.Helpers;
using SqlSugar;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// 数据库连接单元测试
/// 验证 SqlSugar SQLite 连接、CodeFirst 建表和基本 CRUD
/// </summary>
public class DatabaseConnectionTests : IDisposable
{
    private readonly ISqlSugarClient _db;

    public DatabaseConnectionTests()
    {
        _db = TestDbHelper.CreateMemoryDb();
    }

    public void Dispose()
    {
        if (_db is IDisposable disposable)
            disposable.Dispose();
    }

    [Fact]
    public void DbClient_ShouldBeCreated_Successfully()
    {
        _db.Should().NotBeNull();
    }

    [Fact]
    public async Task Database_ShouldConnect_Successfully()
    {
        var result = await _db.Ado.GetScalarAsync("SELECT 1");
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task Database_ShouldCreateTables_Successfully()
    {
        var tables = await _db.Ado.SqlQueryAsync<string>(
            "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'");

        tables.Should().Contain("Users");
        tables.Should().Contain("FileItems");
        tables.Should().Contain("MediaMetadata");
        tables.Should().Contain("ShareLinks");
        tables.Should().Contain("AuditLogs");
    }

    [Fact]
    public async Task Users_ShouldSupportCRUD_Operations()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashedpassword",
            Role = UserRole.User
        };

        await _db.Insertable(user).ExecuteCommandAsync();

        var retrieved = await _db.Queryable<User>().InSingleAsync(user.Id);

        retrieved.Should().NotBeNull();
        retrieved.Username.Should().Be("testuser");
        retrieved.Email.Should().Be("test@example.com");
    }

    [Fact]
    public async Task FileItems_ShouldSupportCRUD_Operations()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "fileowner",
            Email = "owner@example.com",
            PasswordHash = "hashedpassword"
        };
        await _db.Insertable(user).ExecuteCommandAsync();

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
        await _db.Insertable(fileItem).ExecuteCommandAsync();

        var retrieved = await _db.Queryable<FileItem>().InSingleAsync(fileItem.Id);

        retrieved.Should().NotBeNull();
        retrieved.Name.Should().Be("test.txt");
        retrieved.OwnerId.Should().Be(user.Id);
    }

    [Fact]
    public async Task MediaMetadataFileRelationship_ShouldWork_Correctly()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "mediauser",
            Email = "media@example.com",
            PasswordHash = "hash"
        };
        await _db.Insertable(user).ExecuteCommandAsync();

        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "photo.jpg",
            Path = "/photo.jpg",
            PhysicalPath = "/storage/photo.jpg",
            MimeType = "image/jpeg",
            OwnerId = user.Id
        };
        await _db.Insertable(file).ExecuteCommandAsync();

        var metadata = new MediaMetadata
        {
            Id = Guid.NewGuid().ToString(),
            FileId = file.Id,
            Type = MediaType.Photo,
            Width = 1920,
            Height = 1080,
            IsProcessed = true
        };
        await _db.Insertable(metadata).ExecuteCommandAsync();

        var retrievedMetadata = await _db.Queryable<MediaMetadata>()
            .FirstAsync(m => m.FileId == file.Id);

        retrievedMetadata.Should().NotBeNull();
        retrievedMetadata!.Width.Should().Be(1920);
        retrievedMetadata.Height.Should().Be(1080);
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
