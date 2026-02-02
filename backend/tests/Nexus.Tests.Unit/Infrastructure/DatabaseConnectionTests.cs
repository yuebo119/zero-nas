using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// 数据库连接单元测试
/// 验证 SQLite 连接字符串配置、DbContext 创建和数据库连接
/// </summary>
public class DatabaseConnectionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _dbContext;

    public DatabaseConnectionTests()
    {
        // 使用内存 SQLite 数据库进行测试
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AppDbContext(options);
        _dbContext.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// 测试：验证 DbContext 可以正常创建
    /// </summary>
    [Fact]
    public void DbContext_ShouldBeCreated_Successfully()
    {
        // Assert
        _dbContext.Should().NotBeNull();
        _dbContext.Database.Should().NotBeNull();
    }

    /// <summary>
    /// 测试：验证数据库可以正常连接
    /// </summary>
    [Fact]
    public async Task Database_ShouldConnect_Successfully()
    {
        // Act
        var canConnect = await _dbContext.Database.CanConnectAsync();

        // Assert
        canConnect.Should().BeTrue();
    }

    /// <summary>
    /// 测试：验证所有 DbSet 都已正确配置
    /// </summary>
    [Fact]
    public void DbContext_ShouldHaveAllDbSets_Configured()
    {
        // Assert
        _dbContext.Users.Should().NotBeNull();
        _dbContext.FileItems.Should().NotBeNull();
        _dbContext.MediaMetadata.Should().NotBeNull();
        _dbContext.ShareLinks.Should().NotBeNull();
        _dbContext.AuditLogs.Should().NotBeNull();
    }

    /// <summary>
    /// 测试：验证数据库表已正确创建
    /// </summary>
    [Fact]
    public async Task Database_ShouldCreateTables_Successfully()
    {
        // Act - 查询表是否存在
        var tables = await _dbContext.Database
            .SqlQueryRaw<string>("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")
            .ToListAsync();

        // Assert
        tables.Should().Contain("Users");
        tables.Should().Contain("FileItems");
        tables.Should().Contain("MediaMetadata");
        tables.Should().Contain("ShareLinks");
        tables.Should().Contain("AuditLogs");
    }

    /// <summary>
    /// 测试：验证可以插入和查询 User 实体
    /// </summary>
    [Fact]
    public async Task Users_ShouldSupportCRUD_Operations()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashedpassword",
            Role = UserRole.User
        };

        // Act - Create
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        // Act - Read
        var retrievedUser = await _dbContext.Users.FindAsync(user.Id);

        // Assert
        retrievedUser.Should().NotBeNull();
        retrievedUser!.Username.Should().Be("testuser");
        retrievedUser.Email.Should().Be("test@example.com");
    }

    /// <summary>
    /// 测试：验证可以插入和查询 FileItem 实体
    /// </summary>
    [Fact]
    public async Task FileItems_ShouldSupportCRUD_Operations()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "fileowner",
            Email = "owner@example.com",
            PasswordHash = "hashedpassword"
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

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

        // Act - Create
        _dbContext.FileItems.Add(fileItem);
        await _dbContext.SaveChangesAsync();

        // Act - Read
        var retrievedFile = await _dbContext.FileItems.FindAsync(fileItem.Id);

        // Assert
        retrievedFile.Should().NotBeNull();
        retrievedFile!.Name.Should().Be("test.txt");
        retrievedFile.OwnerId.Should().Be(user.Id);
    }

    /// <summary>
    /// 测试：验证 User 和 FileItem 的关系配置正确
    /// </summary>
    [Fact]
    public async Task UserFileRelationship_ShouldWork_Correctly()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "relationuser",
            Email = "relation@example.com",
            PasswordHash = "hashedpassword"
        };
        _dbContext.Users.Add(user);

        var file1 = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "file1.txt",
            Path = "/file1.txt",
            PhysicalPath = "/storage/file1.txt",
            OwnerId = user.Id
        };
        var file2 = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "file2.txt",
            Path = "/file2.txt",
            PhysicalPath = "/storage/file2.txt",
            OwnerId = user.Id
        };

        _dbContext.FileItems.AddRange(file1, file2);
        await _dbContext.SaveChangesAsync();

        // Act - 通过导航属性查询
        var userWithFiles = await _dbContext.Users
            .Include(u => u.Files)
            .FirstOrDefaultAsync(u => u.Id == user.Id);

        // Assert
        userWithFiles.Should().NotBeNull();
        userWithFiles!.Files.Should().HaveCount(2);
    }

    /// <summary>
    /// 测试：验证 Username 唯一约束
    /// </summary>
    [Fact]
    public async Task Users_ShouldEnforceUniqueUsername_Constraint()
    {
        // Arrange
        var user1 = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "uniqueuser",
            Email = "user1@example.com",
            PasswordHash = "hash1"
        };
        var user2 = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "uniqueuser", // 重复的用户名
            Email = "user2@example.com",
            PasswordHash = "hash2"
        };

        _dbContext.Users.Add(user1);
        await _dbContext.SaveChangesAsync();

        _dbContext.Users.Add(user2);

        // Act & Assert
        var act = async () => await _dbContext.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// 测试：验证 Email 唯一约束
    /// </summary>
    [Fact]
    public async Task Users_ShouldEnforceUniqueEmail_Constraint()
    {
        // Arrange
        var user1 = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "user1",
            Email = "same@example.com",
            PasswordHash = "hash1"
        };
        var user2 = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "user2",
            Email = "same@example.com", // 重复的邮箱
            PasswordHash = "hash2"
        };

        _dbContext.Users.Add(user1);
        await _dbContext.SaveChangesAsync();

        _dbContext.Users.Add(user2);

        // Act & Assert
        var act = async () => await _dbContext.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// 测试：验证级联删除 - 删除用户时删除其文件
    /// </summary>
    [Fact]
    public async Task CascadeDelete_ShouldDeleteUserFiles_WhenUserDeleted()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "cascadeuser",
            Email = "cascade@example.com",
            PasswordHash = "hash"
        };
        _dbContext.Users.Add(user);

        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "cascade.txt",
            Path = "/cascade.txt",
            PhysicalPath = "/storage/cascade.txt",
            OwnerId = user.Id
        };
        _dbContext.FileItems.Add(file);
        await _dbContext.SaveChangesAsync();

        // Act
        _dbContext.Users.Remove(user);
        await _dbContext.SaveChangesAsync();

        // Assert
        var deletedFile = await _dbContext.FileItems.FindAsync(file.Id);
        deletedFile.Should().BeNull();
    }

    /// <summary>
    /// 测试：验证从配置文件读取连接字符串
    /// </summary>
    [Fact]
    public void ConnectionString_ShouldBeReadFromConfiguration()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Data Source=test.db"
            })
            .Build();

        // Act
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        // Assert
        connectionString.Should().Be("Data Source=test.db");
    }

    /// <summary>
    /// 测试：验证 SQLite 连接字符串格式
    /// </summary>
    [Theory]
    [InlineData("Data Source=nexus.db")]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=./data/nexus.db")]
    public void SqliteConnectionString_ShouldBeValid(string connectionString)
    {
        // Arrange & Act
        using var connection = new SqliteConnection(connectionString);
        
        // Assert - 连接字符串应该可以被解析
        connection.ConnectionString.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// 测试：验证 MediaMetadata 和 FileItem 的一对一关系
    /// </summary>
    [Fact]
    public async Task MediaMetadataFileRelationship_ShouldWork_Correctly()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "mediauser",
            Email = "media@example.com",
            PasswordHash = "hash"
        };
        _dbContext.Users.Add(user);

        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "photo.jpg",
            Path = "/photo.jpg",
            PhysicalPath = "/storage/photo.jpg",
            MimeType = "image/jpeg",
            OwnerId = user.Id
        };
        _dbContext.FileItems.Add(file);

        var metadata = new MediaMetadata
        {
            Id = Guid.NewGuid().ToString(),
            FileId = file.Id,
            Type = MediaType.Photo,
            Width = 1920,
            Height = 1080,
            IsProcessed = true
        };
        _dbContext.MediaMetadata.Add(metadata);
        await _dbContext.SaveChangesAsync();

        // Act
        var fileWithMetadata = await _dbContext.FileItems
            .Include(f => f.MediaMetadata)
            .FirstOrDefaultAsync(f => f.Id == file.Id);

        // Assert
        fileWithMetadata.Should().NotBeNull();
        fileWithMetadata!.MediaMetadata.Should().NotBeNull();
        fileWithMetadata.MediaMetadata!.Width.Should().Be(1920);
        fileWithMetadata.MediaMetadata.Height.Should().Be(1080);
    }

    /// <summary>
    /// 测试：验证 ShareLink 和 FileItem 的关系
    /// 注意：由于支持批量分享，ShareLink.FileId 可能包含多个文件 ID（逗号分隔）
    /// 因此不再使用导航属性，而是通过 FileId 字段关联
    /// </summary>
    [Fact]
    public async Task ShareLinkFileRelationship_ShouldWork_Correctly()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "shareuser",
            Email = "share@example.com",
            PasswordHash = "hash"
        };
        _dbContext.Users.Add(user);

        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "shared.txt",
            Path = "/shared.txt",
            PhysicalPath = "/storage/shared.txt",
            OwnerId = user.Id
        };
        _dbContext.FileItems.Add(file);

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            FileId = file.Id,
            Token = "unique-token-123",
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        _dbContext.ShareLinks.Add(shareLink);
        await _dbContext.SaveChangesAsync();

        // Act - 通过 FileId 查询分享链接
        var shares = await _dbContext.ShareLinks
            .Where(s => s.FileId.Contains(file.Id))
            .ToListAsync();

        // Assert
        shares.Should().HaveCount(1);
        shares.First().Token.Should().Be("unique-token-123");
    }

    /// <summary>
    /// 测试：验证 AuditLog 和 User 的关系
    /// </summary>
    [Fact]
    public async Task AuditLogUserRelationship_ShouldWork_Correctly()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "audituser",
            Email = "audit@example.com",
            PasswordHash = "hash"
        };
        _dbContext.Users.Add(user);

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            Action = "Login",
            EntityType = "User",
            EntityId = user.Id,
            Details = "用户登录成功",
            IpAddress = "127.0.0.1"
        };
        _dbContext.AuditLogs.Add(auditLog);
        await _dbContext.SaveChangesAsync();

        // Act
        var userWithLogs = await _dbContext.Users
            .Include(u => u.AuditLogs)
            .FirstOrDefaultAsync(u => u.Id == user.Id);

        // Assert
        userWithLogs.Should().NotBeNull();
        userWithLogs!.AuditLogs.Should().HaveCount(1);
        userWithLogs.AuditLogs.First().Action.Should().Be("Login");
    }

    /// <summary>
    /// 测试：验证 FileItem 父子关系（文件夹结构）
    /// </summary>
    [Fact]
    public async Task FileItemParentChildRelationship_ShouldWork_Correctly()
    {
        // Arrange
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "folderuser",
            Email = "folder@example.com",
            PasswordHash = "hash"
        };
        _dbContext.Users.Add(user);

        var folder = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Documents",
            Path = "/Documents",
            PhysicalPath = "/storage/Documents",
            IsDirectory = true,
            OwnerId = user.Id
        };
        _dbContext.FileItems.Add(folder);

        var childFile = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "readme.txt",
            Path = "/Documents/readme.txt",
            PhysicalPath = "/storage/Documents/readme.txt",
            IsDirectory = false,
            ParentId = folder.Id,
            OwnerId = user.Id
        };
        _dbContext.FileItems.Add(childFile);
        await _dbContext.SaveChangesAsync();

        // Act
        var folderWithChildren = await _dbContext.FileItems
            .Include(f => f.Children)
            .FirstOrDefaultAsync(f => f.Id == folder.Id);

        // Assert
        folderWithChildren.Should().NotBeNull();
        folderWithChildren!.Children.Should().HaveCount(1);
        folderWithChildren.Children.First().Name.Should().Be("readme.txt");
    }
}
