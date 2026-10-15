using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// Repository 集成测试基类
/// 提供 SqlSugar + SQLite 内存数据库和通用测试辅助方法
/// PalORM 迁移过渡期：同时提供指向同一测试库的 DataSessionPool
/// </summary>
public abstract class RepositoryTestBase : IDisposable
{
    /// <summary>
    /// SqlSugar 客户端（替代原 EF Core 的 AppDbContext）
    /// </summary>
    protected readonly ISqlSugarClient DbContext;

    /// <summary>
    /// PalORM 会话池（迁移过渡期，指向同一测试库）
    /// </summary>
    protected readonly DataSessionPool<PalSqliteProvider> PalormPool;

    protected readonly IMemoryCache Cache;
    
    // 存储单位常量
    protected const long KB = 1024L;
    protected const long MB = KB * 1024;
    protected const long GB = MB * 1024;

    protected RepositoryTestBase()
    {
        // 创建 SqlSugar 客户端，使用 SQLite 内存数据库
        // 每个测试实例使用独立的唯一文件名实现隔离
        var dbFile = Path.Combine(Path.GetTempPath(), $"nexus_test_{Guid.NewGuid():N}.db");
        DbContext = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"DataSource={dbFile}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        });

        // PalORM 会话池指向同一测试库（迁移过渡期双 ORM 并存）
        PalormPool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);

        // CodeFirst 建表（与 DbInitializer 一致）
        DbInitializer.Initialize(DbContext);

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

        await DbContext.Insertable(user).ExecuteCommandAsync();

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

        await DbContext.Insertable(folder).ExecuteCommandAsync();

        return folder;
    }

    /// <summary>
    /// 清理数据库
    /// </summary>
    protected async Task CleanupDatabaseAsync()
    {
        // 清理所有非种子数据
        await DbContext.Deleteable<FolderPermission>().ExecuteCommandAsync();
        await DbContext.Deleteable<UserQuota>().ExecuteCommandAsync();
        await DbContext.Deleteable<StorageUsageHistory>().ExecuteCommandAsync();
        await DbContext.Deleteable<FileItem>().ExecuteCommandAsync();
        await DbContext.Deleteable<User>().ExecuteCommandAsync();
    }

    public void Dispose()
    {
        // SqlSugarScope 实现了 IDisposable
        if (DbContext is IDisposable disposable)
        {
            disposable.Dispose();
        }
        Cache.Dispose();
        GC.SuppressFinalize(this);
    }
}
