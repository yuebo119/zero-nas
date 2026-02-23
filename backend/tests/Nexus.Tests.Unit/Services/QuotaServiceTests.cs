using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// QuotaService 单元测试
/// 验证配额服务的配额检查、存储消费和释放、配额警告等功能
/// **Validates: Requirements 5.1, 5.2, 5.3, 5.4, 5.7, 5.8**
/// </summary>
public class QuotaServiceTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IRoleService _roleService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<QuotaService> _logger;
    private readonly QuotaService _quotaService;

    #region 常量定义 - 配额值

    // 存储单位常量
    private const long KB = 1024L;
    private const long MB = KB * 1024;
    private const long GB = MB * 1024;

    // 测试用配额值
    private const long TestStorageLimit = 100 * GB;     // 100GB
    private const long TestSingleFileLimit = 2 * GB;    // 2GB
    private const long TestStorageUsed = 50 * GB;       // 50GB 已用

    // 配额警告阈值
    private const double NearLimitThreshold = 0.80;     // 80%
    private const double AtLimitThreshold = 0.95;       // 95%

    #endregion

    public QuotaServiceTests()
    {
        // 使用内存数据库进行测试
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = Substitute.For<ILogger<QuotaService>>();

        // 创建真实的 RoleService
        var roleServiceLogger = Substitute.For<ILogger<RoleService>>();
        _roleService = new RoleService(_cache, roleServiceLogger);

        var userRepo = new UserRepository(_dbContext);
        var quotaRepo = new QuotaRepository(_dbContext, _cache, Substitute.For<ILogger<QuotaRepository>>());
        var fileRepo = new FileRepository(_dbContext);
        var notificationService = Substitute.For<INotificationService>();

        _quotaService = new QuotaService(
            userRepo,
            quotaRepo,
            fileRepo,
            _roleService,
            notificationService,
            _cache,
            _logger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _cache.Dispose();
    }

    #region 辅助方法

    /// <summary>
    /// 创建测试用户
    /// </summary>
    private async Task<User> CreateTestUserAsync(
        string userId,
        UserRole role = UserRole.User,
        long? storageLimit = null,
        long? storageUsed = null,
        long? singleFileLimit = null,
        bool unlimitedStorage = false)
    {
        var user = new User
        {
            Id = userId,
            Username = $"user_{userId}",
            Email = $"{userId}@test.com",
            PasswordHash = "hash",
            Role = role,
            IsActive = true
        };
        _dbContext.Users.Add(user);

        // 如果指定了配额参数，创建配额记录
        if (storageLimit.HasValue || storageUsed.HasValue || singleFileLimit.HasValue || unlimitedStorage)
        {
            var quota = new UserQuota
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                StorageLimit = storageLimit ?? TestStorageLimit,
                StorageUsed = storageUsed ?? 0,
                SingleFileLimit = singleFileLimit ?? TestSingleFileLimit,
                UnlimitedStorage = unlimitedStorage
            };
            _dbContext.Set<UserQuota>().Add(quota);
            user.Quota = quota;
        }

        await _dbContext.SaveChangesAsync();
        return user;
    }

    /// <summary>
    /// 创建测试文件
    /// </summary>
    private async Task<FileItem> CreateTestFileAsync(string ownerId, long size)
    {
        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            OwnerId = ownerId,
            Name = $"TestFile_{Guid.NewGuid()}",
            Path = $"/test/{Guid.NewGuid()}",
            Size = size,
            IsDirectory = false,
            IsDeleted = false
        };
        _dbContext.FileItems.Add(file);
        await _dbContext.SaveChangesAsync();
        return file;
    }

    #endregion

    #region GetUserQuotaAsync 测试

    /// <summary>
    /// 测试：获取用户配额 - 用户存在且有配额记录
    /// **Validates: Requirements 6.2, 6.3**
    /// </summary>
    [Fact]
    public async Task GetUserQuotaAsync_UserWithQuota_ShouldReturnQuotaInfo()
    {
        // Arrange
        var userId = "user-with-quota";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed, TestSingleFileLimit);

        // Act
        var quota = await _quotaService.GetUserQuotaAsync(userId);

        // Assert
        quota.Should().NotBeNull("应该返回配额信息");
        quota.UserId.Should().Be(userId);
        quota.StorageLimit.Should().Be(TestStorageLimit);
        quota.StorageUsed.Should().Be(TestStorageUsed);
        quota.StorageAvailable.Should().Be(TestStorageLimit - TestStorageUsed);
        quota.SingleFileLimit.Should().Be(TestSingleFileLimit);
        quota.UnlimitedStorage.Should().BeFalse();
    }

    /// <summary>
    /// 测试：获取用户配额 - 用户存在但无配额记录，应使用角色默认配额
    /// **Validates: Requirements 6.2, 6.3**
    /// </summary>
    [Fact]
    public async Task GetUserQuotaAsync_UserWithoutQuota_ShouldReturnRoleDefaultQuota()
    {
        // Arrange
        var userId = "user-no-quota";
        var user = new User
        {
            Id = userId,
            Username = "user_no_quota",
            Email = "noquota@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        // Act
        var quota = await _quotaService.GetUserQuotaAsync(userId);

        // Assert
        quota.Should().NotBeNull("应该返回角色默认配额");
        quota.UserId.Should().Be(userId);
        quota.StorageLimit.Should().Be(100 * GB, "User 角色默认 100GB 存储");
        quota.StorageUsed.Should().Be(0);
        quota.SingleFileLimit.Should().Be(2 * GB, "User 角色默认 2GB 单文件限制");
    }

    /// <summary>
    /// 测试：获取用户配额 - 用户不存在应抛出异常
    /// **Validates: Requirements 6.2**
    /// </summary>
    [Fact]
    public async Task GetUserQuotaAsync_UserNotFound_ShouldThrowException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<UserNotFoundException>(
            () => _quotaService.GetUserQuotaAsync("non-existent-user"));
    }

    /// <summary>
    /// 测试：获取用户配额 - 无限存储用户
    /// **Validates: Requirements 4.7, 6.2**
    /// </summary>
    [Fact]
    public async Task GetUserQuotaAsync_UnlimitedStorageUser_ShouldReturnUnlimitedInfo()
    {
        // Arrange
        var userId = "unlimited-user";
        await CreateTestUserAsync(userId, UserRole.Admin, -1, 0, -1, true);

        // Act
        var quota = await _quotaService.GetUserQuotaAsync(userId);

        // Assert
        quota.Should().NotBeNull();
        quota.UnlimitedStorage.Should().BeTrue();
        quota.StorageLimit.Should().Be(-1);
        quota.StorageAvailable.Should().Be(long.MaxValue, "无限存储用户的可用空间应为 long.MaxValue");
    }

    /// <summary>
    /// 测试：获取用户配额 - 结果应被缓存
    /// **Validates: Requirements 6.2**
    /// </summary>
    [Fact]
    public async Task GetUserQuotaAsync_ShouldCacheResult()
    {
        // Arrange
        var userId = "cache-test-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);

        // Act - 第一次调用
        var quota1 = await _quotaService.GetUserQuotaAsync(userId);
        
        // Act - 第二次调用（应从缓存获取）
        var quota2 = await _quotaService.GetUserQuotaAsync(userId);

        // Assert
        quota1.Should().BeEquivalentTo(quota2, "两次调用应返回相同结果");
        
        // 验证缓存键存在
        var cacheKey = $"quota:user:{userId}";
        _cache.TryGetValue(cacheKey, out UserQuotaDto? cachedValue).Should().BeTrue("配额应被缓存");
        cachedValue.Should().NotBeNull();
    }

    #endregion

    #region CheckStorageQuotaAsync 测试

    /// <summary>
    /// 测试：检查存储配额 - 有足够空间应允许
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task CheckStorageQuotaAsync_SufficientSpace_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "sufficient-space-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        var requiredBytes = 10 * GB; // 需要 10GB，可用 50GB

        // Act
        var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredBytes);

        // Assert
        result.IsAllowed.Should().BeTrue("有足够空间应允许");
        result.ErrorCode.Should().BeNull();
        result.ErrorMessage.Should().BeNull();
    }

    /// <summary>
    /// 测试：检查存储配额 - 空间不足应拒绝
    /// **Validates: Requirements 5.1, 5.3**
    /// </summary>
    [Fact]
    public async Task CheckStorageQuotaAsync_InsufficientSpace_ShouldReturnDenied()
    {
        // Arrange
        var userId = "insufficient-space-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 95 * GB); // 已用 95GB，可用 5GB
        var requiredBytes = 10 * GB; // 需要 10GB

        // Act
        var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredBytes);

        // Assert
        result.IsAllowed.Should().BeFalse("空间不足应拒绝");
        result.ErrorCode.Should().Be("QUOTA_001");
        result.RequiredSpace.Should().Be(requiredBytes);
        result.AvailableSpace.Should().Be(5 * GB);
    }

    /// <summary>
    /// 测试：检查存储配额 - 无限存储用户应始终允许
    /// **Validates: Requirements 4.7, 5.1**
    /// </summary>
    [Fact]
    public async Task CheckStorageQuotaAsync_UnlimitedStorageUser_ShouldAlwaysAllow()
    {
        // Arrange
        var userId = "unlimited-storage-user";
        await CreateTestUserAsync(userId, UserRole.Admin, -1, 0, -1, true);
        var requiredBytes = 1000 * GB; // 需要 1TB

        // Act
        var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredBytes);

        // Assert
        result.IsAllowed.Should().BeTrue("无限存储用户应始终允许");
        result.AvailableSpace.Should().Be(long.MaxValue);
    }

    /// <summary>
    /// 测试：检查存储配额 - 刚好足够应允许
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task CheckStorageQuotaAsync_ExactlyEnoughSpace_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "exact-space-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 90 * GB); // 可用 10GB
        var requiredBytes = 10 * GB; // 需要 10GB

        // Act
        var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredBytes);

        // Assert
        result.IsAllowed.Should().BeTrue("刚好足够应允许");
    }

    #endregion

    #region CheckSingleFileLimitAsync 测试

    /// <summary>
    /// 测试：检查单文件限制 - 文件大小在限制内应允许
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task CheckSingleFileLimitAsync_WithinLimit_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "within-limit-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        var fileSize = 1 * GB; // 1GB 文件，限制 2GB

        // Act
        var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeTrue("文件大小在限制内应允许");
    }

    /// <summary>
    /// 测试：检查单文件限制 - 文件大小超过限制应拒绝
    /// **Validates: Requirements 5.2, 5.4**
    /// </summary>
    [Fact]
    public async Task CheckSingleFileLimitAsync_ExceedsLimit_ShouldReturnDenied()
    {
        // Arrange
        var userId = "exceeds-limit-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        var fileSize = 5 * GB; // 5GB 文件，限制 2GB

        // Act
        var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeFalse("文件大小超过限制应拒绝");
        result.ErrorCode.Should().Be("QUOTA_002");
        result.MaxAllowedSize.Should().Be(TestSingleFileLimit);
    }

    /// <summary>
    /// 测试：检查单文件限制 - 无限制用户应始终允许
    /// **Validates: Requirements 4.7, 5.2**
    /// </summary>
    [Fact]
    public async Task CheckSingleFileLimitAsync_UnlimitedUser_ShouldAlwaysAllow()
    {
        // Arrange
        var userId = "unlimited-file-user";
        await CreateTestUserAsync(userId, UserRole.Admin, -1, 0, -1, true);
        var fileSize = 100 * GB; // 100GB 文件

        // Act
        var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeTrue("无限制用户应始终允许");
        result.MaxAllowedSize.Should().Be(long.MaxValue);
    }

    /// <summary>
    /// 测试：检查单文件限制 - 刚好等于限制应允许
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task CheckSingleFileLimitAsync_ExactlyAtLimit_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "exact-limit-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        var fileSize = TestSingleFileLimit; // 刚好等于限制

        // Act
        var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeTrue("刚好等于限制应允许");
    }

    #endregion

    #region PreCheckUploadAsync 测试

    /// <summary>
    /// 测试：预检查上传 - 两个条件都满足应允许
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_BothConditionsMet_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "precheck-ok-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed, TestSingleFileLimit);
        var fileSize = 1 * GB; // 1GB 文件

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeTrue("两个条件都满足应允许");
    }

    /// <summary>
    /// 测试：预检查上传 - 单文件超限应拒绝
    /// **Validates: Requirements 5.2, 5.4**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_SingleFileLimitExceeded_ShouldReturnDenied()
    {
        // Arrange
        var userId = "precheck-file-limit-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        var fileSize = 5 * GB; // 5GB 文件，超过 2GB 限制

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeFalse("单文件超限应拒绝");
        result.ErrorCode.Should().Be("QUOTA_002");
    }

    /// <summary>
    /// 测试：预检查上传 - 存储配额不足应拒绝
    /// **Validates: Requirements 5.1, 5.3**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_StorageQuotaExceeded_ShouldReturnDenied()
    {
        // Arrange
        var userId = "precheck-storage-limit-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 99 * GB, TestSingleFileLimit);
        var fileSize = 1 * GB + 1 * MB; // 略超过可用空间

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

        // Assert
        result.IsAllowed.Should().BeFalse("存储配额不足应拒绝");
        result.ErrorCode.Should().Be("QUOTA_001");
    }

    /// <summary>
    /// 测试：预检查上传 - 单文件限制优先检查
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_SingleFileLimitCheckedFirst()
    {
        // Arrange - 两个条件都不满足，但单文件限制应先被检查
        var userId = "precheck-priority-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 99 * GB, 500 * MB);
        var fileSize = 1 * GB; // 超过单文件限制，也超过可用空间

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

        // Assert - 应该返回单文件限制错误
        result.IsAllowed.Should().BeFalse();
        result.ErrorCode.Should().Be("QUOTA_002", "单文件限制应先被检查");
    }

    #endregion


    #region BatchPreCheckUploadAsync 测试

    /// <summary>
    /// 测试：批量预检查上传 - 所有文件都允许
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task BatchPreCheckUploadAsync_AllFilesAllowed_ShouldReturnAllowed()
    {
        // Arrange
        var userId = "batch-ok-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        var files = new[]
        {
            new PreCheckUploadFileInfo("file1.txt", 100 * MB),
            new PreCheckUploadFileInfo("file2.txt", 200 * MB),
            new PreCheckUploadFileInfo("file3.txt", 300 * MB)
        };

        // Act
        var result = await _quotaService.BatchPreCheckUploadAsync(userId, files);

        // Assert
        result.IsAllowed.Should().BeTrue("所有文件都允许应返回允许");
        result.TotalSize.Should().Be(600 * MB);
        result.Results.Should().HaveCount(3);
        result.Results.All(r => r.IsAllowed).Should().BeTrue();
    }

    /// <summary>
    /// 测试：批量预检查上传 - 部分文件超限
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task BatchPreCheckUploadAsync_SomeFilesExceedLimit_ShouldReturnDenied()
    {
        // Arrange
        var userId = "batch-partial-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, 500 * MB);
        var files = new[]
        {
            new PreCheckUploadFileInfo("small.txt", 100 * MB),
            new PreCheckUploadFileInfo("large.txt", 1 * GB), // 超过单文件限制
            new PreCheckUploadFileInfo("medium.txt", 300 * MB)
        };

        // Act
        var result = await _quotaService.BatchPreCheckUploadAsync(userId, files);

        // Assert
        result.IsAllowed.Should().BeFalse("有文件超限应返回拒绝");
        result.Results.Count(r => r.IsAllowed).Should().Be(2);
        result.Results.Count(r => !r.IsAllowed).Should().Be(1);
    }

    /// <summary>
    /// 测试：批量预检查上传 - 总大小超过可用空间
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task BatchPreCheckUploadAsync_TotalSizeExceedsAvailable_ShouldReturnDenied()
    {
        // Arrange
        var userId = "batch-total-exceed-user";
        await CreateTestUserAsync(userId, UserRole.User, 10 * GB, 5 * GB, TestSingleFileLimit); // 可用 5GB
        var files = new[]
        {
            new PreCheckUploadFileInfo("file1.txt", 2 * GB),
            new PreCheckUploadFileInfo("file2.txt", 2 * GB),
            new PreCheckUploadFileInfo("file3.txt", 2 * GB) // 总共 6GB，超过可用 5GB
        };

        // Act
        var result = await _quotaService.BatchPreCheckUploadAsync(userId, files);

        // Assert
        result.IsAllowed.Should().BeFalse("总大小超过可用空间应返回拒绝");
        result.TotalSize.Should().Be(6 * GB);
        result.AvailableSpace.Should().Be(5 * GB);
    }

    #endregion

    #region ConsumeStorageAsync 测试

    /// <summary>
    /// 测试：消费存储空间 - 应增加已用空间
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ConsumeStorageAsync_ShouldIncreaseStorageUsed()
    {
        // Arrange
        var userId = "consume-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        var consumeBytes = 10 * GB;

        // Act
        await _quotaService.ConsumeStorageAsync(userId, consumeBytes);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageUsed.Should().Be(TestStorageUsed + consumeBytes);
    }

    /// <summary>
    /// 测试：消费存储空间 - 应清除缓存
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ConsumeStorageAsync_ShouldInvalidateCache()
    {
        // Arrange
        var userId = "consume-cache-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        
        // 先获取配额以填充缓存
        await _quotaService.GetUserQuotaAsync(userId);
        var cacheKey = $"quota:user:{userId}";
        _cache.TryGetValue(cacheKey, out _).Should().BeTrue("缓存应已填充");

        // Act
        await _quotaService.ConsumeStorageAsync(userId, 1 * GB);

        // Assert
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse("缓存应已清除");
    }

    /// <summary>
    /// 测试：消费存储空间 - 用户不存在应抛出异常
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ConsumeStorageAsync_UserNotFound_ShouldThrowException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<UserNotFoundException>(
            () => _quotaService.ConsumeStorageAsync("non-existent-user", 1 * GB));
    }

    /// <summary>
    /// 测试：消费存储空间 - 用户无配额记录应自动创建
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ConsumeStorageAsync_UserWithoutQuota_ShouldCreateQuota()
    {
        // Arrange
        var userId = "consume-no-quota-user";
        var user = new User
        {
            Id = userId,
            Username = "consume_no_quota",
            Email = "consume_no_quota@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        // Act
        await _quotaService.ConsumeStorageAsync(userId, 1 * GB);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstOrDefaultAsync(q => q.UserId == userId);
        quota.Should().NotBeNull("应自动创建配额记录");
        quota!.StorageUsed.Should().Be(1 * GB);
    }

    #endregion

    #region ReleaseStorageAsync 测试

    /// <summary>
    /// 测试：释放存储空间 - 应减少已用空间
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ReleaseStorageAsync_ShouldDecreaseStorageUsed()
    {
        // Arrange
        var userId = "release-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        var releaseBytes = 10 * GB;

        // Act
        await _quotaService.ReleaseStorageAsync(userId, releaseBytes);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageUsed.Should().Be(TestStorageUsed - releaseBytes);
    }

    /// <summary>
    /// 测试：释放存储空间 - 不应低于零
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ReleaseStorageAsync_ShouldNotGoBelowZero()
    {
        // Arrange
        var userId = "release-below-zero-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 5 * GB);
        var releaseBytes = 10 * GB; // 释放比已用更多

        // Act
        await _quotaService.ReleaseStorageAsync(userId, releaseBytes);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageUsed.Should().Be(0, "已用空间不应低于零");
    }

    /// <summary>
    /// 测试：释放存储空间 - 应清除缓存
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ReleaseStorageAsync_ShouldInvalidateCache()
    {
        // Arrange
        var userId = "release-cache-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        
        // 先获取配额以填充缓存
        await _quotaService.GetUserQuotaAsync(userId);
        var cacheKey = $"quota:user:{userId}";
        _cache.TryGetValue(cacheKey, out _).Should().BeTrue("缓存应已填充");

        // Act
        await _quotaService.ReleaseStorageAsync(userId, 1 * GB);

        // Assert
        _cache.TryGetValue(cacheKey, out _).Should().BeFalse("缓存应已清除");
    }

    #endregion

    #region RecalculateStorageUsedAsync 测试

    /// <summary>
    /// 测试：重新计算存储使用量 - 应正确计算所有文件大小
    /// **Validates: Requirements 5.6**
    /// </summary>
    [Fact]
    public async Task RecalculateStorageUsedAsync_ShouldCalculateCorrectTotal()
    {
        // Arrange
        var userId = "recalc-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0);
        
        // 创建一些文件
        await CreateTestFileAsync(userId, 100 * MB);
        await CreateTestFileAsync(userId, 200 * MB);
        await CreateTestFileAsync(userId, 300 * MB);

        // Act
        var totalSize = await _quotaService.RecalculateStorageUsedAsync(userId);

        // Assert
        totalSize.Should().Be(600 * MB);
        
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageUsed.Should().Be(600 * MB);
        quota.LastCalculatedAt.Should().NotBeNull();
    }

    /// <summary>
    /// 测试：重新计算存储使用量 - 应排除已删除文件
    /// **Validates: Requirements 5.6**
    /// </summary>
    [Fact]
    public async Task RecalculateStorageUsedAsync_ShouldExcludeDeletedFiles()
    {
        // Arrange
        var userId = "recalc-deleted-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0);
        
        // 创建文件
        var file1 = await CreateTestFileAsync(userId, 100 * MB);
        await CreateTestFileAsync(userId, 200 * MB);
        
        // 标记一个文件为已删除
        file1.IsDeleted = true;
        await _dbContext.SaveChangesAsync();

        // Act
        var totalSize = await _quotaService.RecalculateStorageUsedAsync(userId);

        // Assert
        totalSize.Should().Be(200 * MB, "应排除已删除文件");
    }

    /// <summary>
    /// 测试：重新计算存储使用量 - 应排除目录
    /// **Validates: Requirements 5.6**
    /// </summary>
    [Fact]
    public async Task RecalculateStorageUsedAsync_ShouldExcludeDirectories()
    {
        // Arrange
        var userId = "recalc-dir-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0);
        
        // 创建文件
        await CreateTestFileAsync(userId, 100 * MB);
        
        // 创建目录
        var dir = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            OwnerId = userId,
            Name = "TestDir",
            Path = "/test/dir",
            Size = 0,
            IsDirectory = true,
            IsDeleted = false
        };
        _dbContext.FileItems.Add(dir);
        await _dbContext.SaveChangesAsync();

        // Act
        var totalSize = await _quotaService.RecalculateStorageUsedAsync(userId);

        // Assert
        totalSize.Should().Be(100 * MB, "应排除目录");
    }

    #endregion

    #region UpdateUserQuotaAsync 测试

    /// <summary>
    /// 测试：更新用户配额 - 应成功更新存储限制
    /// **Validates: Requirements 4.6**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_ShouldUpdateStorageLimit()
    {
        // Arrange
        var adminId = "admin-user";
        var userId = "target-user";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0);
        
        var request = new UpdateUserQuotaRequest(
            StorageLimit: 200 * GB,
            SingleFileLimit: null,
            FileCountLimit: null,
            UnlimitedStorage: null);

        // Act
        await _quotaService.UpdateUserQuotaAsync(adminId, userId, request);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageLimit.Should().Be(200 * GB);
    }

    /// <summary>
    /// 测试：更新用户配额 - 应成功更新单文件限制
    /// **Validates: Requirements 4.6**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_ShouldUpdateSingleFileLimit()
    {
        // Arrange
        var adminId = "admin-user-2";
        var userId = "target-user-2";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        
        var request = new UpdateUserQuotaRequest(
            StorageLimit: null,
            SingleFileLimit: 5 * GB,
            FileCountLimit: null,
            UnlimitedStorage: null);

        // Act
        await _quotaService.UpdateUserQuotaAsync(adminId, userId, request);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.SingleFileLimit.Should().Be(5 * GB);
    }

    /// <summary>
    /// 测试：更新用户配额 - 启用无限存储
    /// **Validates: Requirements 4.7**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_EnableUnlimitedStorage_ShouldSetLimitsToNegativeOne()
    {
        // Arrange
        var adminId = "admin-user-3";
        var userId = "target-user-3";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0, TestSingleFileLimit);
        
        var request = new UpdateUserQuotaRequest(
            StorageLimit: null,
            SingleFileLimit: null,
            FileCountLimit: null,
            UnlimitedStorage: true);

        // Act
        await _quotaService.UpdateUserQuotaAsync(adminId, userId, request);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.UnlimitedStorage.Should().BeTrue();
        quota.StorageLimit.Should().Be(-1);
        quota.SingleFileLimit.Should().Be(-1);
    }

    /// <summary>
    /// 测试：更新用户配额 - 用户不存在应抛出异常
    /// **Validates: Requirements 4.6**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_UserNotFound_ShouldThrowException()
    {
        // Arrange
        var adminId = "admin-user-4";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        
        var request = new UpdateUserQuotaRequest(StorageLimit: 200 * GB, null, null, null);

        // Act & Assert
        await Assert.ThrowsAsync<UserNotFoundException>(
            () => _quotaService.UpdateUserQuotaAsync(adminId, "non-existent-user", request));
    }

    /// <summary>
    /// 测试：更新用户配额 - 不能将配额设置为低于当前使用量
    /// **Validates: Requirements 4.6**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_CannotReduceBelowUsed_ShouldThrowException()
    {
        // Arrange
        var adminId = "admin-user-5";
        var userId = "target-user-5";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 50 * GB); // 已用 50GB
        
        var request = new UpdateUserQuotaRequest(
            StorageLimit: 30 * GB, // 尝试设置为 30GB，低于已用 50GB
            SingleFileLimit: null,
            FileCountLimit: null,
            UnlimitedStorage: null);

        // Act & Assert
        await Assert.ThrowsAsync<CannotReduceQuotaBelowUsedException>(
            () => _quotaService.UpdateUserQuotaAsync(adminId, userId, request));
    }

    /// <summary>
    /// 测试：更新用户配额 - 无效配额值应抛出异常
    /// **Validates: Requirements 4.6**
    /// </summary>
    [Fact]
    public async Task UpdateUserQuotaAsync_InvalidQuotaValue_ShouldThrowException()
    {
        // Arrange
        var adminId = "admin-user-6";
        var userId = "target-user-6";
        await CreateTestUserAsync(adminId, UserRole.Admin);
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, 0);
        
        var request = new UpdateUserQuotaRequest(
            StorageLimit: 0, // 无效值（必须为正数或 -1）
            SingleFileLimit: null,
            FileCountLimit: null,
            UnlimitedStorage: null);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidQuotaValueException>(
            () => _quotaService.UpdateUserQuotaAsync(adminId, userId, request));
    }

    #endregion

    #region InitializeUserQuotaAsync 测试

    /// <summary>
    /// 测试：初始化用户配额 - 应创建配额记录
    /// **Validates: Requirements 4.1**
    /// </summary>
    [Fact]
    public async Task InitializeUserQuotaAsync_ShouldCreateQuotaRecord()
    {
        // Arrange
        var userId = "init-quota-user";
        var user = new User
        {
            Id = userId,
            Username = "init_quota",
            Email = "init_quota@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        // Act
        await _quotaService.InitializeUserQuotaAsync(userId);

        // Assert
        var quota = await _dbContext.Set<UserQuota>().FirstOrDefaultAsync(q => q.UserId == userId);
        quota.Should().NotBeNull("应创建配额记录");
        quota!.StorageLimit.Should().Be(100 * GB, "应使用 User 角色默认配额");
        quota.SingleFileLimit.Should().Be(2 * GB);
    }

    /// <summary>
    /// 测试：初始化用户配额 - 已有配额记录不应重复创建
    /// **Validates: Requirements 4.1**
    /// </summary>
    [Fact]
    public async Task InitializeUserQuotaAsync_ExistingQuota_ShouldNotDuplicate()
    {
        // Arrange
        var userId = "init-existing-quota-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);

        // Act
        await _quotaService.InitializeUserQuotaAsync(userId);

        // Assert
        var quotaCount = await _dbContext.Set<UserQuota>().CountAsync(q => q.UserId == userId);
        quotaCount.Should().Be(1, "不应重复创建配额记录");
        
        var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
        quota.StorageUsed.Should().Be(TestStorageUsed, "原有配额数据应保持不变");
    }

    /// <summary>
    /// 测试：初始化用户配额 - 用户不存在应抛出异常
    /// **Validates: Requirements 4.1**
    /// </summary>
    [Fact]
    public async Task InitializeUserQuotaAsync_UserNotFound_ShouldThrowException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<UserNotFoundException>(
            () => _quotaService.InitializeUserQuotaAsync("non-existent-user"));
    }

    #endregion


    #region CheckUserQuotaWarningAsync 测试

    /// <summary>
    /// 测试：检查配额警告 - 使用量低于 80% 不应触发警告
    /// **Validates: Requirements 5.7, 5.8**
    /// </summary>
    [Fact]
    public async Task CheckUserQuotaWarningAsync_BelowThreshold_ShouldNotTriggerWarning()
    {
        // Arrange
        var userId = "warning-below-user";
        await CreateTestUserAsync(userId, UserRole.User, 100 * GB, 70 * GB); // 70% 使用率

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isNearLimit.Should().BeFalse("70% 使用率不应触发接近限制警告");
        isAtLimit.Should().BeFalse("70% 使用率不应触发达到限制警告");
    }

    /// <summary>
    /// 测试：检查配额警告 - 使用量达到 80% 应触发接近限制警告
    /// **Validates: Requirements 5.7**
    /// </summary>
    [Fact]
    public async Task CheckUserQuotaWarningAsync_At80Percent_ShouldTriggerNearLimitWarning()
    {
        // Arrange
        var userId = "warning-80-user";
        await CreateTestUserAsync(userId, UserRole.User, 100 * GB, 80 * GB); // 80% 使用率

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isNearLimit.Should().BeTrue("80% 使用率应触发接近限制警告");
        isAtLimit.Should().BeFalse("80% 使用率不应触发达到限制警告");
    }

    /// <summary>
    /// 测试：检查配额警告 - 使用量达到 95% 应触发达到限制警告
    /// **Validates: Requirements 5.8**
    /// </summary>
    [Fact]
    public async Task CheckUserQuotaWarningAsync_At95Percent_ShouldTriggerAtLimitWarning()
    {
        // Arrange
        var userId = "warning-95-user";
        await CreateTestUserAsync(userId, UserRole.User, 100 * GB, 95 * GB); // 95% 使用率

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isNearLimit.Should().BeFalse("95% 使用率不应触发接近限制警告（应触发更严重的警告）");
        isAtLimit.Should().BeTrue("95% 使用率应触发达到限制警告");
    }

    /// <summary>
    /// 测试：检查配额警告 - 使用量超过 95% 应触发达到限制警告
    /// **Validates: Requirements 5.8**
    /// </summary>
    [Fact]
    public async Task CheckUserQuotaWarningAsync_Above95Percent_ShouldTriggerAtLimitWarning()
    {
        // Arrange
        var userId = "warning-99-user";
        await CreateTestUserAsync(userId, UserRole.User, 100 * GB, 99 * GB); // 99% 使用率

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isAtLimit.Should().BeTrue("99% 使用率应触发达到限制警告");
    }

    /// <summary>
    /// 测试：检查配额警告 - 无限存储用户不应触发警告
    /// **Validates: Requirements 4.7, 5.7, 5.8**
    /// </summary>
    [Fact]
    public async Task CheckUserQuotaWarningAsync_UnlimitedStorageUser_ShouldNotTriggerWarning()
    {
        // Arrange
        var userId = "warning-unlimited-user";
        await CreateTestUserAsync(userId, UserRole.Admin, -1, 1000 * GB, -1, true);

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isNearLimit.Should().BeFalse("无限存储用户不应触发接近限制警告");
        isAtLimit.Should().BeFalse("无限存储用户不应触发达到限制警告");
    }

    /// <summary>
    /// 测试：检查配额警告 - 使用量在 80%-95% 之间应只触发接近限制警告
    /// **Validates: Requirements 5.7, 5.8**
    /// </summary>
    [Theory]
    [InlineData(80)]
    [InlineData(85)]
    [InlineData(90)]
    [InlineData(94)]
    public async Task CheckUserQuotaWarningAsync_Between80And95Percent_ShouldOnlyTriggerNearLimit(int usagePercent)
    {
        // Arrange
        var userId = $"warning-{usagePercent}-user";
        await CreateTestUserAsync(userId, UserRole.User, 100 * GB, usagePercent * GB);

        // Act
        var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

        // Assert
        isNearLimit.Should().BeTrue($"{usagePercent}% 使用率应触发接近限制警告");
        isAtLimit.Should().BeFalse($"{usagePercent}% 使用率不应触发达到限制警告");
    }

    #endregion

    #region CheckAndNotifyQuotaWarningsAsync 测试

    /// <summary>
    /// 测试：批量检查配额警告 - 应检查所有活跃用户
    /// **Validates: Requirements 5.7, 5.8**
    /// </summary>
    [Fact]
    public async Task CheckAndNotifyQuotaWarningsAsync_ShouldCheckAllActiveUsers()
    {
        // Arrange - 创建多个用户
        await CreateTestUserAsync("notify-user-1", UserRole.User, 100 * GB, 70 * GB); // 70%
        await CreateTestUserAsync("notify-user-2", UserRole.User, 100 * GB, 85 * GB); // 85%
        await CreateTestUserAsync("notify-user-3", UserRole.User, 100 * GB, 96 * GB); // 96%
        await CreateTestUserAsync("notify-user-4", UserRole.Admin, -1, 0, -1, true);  // 无限存储

        // Act - 不应抛出异常
        await _quotaService.CheckAndNotifyQuotaWarningsAsync();

        // Assert - 方法应成功完成（实际通知逻辑在 TODO 中）
        // 这里主要验证方法不会因为各种用户类型而崩溃
    }

    /// <summary>
    /// 测试：批量检查配额警告 - 应跳过非活跃用户
    /// **Validates: Requirements 5.7, 5.8**
    /// </summary>
    [Fact]
    public async Task CheckAndNotifyQuotaWarningsAsync_ShouldSkipInactiveUsers()
    {
        // Arrange - 创建非活跃用户
        var user = new User
        {
            Id = "inactive-user",
            Username = "inactive",
            Email = "inactive@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = false
        };
        _dbContext.Users.Add(user);
        
        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = "inactive-user",
            StorageLimit = 100 * GB,
            StorageUsed = 99 * GB, // 99% 使用率
            SingleFileLimit = 2 * GB
        };
        _dbContext.Set<UserQuota>().Add(quota);
        await _dbContext.SaveChangesAsync();

        // Act - 不应抛出异常
        await _quotaService.CheckAndNotifyQuotaWarningsAsync();

        // Assert - 方法应成功完成
    }

    #endregion

    #region GetStorageUsageTrendAsync 测试

    /// <summary>
    /// 测试：获取存储使用趋势 - 应返回最近 30 天的数据
    /// **Validates: Requirements 6.4**
    /// </summary>
    [Fact]
    public async Task GetStorageUsageTrendAsync_ShouldReturnLast30DaysData()
    {
        // Arrange
        var userId = "trend-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);
        
        // 创建历史记录
        var today = DateTime.UtcNow.Date;
        for (int i = 0; i < 35; i++) // 创建 35 天的数据
        {
            var history = new StorageUsageHistory
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                StorageUsed = (i + 1) * GB,
                RecordedAt = today.AddDays(-i)
            };
            _dbContext.Set<StorageUsageHistory>().Add(history);
        }
        await _dbContext.SaveChangesAsync();

        // Act
        var trend = (await _quotaService.GetStorageUsageTrendAsync(userId)).ToList();

        // Assert
        trend.Should().HaveCount(31, "应返回最近 30 天的数据（包括今天）");
        trend.Should().BeInAscendingOrder(t => t.Date, "应按日期升序排列");
    }

    /// <summary>
    /// 测试：获取存储使用趋势 - 无历史数据应返回空列表
    /// **Validates: Requirements 6.4**
    /// </summary>
    [Fact]
    public async Task GetStorageUsageTrendAsync_NoHistory_ShouldReturnEmptyList()
    {
        // Arrange
        var userId = "trend-no-history-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);

        // Act
        var trend = await _quotaService.GetStorageUsageTrendAsync(userId);

        // Assert
        trend.Should().BeEmpty("无历史数据应返回空列表");
    }

    #endregion

    #region GetSystemQuotaStatsAsync 测试

    /// <summary>
    /// 测试：获取系统配额统计 - 应返回正确的统计信息
    /// **Validates: Requirements 6.5**
    /// </summary>
    [Fact]
    public async Task GetSystemQuotaStatsAsync_ShouldReturnCorrectStats()
    {
        // Arrange
        await CreateTestUserAsync("stats-user-1", UserRole.User, 100 * GB, 70 * GB);  // 70%
        await CreateTestUserAsync("stats-user-2", UserRole.User, 100 * GB, 85 * GB);  // 85% - 接近限制
        await CreateTestUserAsync("stats-user-3", UserRole.User, 100 * GB, 96 * GB);  // 96% - 达到限制
        await CreateTestUserAsync("stats-user-4", UserRole.Admin, -1, 50 * GB, -1, true); // 无限存储

        // Act
        var stats = await _quotaService.GetSystemQuotaStatsAsync();

        // Assert
        stats.TotalUsers.Should().Be(4);
        stats.TotalStorageAllocated.Should().Be(300 * GB, "应只计算有限存储用户的配额");
        stats.TotalStorageUsed.Should().Be((70 + 85 + 96 + 50) * GB);
        stats.UsersNearLimit.Should().Be(1, "应有 1 个用户接近限制（85%）");
        stats.UsersAtLimit.Should().Be(1, "应有 1 个用户达到限制（96%）");
        stats.UnlimitedStorageUsers.Should().Be(1, "应有 1 个无限存储用户");
        stats.UsersByRole.Should().ContainKey("User");
        stats.UsersByRole.Should().ContainKey("Admin");
    }

    /// <summary>
    /// 测试：获取系统配额统计 - 无用户应返回零值
    /// **Validates: Requirements 6.5**
    /// </summary>
    [Fact]
    public async Task GetSystemQuotaStatsAsync_NoUsers_ShouldReturnZeroStats()
    {
        // Act
        var stats = await _quotaService.GetSystemQuotaStatsAsync();

        // Assert
        stats.TotalUsers.Should().Be(0);
        stats.TotalStorageAllocated.Should().Be(0);
        stats.TotalStorageUsed.Should().Be(0);
        stats.UsersNearLimit.Should().Be(0);
        stats.UsersAtLimit.Should().Be(0);
        stats.UnlimitedStorageUsers.Should().Be(0);
    }

    #endregion

    #region 边界条件测试

    /// <summary>
    /// 测试：零字节文件上传应允许
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_ZeroByteFile_ShouldBeAllowed()
    {
        // Arrange
        var userId = "zero-byte-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageUsed);

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, 0);

        // Assert
        result.IsAllowed.Should().BeTrue("零字节文件应允许上传");
    }

    /// <summary>
    /// 测试：配额刚好用完应拒绝新上传
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task CheckStorageQuotaAsync_ExactlyFull_ShouldDenyNewUpload()
    {
        // Arrange
        var userId = "exactly-full-user";
        await CreateTestUserAsync(userId, UserRole.User, TestStorageLimit, TestStorageLimit); // 100% 使用

        // Act
        var result = await _quotaService.CheckStorageQuotaAsync(userId, 1); // 尝试上传 1 字节

        // Assert
        result.IsAllowed.Should().BeFalse("配额已满应拒绝新上传");
        result.AvailableSpace.Should().Be(0);
    }

    /// <summary>
    /// 测试：大文件上传检查
    /// **Validates: Requirements 5.1, 5.2**
    /// </summary>
    [Fact]
    public async Task PreCheckUploadAsync_VeryLargeFile_ShouldCheckCorrectly()
    {
        // Arrange
        var userId = "large-file-user";
        await CreateTestUserAsync(userId, UserRole.Admin, -1, 0, -1, true); // 无限存储
        var largeFileSize = 1000L * GB; // 1TB 文件

        // Act
        var result = await _quotaService.PreCheckUploadAsync(userId, largeFileSize);

        // Assert
        result.IsAllowed.Should().BeTrue("无限存储用户应允许上传大文件");
    }

    #endregion
}
