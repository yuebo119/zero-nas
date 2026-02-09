using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// Repository 集成测试基类
/// 提供 SQLite 内存数据库和通用测试辅助方法
/// </summary>
public abstract class RepositoryTestBase : IDisposable
{
    protected readonly SqliteConnection Connection;
    protected readonly AppDbContext DbContext;
    protected readonly IMemoryCache Cache;
    
    // 存储单位常量
    protected const long KB = 1024L;
    protected const long MB = KB * 1024;
    protected const long GB = MB * 1024;

    protected RepositoryTestBase()
    {
        // 创建 SQLite 内存连接（保持打开状态）
        Connection = new SqliteConnection("DataSource=:memory:");
        Connection.Open();

        // 创建 DbContext
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(Connection)
            .Options;

        DbContext = new AppDbContext(options);
        DbContext.Database.EnsureCreated();

        // 创建内存缓存
        Cache = new MemoryCache(new MemoryCacheOptions());
    }

    /// <summary>
    /// 创建 Mock Logger
    /// </summary>
    protected ILogger<T> CreateLogger<T>()
    {
        return new Mock<ILogger<T>>().Object;
    }

    /// <summary>
    /// 创建测试用户
    /// </summary>
    protected async Task<User> CreateTestUserAsync(
        string? id = null,
        string? username = null,
        UserRole role = UserRole.User)
    {
        var actualUsername = username ?? $"testuser_{Guid.NewGuid():N}";
        var user = new User
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Username = actualUsername,
            Email = $"{actualUsername}@test.com",
            PasswordHash = "hashedpassword",
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();

        return user;
    }

    /// <summary>
    /// 创建测试文件夹
    /// </summary>
    protected async Task<FileItem> CreateTestFolderAsync(
        string ownerId,
        string? id = null,
        string? name = null,
        string? parentId = null)
    {
        var actualName = name ?? $"folder_{Guid.NewGuid():N}";
        var folder = new FileItem
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = actualName,
            Path = $"/{actualName}",
            PhysicalPath = $"/storage/{actualName}",
            IsDirectory = true,
            OwnerId = ownerId,
            ParentId = parentId,
            Size = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        DbContext.FileItems.Add(folder);
        await DbContext.SaveChangesAsync();

        return folder;
    }

    /// <summary>
    /// 清理数据库
    /// </summary>
    protected async Task CleanupDatabaseAsync()
    {
        // 清理所有非种子数据
        DbContext.FolderPermissions.RemoveRange(DbContext.FolderPermissions);
        DbContext.UserQuotas.RemoveRange(DbContext.UserQuotas);
        DbContext.StorageUsageHistories.RemoveRange(DbContext.StorageUsageHistories);
        DbContext.FileItems.RemoveRange(DbContext.FileItems);
        DbContext.Users.RemoveRange(DbContext.Users);
        
        await DbContext.SaveChangesAsync();
    }

    public void Dispose()
    {
        DbContext.Dispose();
        Connection.Dispose();
        Cache.Dispose();
        GC.SuppressFinalize(this);
    }
}
