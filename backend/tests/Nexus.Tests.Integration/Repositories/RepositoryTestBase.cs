using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// Repository 集成测试基类
/// 提供 PalORM 会话池（SQLite 临时文件库）和通用测试辅助方法。
/// 迁移收尾：原 SqlSugar CodeFirst 建表改为 PalORM DbInitializerPalorm。
/// </summary>
public abstract class RepositoryTestBase : IDisposable
{
    /// <summary>
    /// PalORM 会话池（每个测试实例一个独立临时 SQLite 文件）
    /// </summary>
    protected readonly DataSessionPool<PalSqliteProvider> PalormPool;

    protected readonly IMemoryCache Cache;

    // 存储单位常量
    protected const long KB = 1024L;
    protected const long MB = KB * 1024;
    protected const long GB = MB * 1024;

    protected RepositoryTestBase()
    {
        // 创建 PalORM 会话池，使用 SQLite 临时文件库
        // 每个测试实例使用独立的唯一文件名实现隔离
        var dbFile = Path.Combine(Path.GetTempPath(), $"nexus_test_{Guid.NewGuid():N}.db");
        PalormPool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);

        // 建表 + 种子（PalORM）
        var session = PalormPool.RentAsync().GetAwaiter().GetResult();
        try
        {
            DbInitializerPalorm.InitializeAsync(session).GetAwaiter().GetResult();
        }
        finally
        {
            session.DisposeAsync().GetAwaiter().GetResult();
        }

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

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(user);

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

        await using var db = await PalormPool.RentAsync();
        await db.InsertAsync(folder);

        return folder;
    }

    /// <summary>
    /// 清理数据库
    /// </summary>
    protected async Task CleanupDatabaseAsync()
    {
        // 清理所有非种子数据
        await using var db = await PalormPool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM FolderPermissions", Array.Empty<object?>()));
        await db.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM UserQuotas", Array.Empty<object?>()));
        await db.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM StorageUsageHistories", Array.Empty<object?>()));
        await db.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM FileItems", Array.Empty<object?>()));
        await db.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM Users", Array.Empty<object?>()));
    }

    public void Dispose()
    {
        if (PalormPool is IAsyncDisposable disposable)
        {
            disposable.DisposeAsync().GetAwaiter().GetResult();
        }
        Cache.Dispose();
        GC.SuppressFinalize(this);
    }
}
