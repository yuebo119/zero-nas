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
/// QuotaService 属性测试
/// 使用属性基测试方法验证配额服务的通用正确性属性
/// **Validates: Requirements 4.7, 5.1, 5.2, 5.3, 5.4, 5.7, 5.8**
/// </summary>
public class QuotaServicePropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IRoleService _roleService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<QuotaService> _logger;
    private readonly QuotaService _quotaService;

    #region 常量定义

    // 存储单位常量
    private const long KB = 1024L;
    private const long MB = KB * 1024;
    private const long GB = MB * 1024;

    // 配额警告阈值
    private const double NearLimitThreshold = 0.80;     // 80%
    private const double AtLimitThreshold = 0.95;       // 95%

    #endregion

    public QuotaServicePropertyTests()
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
                StorageLimit = storageLimit ?? 100 * GB,
                StorageUsed = storageUsed ?? 0,
                SingleFileLimit = singleFileLimit ?? 2 * GB,
                UnlimitedStorage = unlimitedStorage
            };
            _dbContext.Set<UserQuota>().Add(quota);
            user.Quota = quota;
        }

        await _dbContext.SaveChangesAsync();
        return user;
    }

    /// <summary>
    /// 生成随机文件大小（1KB - 10GB）
    /// </summary>
    private static long GenerateRandomFileSize(Random random)
    {
        // 生成 1KB 到 10GB 之间的随机大小
        var minSize = 1 * KB;
        var maxSize = 10 * GB;
        return minSize + (long)(random.NextDouble() * (maxSize - minSize));
    }

    /// <summary>
    /// 生成随机存储配额（1GB - 1TB）
    /// </summary>
    private static long GenerateRandomStorageLimit(Random random)
    {
        var minLimit = 1 * GB;
        var maxLimit = 1024 * GB; // 1TB
        return minLimit + (long)(random.NextDouble() * (maxLimit - minLimit));
    }

    /// <summary>
    /// 生成随机单文件限制（100MB - 50GB）
    /// </summary>
    private static long GenerateRandomSingleFileLimit(Random random)
    {
        var minLimit = 100 * MB;
        var maxLimit = 50 * GB;
        return minLimit + (long)(random.NextDouble() * (maxLimit - minLimit));
    }

    /// <summary>
    /// 生成随机使用百分比（0% - 100%）
    /// </summary>
    private static double GenerateRandomUsagePercent(Random random)
    {
        return random.NextDouble() * 100;
    }

    #endregion

    #region Property 14: 无限存储标志正确性

    /// <summary>
    /// Property 14: 无限存储标志正确性 - 无限存储用户配额检查应始终允许
    /// **Validates: Requirements 4.7**
    /// 
    /// 属性：对于任意启用了无限存储标志的用户，配额检查应该始终返回允许，不受存储限制约束
    /// 使用 100 次迭代测试，每次使用随机文件大小
    /// </summary>
    [Fact]
    public async Task Property14_UnlimitedStorageFlag_ShouldAlwaysAllowUpload_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"unlimited-user-{i}";

            // 创建无限存储用户
            await CreateTestUserAsync(userId, UserRole.Admin, -1, 0, -1, true);

            // 生成随机文件大小（可能非常大）
            var fileSize = GenerateRandomFileSize(random) * (random.Next(1, 1000)); // 最大可达 10TB

            // Act - 检查存储配额
            var storageResult = await _quotaService.CheckStorageQuotaAsync(userId, fileSize);

            // Assert - 无限存储用户应始终允许
            storageResult.IsAllowed.Should().BeTrue(
                $"迭代 {i + 1}: 无限存储用户上传 {fileSize / GB}GB 文件应被允许");
            storageResult.AvailableSpace.Should().Be(long.MaxValue,
                $"迭代 {i + 1}: 无限存储用户的可用空间应为 long.MaxValue");

            // Act - 检查单文件限制
            var singleFileResult = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

            // Assert - 无限存储用户的单文件限制也应为无限
            singleFileResult.IsAllowed.Should().BeTrue(
                $"迭代 {i + 1}: 无限存储用户的单文件限制检查应始终允许");
            singleFileResult.MaxAllowedSize.Should().Be(long.MaxValue,
                $"迭代 {i + 1}: 无限存储用户的最大允许文件大小应为 long.MaxValue");
        }
    }

    /// <summary>
    /// Property 14: 无限存储标志正确性 - 有限存储用户应受配额限制
    /// **Validates: Requirements 4.7**
    /// 
    /// 属性：对于未启用无限存储标志的用户，配额检查应该正确执行限制
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property14_LimitedStorageFlag_ShouldEnforceQuota_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"limited-user-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var usagePercent = GenerateRandomUsagePercent(random);
            var storageUsed = (long)(storageLimit * usagePercent / 100);
            var storageAvailable = storageLimit - storageUsed;

            // 创建有限存储用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, 2 * GB, false);

            // 生成需要的空间（可能超过可用空间）
            var requiredSpace = (long)(storageAvailable * (0.5 + random.NextDouble())); // 50% - 150% 的可用空间

            // Act
            var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredSpace);

            // Assert - 根据是否有足够空间判断结果
            if (requiredSpace <= storageAvailable)
            {
                result.IsAllowed.Should().BeTrue(
                    $"迭代 {i + 1}: 需要 {requiredSpace / MB}MB，可用 {storageAvailable / MB}MB，应允许");
            }
            else
            {
                result.IsAllowed.Should().BeFalse(
                    $"迭代 {i + 1}: 需要 {requiredSpace / MB}MB，可用 {storageAvailable / MB}MB，应拒绝");
                result.ErrorCode.Should().Be("QUOTA_001");
            }
        }
    }

    #endregion

    #region Property 15: 上传预检查正确性

    /// <summary>
    /// Property 15: 上传预检查正确性 - 两个条件都满足时应允许
    /// **Validates: Requirements 5.1, 5.2**
    /// 
    /// 属性：对于任意用户和文件上传请求，预检查应该同时验证存储配额和单文件限制
    /// 只有两个条件都满足时才允许上传
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property15_PreCheckUpload_BothConditionsMet_ShouldAllow_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"precheck-both-ok-{i}";

            // 生成随机配额（确保有足够空间）
            var storageLimit = GenerateRandomStorageLimit(random);
            var singleFileLimit = GenerateRandomSingleFileLimit(random);
            var storageUsed = (long)(storageLimit * random.NextDouble() * 0.5); // 最多使用 50%
            var storageAvailable = storageLimit - storageUsed;

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, singleFileLimit, false);

            // 生成满足两个条件的文件大小
            var maxAllowedSize = Math.Min(storageAvailable, singleFileLimit);
            var fileSize = (long)(maxAllowedSize * random.NextDouble() * 0.9); // 最多 90% 的允许大小

            // Act
            var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

            // Assert - 两个条件都满足应允许
            result.IsAllowed.Should().BeTrue(
                $"迭代 {i + 1}: 文件大小 {fileSize / MB}MB 满足两个条件应允许");
        }
    }

    /// <summary>
    /// Property 15: 上传预检查正确性 - 单文件超限应拒绝
    /// **Validates: Requirements 5.2, 5.4**
    /// 
    /// 属性：当文件大小超过单文件限制时，预检查应该拒绝并返回正确的错误码
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property15_PreCheckUpload_SingleFileLimitExceeded_ShouldDeny_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"precheck-file-exceed-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var singleFileLimit = GenerateRandomSingleFileLimit(random);

            // 创建用户（有足够的存储空间）
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, 0, singleFileLimit, false);

            // 生成超过单文件限制的文件大小
            var fileSize = singleFileLimit + (long)(random.NextDouble() * singleFileLimit) + 1;

            // Act
            var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

            // Assert - 单文件超限应拒绝
            result.IsAllowed.Should().BeFalse(
                $"迭代 {i + 1}: 文件大小 {fileSize / MB}MB 超过限制 {singleFileLimit / MB}MB 应拒绝");
            result.ErrorCode.Should().Be("QUOTA_002",
                $"迭代 {i + 1}: 应返回单文件超限错误码 QUOTA_002");
            result.MaxAllowedSize.Should().Be(singleFileLimit,
                $"迭代 {i + 1}: 应返回正确的最大允许大小");
        }
    }

    /// <summary>
    /// Property 15: 上传预检查正确性 - 存储配额不足应拒绝
    /// **Validates: Requirements 5.1, 5.3**
    /// 
    /// 属性：当存储配额不足时，预检查应该拒绝并返回正确的错误码
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property15_PreCheckUpload_StorageQuotaExceeded_ShouldDeny_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"precheck-storage-exceed-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var singleFileLimit = storageLimit; // 单文件限制设为存储限制，确保不会先触发单文件限制
            var storageUsed = (long)(storageLimit * (0.9 + random.NextDouble() * 0.09)); // 90% - 99% 使用
            var storageAvailable = storageLimit - storageUsed;

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, singleFileLimit, false);

            // 生成超过可用空间的文件大小（但不超过单文件限制）
            var fileSize = storageAvailable + (long)(random.NextDouble() * storageAvailable) + 1;
            fileSize = Math.Min(fileSize, singleFileLimit); // 确保不超过单文件限制

            // Act
            var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

            // Assert - 存储配额不足应拒绝
            result.IsAllowed.Should().BeFalse(
                $"迭代 {i + 1}: 文件大小 {fileSize / MB}MB 超过可用空间 {storageAvailable / MB}MB 应拒绝");
            result.ErrorCode.Should().Be("QUOTA_001",
                $"迭代 {i + 1}: 应返回存储配额不足错误码 QUOTA_001");
        }
    }

    /// <summary>
    /// Property 15: 上传预检查正确性 - 单文件限制优先检查
    /// **Validates: Requirements 5.1, 5.2**
    /// 
    /// 属性：当两个条件都不满足时，应该先返回单文件限制错误
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property15_PreCheckUpload_SingleFileLimitCheckedFirst_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"precheck-priority-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var singleFileLimit = (long)(storageLimit * 0.1); // 单文件限制为存储限制的 10%
            var storageUsed = (long)(storageLimit * 0.95); // 95% 使用
            var storageAvailable = storageLimit - storageUsed;

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, singleFileLimit, false);

            // 生成同时超过两个限制的文件大小
            var fileSize = Math.Max(singleFileLimit, storageAvailable) * 2;

            // Act
            var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

            // Assert - 应该先返回单文件限制错误
            result.IsAllowed.Should().BeFalse(
                $"迭代 {i + 1}: 文件大小超过两个限制应拒绝");
            result.ErrorCode.Should().Be("QUOTA_002",
                $"迭代 {i + 1}: 应优先返回单文件限制错误码 QUOTA_002");
        }
    }

    #endregion


    #region Property 16: 配额错误响应完整性

    /// <summary>
    /// Property 16: 配额错误响应完整性 - 存储配额不足时应包含完整信息
    /// **Validates: Requirements 5.3**
    /// 
    /// 属性：对于任意配额检查失败的情况，存储配额不足时，错误响应应该包含当前使用量和剩余空间
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property16_StorageQuotaExceeded_ShouldIncludeCompleteInfo_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"error-storage-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var storageUsed = (long)(storageLimit * (0.5 + random.NextDouble() * 0.49)); // 50% - 99% 使用
            var storageAvailable = storageLimit - storageUsed;

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, storageLimit, false);

            // 生成超过可用空间的请求
            var requiredSpace = storageAvailable + (long)(random.NextDouble() * storageAvailable) + 1;

            // Act
            var result = await _quotaService.CheckStorageQuotaAsync(userId, requiredSpace);

            // Assert - 错误响应应包含完整信息
            result.IsAllowed.Should().BeFalse();
            result.ErrorCode.Should().Be("QUOTA_001");
            result.RequiredSpace.Should().Be(requiredSpace,
                $"迭代 {i + 1}: 应返回请求的空间大小");
            result.AvailableSpace.Should().Be(storageAvailable,
                $"迭代 {i + 1}: 应返回可用空间大小");
            result.ErrorMessage.Should().NotBeNullOrEmpty(
                $"迭代 {i + 1}: 应包含错误消息");
        }
    }

    /// <summary>
    /// Property 16: 配额错误响应完整性 - 单文件过大时应包含最大允许大小
    /// **Validates: Requirements 5.4**
    /// 
    /// 属性：对于任意配额检查失败的情况，单文件过大时，错误响应应该包含允许的最大文件大小
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property16_SingleFileLimitExceeded_ShouldIncludeMaxAllowedSize_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"error-file-{i}";

            // 生成随机单文件限制
            var singleFileLimit = GenerateRandomSingleFileLimit(random);

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, 1000 * GB, 0, singleFileLimit, false);

            // 生成超过单文件限制的文件大小
            var fileSize = singleFileLimit + (long)(random.NextDouble() * singleFileLimit) + 1;

            // Act
            var result = await _quotaService.CheckSingleFileLimitAsync(userId, fileSize);

            // Assert - 错误响应应包含最大允许大小
            result.IsAllowed.Should().BeFalse();
            result.ErrorCode.Should().Be("QUOTA_002");
            result.MaxAllowedSize.Should().Be(singleFileLimit,
                $"迭代 {i + 1}: 应返回最大允许文件大小 {singleFileLimit / MB}MB");
            result.ErrorMessage.Should().NotBeNullOrEmpty(
                $"迭代 {i + 1}: 应包含错误消息");
        }
    }

    /// <summary>
    /// Property 16: 配额错误响应完整性 - 允许时应返回正确的可用信息
    /// **Validates: Requirements 5.1, 5.2**
    /// 
    /// 属性：当配额检查通过时，响应应该包含正确的可用空间和最大文件大小信息
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property16_QuotaCheckAllowed_ShouldIncludeAvailableInfo_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"allowed-info-{i}";

            // 生成随机配额
            var storageLimit = GenerateRandomStorageLimit(random);
            var singleFileLimit = GenerateRandomSingleFileLimit(random);
            var storageUsed = (long)(storageLimit * random.NextDouble() * 0.5); // 最多 50% 使用
            var storageAvailable = storageLimit - storageUsed;

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, singleFileLimit, false);

            // 生成满足条件的文件大小
            var maxAllowed = Math.Min(storageAvailable, singleFileLimit);
            var fileSize = (long)(maxAllowed * random.NextDouble() * 0.9);

            // Act
            var result = await _quotaService.PreCheckUploadAsync(userId, fileSize);

            // Assert - 允许时应返回正确信息
            result.IsAllowed.Should().BeTrue();
            result.ErrorCode.Should().BeNull();
            result.ErrorMessage.Should().BeNull();
            result.AvailableSpace.Should().Be(storageAvailable,
                $"迭代 {i + 1}: 应返回正确的可用空间");
            result.MaxAllowedSize.Should().Be(singleFileLimit,
                $"迭代 {i + 1}: 应返回正确的最大文件大小");
        }
    }

    #endregion

    #region Property 18: 配额警告阈值正确性

    /// <summary>
    /// Property 18: 配额警告阈值正确性 - 80% 阈值
    /// **Validates: Requirements 5.7**
    /// 
    /// 属性：当使用量达到 80% 时，应该触发警告通知
    /// 使用 100 次迭代测试，测试 80% 附近的边界情况
    /// </summary>
    [Fact]
    public async Task Property18_QuotaWarning_80PercentThreshold_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"warning-80-{i}";

            // 生成随机存储限制
            var storageLimit = GenerateRandomStorageLimit(random);

            // 生成 75% - 85% 之间的使用率
            var usagePercent = 75 + random.NextDouble() * 10;
            var storageUsed = (long)(storageLimit * usagePercent / 100);

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, 2 * GB, false);

            // Act
            var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

            // Assert - 根据使用率判断警告状态
            if (usagePercent >= NearLimitThreshold * 100 && usagePercent < AtLimitThreshold * 100)
            {
                isNearLimit.Should().BeTrue(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率应触发接近限制警告");
                isAtLimit.Should().BeFalse(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率不应触发达到限制警告");
            }
            else if (usagePercent < NearLimitThreshold * 100)
            {
                isNearLimit.Should().BeFalse(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率不应触发接近限制警告");
                isAtLimit.Should().BeFalse(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率不应触发达到限制警告");
            }
        }
    }

    /// <summary>
    /// Property 18: 配额警告阈值正确性 - 95% 阈值
    /// **Validates: Requirements 5.8**
    /// 
    /// 属性：当使用量达到 95% 时，应该触发紧急通知
    /// 使用 100 次迭代测试，测试 95% 附近的边界情况
    /// </summary>
    [Fact]
    public async Task Property18_QuotaWarning_95PercentThreshold_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"warning-95-{i}";

            // 生成随机存储限制
            var storageLimit = GenerateRandomStorageLimit(random);

            // 生成 90% - 100% 之间的使用率
            var usagePercent = 90 + random.NextDouble() * 10;
            var storageUsed = (long)(storageLimit * usagePercent / 100);
            storageUsed = Math.Min(storageUsed, storageLimit); // 确保不超过限制

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, 2 * GB, false);

            // Act
            var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

            // Assert - 根据使用率判断警告状态
            if (usagePercent >= AtLimitThreshold * 100)
            {
                isAtLimit.Should().BeTrue(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率应触发达到限制警告");
                isNearLimit.Should().BeFalse(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率不应同时触发接近限制警告");
            }
            else if (usagePercent >= NearLimitThreshold * 100)
            {
                isNearLimit.Should().BeTrue(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率应触发接近限制警告");
                isAtLimit.Should().BeFalse(
                    $"迭代 {i + 1}: {usagePercent:F1}% 使用率不应触发达到限制警告");
            }
        }
    }

    /// <summary>
    /// Property 18: 配额警告阈值正确性 - 无限存储用户不触发警告
    /// **Validates: Requirements 4.7, 5.7, 5.8**
    /// 
    /// 属性：无限存储用户无论使用多少空间都不应触发警告
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property18_QuotaWarning_UnlimitedStorage_NeverTriggers_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"warning-unlimited-{i}";

            // 生成随机使用量（可能非常大）
            var storageUsed = (long)(random.NextDouble() * 10000 * GB); // 最大 10TB

            // 创建无限存储用户
            await CreateTestUserAsync(userId, UserRole.Admin, -1, storageUsed, -1, true);

            // Act
            var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

            // Assert - 无限存储用户不应触发任何警告
            isNearLimit.Should().BeFalse(
                $"迭代 {i + 1}: 无限存储用户（已用 {storageUsed / GB}GB）不应触发接近限制警告");
            isAtLimit.Should().BeFalse(
                $"迭代 {i + 1}: 无限存储用户（已用 {storageUsed / GB}GB）不应触发达到限制警告");
        }
    }

    /// <summary>
    /// Property 18: 配额警告阈值正确性 - 全范围使用率测试
    /// **Validates: Requirements 5.7, 5.8**
    /// 
    /// 属性：对于任意使用率，警告状态应该正确反映阈值
    /// 使用 100 次迭代测试，覆盖 0% - 100% 的使用率
    /// </summary>
    [Fact]
    public async Task Property18_QuotaWarning_FullRangeUsage_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"warning-range-{i}";

            // 生成随机存储限制
            var storageLimit = GenerateRandomStorageLimit(random);

            // 生成 0% - 100% 之间的随机使用率
            var usagePercent = random.NextDouble() * 100;
            var storageUsed = (long)(storageLimit * usagePercent / 100);

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, storageLimit, storageUsed, 2 * GB, false);

            // Act
            var (isNearLimit, isAtLimit) = await _quotaService.CheckUserQuotaWarningAsync(userId);

            // Assert - 验证警告状态与使用率的关系
            var expectedAtLimit = usagePercent >= AtLimitThreshold * 100;
            var expectedNearLimit = !expectedAtLimit && usagePercent >= NearLimitThreshold * 100;

            isAtLimit.Should().Be(expectedAtLimit,
                $"迭代 {i + 1}: {usagePercent:F1}% 使用率的达到限制状态应为 {expectedAtLimit}");
            isNearLimit.Should().Be(expectedNearLimit,
                $"迭代 {i + 1}: {usagePercent:F1}% 使用率的接近限制状态应为 {expectedNearLimit}");
        }
    }

    #endregion

    #region 配额消费和释放属性测试

    /// <summary>
    /// 配额消费和释放属性测试 - 消费后使用量应正确增加
    /// **Validates: Requirements 5.1**
    /// 
    /// 属性：对于任意消费操作，消费后的使用量应该等于原使用量加上消费量
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property_ConsumeStorage_ShouldIncreaseUsedCorrectly_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"consume-{i}";

            // 生成随机初始使用量
            var initialUsed = (long)(random.NextDouble() * 50 * GB);

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, 100 * GB, initialUsed, 2 * GB, false);

            // 生成随机消费量
            var consumeAmount = (long)(random.NextDouble() * 10 * GB);

            // Act
            await _quotaService.ConsumeStorageAsync(userId, consumeAmount);

            // Assert
            var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
            quota.StorageUsed.Should().Be(initialUsed + consumeAmount,
                $"迭代 {i + 1}: 消费后使用量应为 {initialUsed + consumeAmount}");
        }
    }

    /// <summary>
    /// 配额消费和释放属性测试 - 释放后使用量应正确减少
    /// **Validates: Requirements 5.1**
    /// 
    /// 属性：对于任意释放操作，释放后的使用量应该等于原使用量减去释放量（不低于零）
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property_ReleaseStorage_ShouldDecreaseUsedCorrectly_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"release-{i}";

            // 生成随机初始使用量
            var initialUsed = (long)(random.NextDouble() * 50 * GB) + 10 * GB; // 至少 10GB

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, 100 * GB, initialUsed, 2 * GB, false);

            // 生成随机释放量（可能超过初始使用量）
            var releaseAmount = (long)(random.NextDouble() * 60 * GB);

            // Act
            await _quotaService.ReleaseStorageAsync(userId, releaseAmount);

            // Assert
            var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
            var expectedUsed = Math.Max(0, initialUsed - releaseAmount);
            quota.StorageUsed.Should().Be(expectedUsed,
                $"迭代 {i + 1}: 释放后使用量应为 {expectedUsed}（不低于零）");
        }
    }

    /// <summary>
    /// 配额消费和释放属性测试 - 消费和释放的净效果
    /// **Validates: Requirements 5.1**
    /// 
    /// 属性：对于一系列消费和释放操作，最终使用量应该等于初始使用量加上净消费量
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property_ConsumeAndRelease_NetEffect_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID
            var userId = $"net-effect-{i}";

            // 生成随机初始使用量
            var initialUsed = (long)(random.NextDouble() * 30 * GB) + 20 * GB; // 20-50GB

            // 创建用户
            await CreateTestUserAsync(userId, UserRole.User, 100 * GB, initialUsed, 2 * GB, false);

            // 执行多次消费和释放操作
            var netChange = 0L;
            var operationCount = random.Next(3, 10);

            for (int j = 0; j < operationCount; j++)
            {
                var amount = (long)(random.NextDouble() * 5 * GB);
                if (random.Next(2) == 0)
                {
                    // 消费
                    await _quotaService.ConsumeStorageAsync(userId, amount);
                    netChange += amount;
                }
                else
                {
                    // 释放
                    await _quotaService.ReleaseStorageAsync(userId, amount);
                    netChange -= amount;
                }
            }

            // Assert
            var quota = await _dbContext.Set<UserQuota>().FirstAsync(q => q.UserId == userId);
            var expectedUsed = Math.Max(0, initialUsed + netChange);
            quota.StorageUsed.Should().Be(expectedUsed,
                $"迭代 {i + 1}: 经过 {operationCount} 次操作后，使用量应为 {expectedUsed}");
        }
    }

    #endregion
}
