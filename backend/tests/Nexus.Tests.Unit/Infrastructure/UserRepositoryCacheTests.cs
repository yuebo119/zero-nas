// Nexus.Tests.Unit/Infrastructure/UserRepositoryCacheTests.cs
// UserRepository 缓存层单元测试

#pragma warning disable CS8620 // NSubstitute 与可空引用类型的兼容性警告

using Microsoft.Extensions.Caching.Memory;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using SqlSugar;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// UserRepository 缓存层单元测试
/// 验证 GetByIdAsync 的缓存行为和缓存失效逻辑
/// </summary>
public class UserRepositoryCacheTests
{
    private readonly IMemoryCache _cache;
    private readonly ISqlSugarClient _db;
    private readonly UserRepository _repository;

    public UserRepositoryCacheTests()
    {
        _cache = new MemoryCache(new MemoryCacheOptions());
        _db = Substitute.For<ISqlSugarClient>();
        _repository = new UserRepository(_db, _cache);
    }

    #region GetByIdAsync 缓存测试

    [Fact]
    public async Task GetByIdAsync_WhenUserNotInCache_ShouldQueryDatabase()
    {
        // Arrange
        var userId = "user-123";
        var user = CreateTestUser(userId);
        
        var queryable = Substitute.For<ISugarQueryable<User>>();
        queryable.FirstAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>())
            .Returns(Task.FromResult<User?>(user));
        _db.Queryable<User>().Returns(queryable);

        // Act
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(userId);
        await queryable.Received(1).FirstAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>());
    }

    [Fact]
    public async Task GetByIdAsync_WhenUserInCache_ShouldReturnCachedUser()
    {
        // Arrange
        var userId = "user-123";
        var user = CreateTestUser(userId);
        var cacheKey = $"user:id:{userId}";
        _cache.Set(cacheKey, user);

        var queryable = Substitute.For<ISugarQueryable<User>>();
        _db.Queryable<User>().Returns(queryable);

        // Act
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(userId);
        // 数据库不应该被查询
        await queryable.DidNotReceive().FirstAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>());
    }

    [Fact]
    public async Task GetByIdAsync_WhenUserNotFound_ShouldNotCache()
    {
        // Arrange
        var userId = "nonexistent-user";
        var cacheKey = $"user:id:{userId}";

        var queryable = Substitute.For<ISugarQueryable<User>>();
        queryable.FirstAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>())
            .Returns((User?)null);
        _db.Queryable<User>().Returns(queryable);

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
        var user = CreateTestUser(userId);
        var cacheKey = $"user:id:{userId}";

        var queryable = Substitute.For<ISugarQueryable<User>>();
        queryable.FirstAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>())
            .Returns(user);
        _db.Queryable<User>().Returns(queryable);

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
        var user = CreateTestUser(userId);
        var cacheKey = $"user:id:{userId}";
        _cache.Set(cacheKey, user);

        var updateable = Substitute.For<IUpdateable<User>>();
        updateable.ExecuteCommandAsync().Returns(Task.FromResult(1));
        _db.Updateable(Arg.Any<User>()).Returns(updateable);

        // Act
        await _repository.UpdateAsync(user);

        // Assert
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_ShouldSetUpdatedAt()
    {
        // Arrange
        var userId = "user-123";
        var user = CreateTestUser(userId);
        var originalUpdatedAt = user.UpdatedAt;

        var updateable = Substitute.For<IUpdateable<User>>();
        updateable.ExecuteCommandAsync().Returns(Task.FromResult(1));
        _db.Updateable(Arg.Any<User>()).Returns(updateable);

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
        var user = CreateTestUser(userId);
        var cacheKey = $"user:id:{userId}";
        _cache.Set(cacheKey, user);

        var deleteable = Substitute.For<IDeleteable<User>>();
        deleteable.In(Arg.Any<string>()).Returns(deleteable);
        deleteable.ExecuteCommandAsync().Returns(Task.FromResult(1));
        _db.Deleteable<User>().Returns(deleteable);

        // Act
        await _repository.DeleteAsync(userId);

        // Assert
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse();
    }

    #endregion

    #region 辅助方法

    private static User CreateTestUser(string userId)
    {
        return new User
        {
            Id = userId,
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion
}
