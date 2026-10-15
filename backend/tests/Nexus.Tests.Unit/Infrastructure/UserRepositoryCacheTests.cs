// Nexus.Tests.Unit/Infrastructure/UserRepositoryCacheTests.cs
// UserRepository 缓存层单元测试（PalORM 迁移后改为真实 SQLite 库）

using Microsoft.Extensions.Caching.Memory;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// UserRepository 缓存层单元测试
/// 验证 GetByIdAsync 的缓存行为和缓存失效逻辑。
/// PalORM 迁移说明：原实现 mock ISqlSugarClient 的查询链；DataSessionPool 是具体类
/// 无法 mock，改为真实临时 SQLite 库（表结构仍由 SqlSugar CodeFirst 创建，
/// 与 RepositoryTestBase 同模式），缓存行为通过"库内数据变更后缓存是否反映"来验证。
/// </summary>
public class UserRepositoryCacheTests : IDisposable
{
    private readonly IMemoryCache _cache;
    private readonly ISqlSugarClient _db;
    private readonly DataSessionPool<PalSqliteProvider> _pool;
    private readonly UserRepository _repository;
    private readonly string _dbFile;

    public UserRepositoryCacheTests()
    {
        _dbFile = Path.Combine(Path.GetTempPath(), $"nexus_cache_{Guid.NewGuid():N}.db");
        _db = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"DataSource={_dbFile}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        });
        DbInitializer.Initialize(_db);
        _pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={_dbFile}" }, maxIdleSize: 2);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _repository = new UserRepository(_pool, _cache);
    }

    #region GetByIdAsync 缓存测试

    [Fact]
    public async Task GetByIdAsync_WhenUserNotInCache_ShouldQueryDatabase()
    {
        // Arrange
        var userId = "user-123";
        await SeedUserAsync(userId);

        // Act
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(userId);
    }

    [Fact]
    public async Task GetByIdAsync_WhenUserInCache_ShouldReturnCachedUser()
    {
        // Arrange
        var userId = "user-123";
        await SeedUserAsync(userId);
        var cacheKey = $"user:id:{userId}";
        _cache.Set(cacheKey, CreateTestUser(userId, "cached-username"));

        // Act：库里用户名是 seeded，缓存里是 cached-username；返回缓存值即证明未查库
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(userId);
        result.Username.Should().Be("cached-username");
    }

    [Fact]
    public async Task GetByIdAsync_WhenUserNotFound_ShouldNotCache()
    {
        // Arrange
        var userId = "nonexistent-user";
        var cacheKey = $"user:id:{userId}";

        // Act
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        result.Should().BeNull();
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_ShouldCacheUserAfterDatabaseQuery()
    {
        // Arrange
        var userId = "user-123";
        await SeedUserAsync(userId);
        var cacheKey = $"user:id:{userId}";

        // Act
        await _repository.GetByIdAsync(userId);

        // Assert
        _cache.TryGetValue(cacheKey, out User? cachedUser).Should().BeTrue();
        cachedUser.Should().NotBeNull();
        cachedUser!.Id.Should().Be(userId);
    }

    #endregion

    #region UpdateAsync 缓存失效测试

    [Fact]
    public async Task UpdateAsync_ShouldInvalidateCache()
    {
        // Arrange
        var userId = "user-123";
        var user = await SeedUserAsync(userId);
        var cacheKey = $"user:id:{userId}";
        await _repository.GetByIdAsync(userId); // 预热缓存
        _cache.TryGetValue(cacheKey, out _).Should().BeTrue();

        // Act
        user.Username = "updated-username";
        await _repository.UpdateAsync(user);

        // Assert：缓存已失效，再次读取应拿到新值（而非缓存里的旧值）
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse();
        var result = await _repository.GetByIdAsync(userId);
        result!.Username.Should().Be("updated-username");
    }

    [Fact]
    public async Task UpdateAsync_ShouldSetUpdatedAt()
    {
        // Arrange
        var userId = "user-123";
        var user = await SeedUserAsync(userId);
        var originalUpdatedAt = user.UpdatedAt;

        // Act
        await Task.Delay(10); // 确保时间差
        await _repository.UpdateAsync(user);

        // Assert
        user.UpdatedAt.Should().BeAfter(originalUpdatedAt);
    }

    #endregion

    #region DeleteAsync 缓存失效测试

    [Fact]
    public async Task DeleteAsync_ShouldInvalidateCache()
    {
        // Arrange
        var userId = "user-123";
        await SeedUserAsync(userId);
        var cacheKey = $"user:id:{userId}";
        await _repository.GetByIdAsync(userId); // 预热缓存
        _cache.TryGetValue(cacheKey, out _).Should().BeTrue();

        // Act
        await _repository.DeleteAsync(userId);

        // Assert
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse();
    }

    #endregion

    #region 辅助方法

    private async Task<User> SeedUserAsync(string userId)
    {
        var user = CreateTestUser(userId);
        await _db.Insertable(user).ExecuteCommandAsync();
        return user;
    }

    private static User CreateTestUser(string userId, string? username = null)
    {
        return new User
        {
            Id = userId,
            Username = username ?? "testuser",
            Email = "test@example.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion

    public void Dispose()
    {
        (_pool as IAsyncDisposable)?.DisposeAsync();
        (_db as IDisposable)?.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbFile + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
        GC.SuppressFinalize(this);
    }
}
