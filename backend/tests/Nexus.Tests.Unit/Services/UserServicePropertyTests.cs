using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using System.Security.Claims;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 用户服务属性测试
/// 验证用户权限隔离和存储配额限制
/// **Validates: Requirements 11.4, 11.6**
/// </summary>
public class UserServicePropertyTests
{
    private readonly IUserRepository _userRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<UserService> _logger;

    public UserServicePropertyTests()
    {
        _userRepository = Substitute.For<IUserRepository>();
        _fileRepository = Substitute.For<IFileRepository>();
        _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        _logger = Substitute.For<ILogger<UserService>>();
    }

    #region Property 18: 用户权限隔离

    /// <summary>
    /// Property 18: 用户权限隔离 - 普通用户不能访问其他用户的资源
    /// **Validates: Requirements 11.6**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UserPermissionIsolation_DifferentUsers_CannotAccessEachOther()
    {

        for (int i = 0; i < 100; i++)
        {
            // 生成两个不同的用户 ID
            var userIdA = $"user-a-{Guid.NewGuid():N}";
            var userIdB = $"user-b-{Guid.NewGuid():N}";

            // 创建普通用户 A
            var normalUserA = new User
            {
                Id = userIdA,
                Username = $"user_a_{i}",
                Email = $"usera{i}@test.com",
                Role = UserRole.User,
                IsActive = true
            };

            // 设置 Mock
            _userRepository.GetByIdAsync(userIdA).Returns(normalUserA);

            var service = CreateUserService();

            // 验证：普通用户 A 不能访问用户 B 的资源
            var hasAccess = await service.HasAccessToResourceAsync(userIdA, userIdB);

            // 普通用户不应该能访问其他用户的资源
            hasAccess.Should().BeFalse(
                $"迭代 {i + 1}: 普通用户 {userIdA} 不应能访问用户 {userIdB} 的资源");
        }
    }

    /// <summary>
    /// Property 18: 用户权限隔离 - 用户可以访问自己的资源
    /// **Validates: Requirements 11.6**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UserPermissionIsolation_SameUser_CanAccessOwnResources()
    {
        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";

            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                IsActive = true
            };

            _userRepository.GetByIdAsync(userId).Returns(user);

            var service = CreateUserService();

            // 用户应该能访问自己的资源
            var hasAccess = await service.HasAccessToResourceAsync(userId, userId);

            hasAccess.Should().BeTrue(
                $"迭代 {i + 1}: 用户 {userId} 应能访问自己的资源");
        }
    }

    /// <summary>
    /// Property 18: 用户权限隔离 - 管理员可以访问任何用户的资源
    /// **Validates: Requirements 11.6**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UserPermissionIsolation_Admin_CanAccessAnyResource()
    {
        for (int i = 0; i < 100; i++)
        {
            var adminId = $"admin-{Guid.NewGuid():N}";
            var resourceOwnerId = $"owner-{Guid.NewGuid():N}";

            // 创建管理员用户
            var adminUser = new User
            {
                Id = adminId,
                Username = $"admin_{i}",
                Email = $"admin{i}@test.com",
                Role = UserRole.Admin,
                IsActive = true
            };

            _userRepository.GetByIdAsync(adminId).Returns(adminUser);

            var service = CreateUserService();

            // 管理员应该能访问任何资源
            var hasAccess = await service.HasAccessToResourceAsync(adminId, resourceOwnerId);

            hasAccess.Should().BeTrue(
                $"迭代 {i + 1}: 管理员 {adminId} 应能访问用户 {resourceOwnerId} 的资源");
        }
    }

    /// <summary>
    /// Property 18: 用户权限隔离 - 随机用户对组合测试
    /// **Validates: Requirements 11.6**
    /// </summary>
    [Theory]
    [InlineData(UserRole.User, UserRole.User, false)]   // 普通用户不能访问其他普通用户
    [InlineData(UserRole.User, UserRole.Admin, false)]  // 普通用户不能访问管理员
    [InlineData(UserRole.Admin, UserRole.User, true)]   // 管理员可以访问普通用户
    [InlineData(UserRole.Admin, UserRole.Admin, true)]  // 管理员可以访问其他管理员
    public async Task UserPermissionIsolation_RoleCombinations(
        UserRole accessorRole, 
        UserRole ownerRole, 
        bool expectedAccess)
    {
        var accessorId = $"accessor-{Guid.NewGuid():N}";
        var ownerId = $"owner-{Guid.NewGuid():N}";

        var accessor = new User
        {
            Id = accessorId,
            Username = "accessor",
            Email = "accessor@test.com",
            Role = accessorRole,
            IsActive = true
        };

        _userRepository.GetByIdAsync(accessorId).Returns(accessor);

        var service = CreateUserService();

        var hasAccess = await service.HasAccessToResourceAsync(accessorId, ownerId);

        hasAccess.Should().Be(expectedAccess,
            $"{accessorRole} 访问 {ownerRole} 的资源应该返回 {expectedAccess}");
    }

    #endregion

    #region Property 19: 存储配额限制

    /// <summary>
    /// Property 19: 存储配额限制 - 超过配额时拒绝上传
    /// **Validates: Requirements 11.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task StorageQuotaLimit_ExceededQuota_RejectsUpload()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var quotaMB = random.Next(1, 1000);
            var extraMB = random.Next(1, 100);

            var quota = (long)quotaMB * 1024 * 1024;
            var extraBytes = (long)extraMB * 1024 * 1024;

            // 创建已用完配额的用户
            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                StorageQuota = quota,
                StorageUsed = quota, // 已用完配额
                IsActive = true
            };

            _userRepository.GetByIdAsync(userId).Returns(user);

            var service = CreateUserService();

            // 尝试消费额外存储空间应该抛出异常
            var act = async () => await service.ConsumeStorageAsync(userId, extraBytes);

            await act.Should().ThrowAsync<StorageQuotaExceededException>(
                $"迭代 {i + 1}: 配额已满时应拒绝上传");
        }
    }

    /// <summary>
    /// Property 19: 存储配额限制 - 有足够空间时允许上传
    /// **Validates: Requirements 11.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task StorageQuotaLimit_SufficientSpace_AllowsUpload()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var quotaMB = random.Next(100, 1000);
            var usedPercent = random.Next(1, 50); // 使用 1-50%
            var requestMB = random.Next(1, 10);

            var quota = (long)quotaMB * 1024 * 1024;
            var used = quota * usedPercent / 100;
            var requestBytes = (long)requestMB * 1024 * 1024;
            var available = quota - used;

            // 确保请求大小小于可用空间
            if (requestBytes >= available)
            {
                requestBytes = available / 2;
            }

            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                StorageQuota = quota,
                StorageUsed = used,
                IsActive = true
            };

            _userRepository.GetByIdAsync(userId).Returns(user);
            _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

            var service = CreateUserService();

            // 有足够空间时应该允许上传
            var act = async () => await service.ConsumeStorageAsync(userId, requestBytes);

            await act.Should().NotThrowAsync(
                $"迭代 {i + 1}: 有足够空间时应允许上传");
        }
    }

    /// <summary>
    /// Property 19: 存储配额限制 - 配额检查返回正确的可用空间
    /// **Validates: Requirements 11.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task StorageQuotaCheck_ReturnsCorrectAvailableSpace()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var quotaMB = random.Next(1, 1000);
            var usedPercent = random.Next(0, 100);

            var quota = (long)quotaMB * 1024 * 1024;
            var used = quota * usedPercent / 100;
            var expectedAvailable = Math.Max(0, quota - used);

            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                StorageQuota = quota,
                StorageUsed = used,
                IsActive = true
            };

            _userRepository.GetByIdAsync(userId).Returns(user);

            var service = CreateUserService();

            var result = await service.CheckStorageQuotaAsync(userId);

            // 验证可用空间计算正确
            result.AvailableSpace.Should().Be(expectedAvailable,
                $"迭代 {i + 1}: 可用空间应为 {expectedAvailable}");
            result.StorageQuota.Should().Be(quota,
                $"迭代 {i + 1}: 配额应为 {quota}");
            result.StorageUsed.Should().Be(used,
                $"迭代 {i + 1}: 已用空间应为 {used}");
        }
    }

    /// <summary>
    /// Property 19: 存储配额限制 - 释放存储空间后可用空间增加
    /// **Validates: Requirements 11.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task StorageRelease_IncreasesAvailableSpace()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var quotaMB = random.Next(100, 1000);
            var usedPercent = random.Next(50, 100);
            var releaseMB = random.Next(1, 25);

            var quota = (long)quotaMB * 1024 * 1024;
            var used = quota * usedPercent / 100;
            var releaseBytes = (long)releaseMB * 1024 * 1024;

            // 确保释放量不超过已用量
            if (releaseBytes > used)
            {
                releaseBytes = used / 2;
            }

            var expectedNewUsed = Math.Max(0, used - releaseBytes);

            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                StorageQuota = quota,
                StorageUsed = used,
                IsActive = true
            };

            User? updatedUser = null;
            _userRepository.GetByIdAsync(userId).Returns(user);
            _userRepository.UpdateAsync(Arg.Do<User>(u => updatedUser = u)).Returns(Task.CompletedTask);

            var service = CreateUserService();

            await service.ReleaseStorageAsync(userId, releaseBytes);

            // 验证存储使用量正确减少
            updatedUser.Should().NotBeNull($"迭代 {i + 1}: 用户应被更新");
            updatedUser!.StorageUsed.Should().Be(expectedNewUsed,
                $"迭代 {i + 1}: 释放后已用空间应为 {expectedNewUsed}");
        }
    }

    /// <summary>
    /// Property 19: 存储配额限制 - 边界条件测试
    /// **Validates: Requirements 11.4**
    /// </summary>
    [Theory]
    [InlineData(1024 * 1024 * 100, 0, 1024 * 1024, true)]           // 空用户，请求 1MB
    [InlineData(1024 * 1024 * 100, 1024 * 1024 * 99, 1024 * 1024, true)]  // 剩余 1MB，请求 1MB
    [InlineData(1024 * 1024 * 100, 1024 * 1024 * 100, 1, false)]    // 已满，请求 1 字节
    [InlineData(1024 * 1024 * 100, 1024 * 1024 * 99, 1024 * 1024 + 1, false)] // 剩余 1MB，请求 1MB+1
    public async Task StorageQuotaLimit_BoundaryConditions(
        long quota, 
        long used, 
        long requestBytes, 
        bool shouldSucceed)
    {
        var userId = $"user-{Guid.NewGuid():N}";

        var user = new User
        {
            Id = userId,
            Username = "testuser",
            Email = "test@test.com",
            Role = UserRole.User,
            StorageQuota = quota,
            StorageUsed = used,
            IsActive = true
        };

        _userRepository.GetByIdAsync(userId).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var service = CreateUserService();

        var act = async () => await service.ConsumeStorageAsync(userId, requestBytes);

        if (shouldSucceed)
        {
            await act.Should().NotThrowAsync(
                $"配额 {quota}, 已用 {used}, 请求 {requestBytes} 应成功");
        }
        else
        {
            await act.Should().ThrowAsync<StorageQuotaExceededException>(
                $"配额 {quota}, 已用 {used}, 请求 {requestBytes} 应失败");
        }
    }

    /// <summary>
    /// Property 19: 存储配额限制 - HasSufficientStorage 方法测试
    /// **Validates: Requirements 11.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task HasSufficientStorage_ReturnsCorrectResult()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var quotaMB = random.Next(100, 1000);
            var usedPercent = random.Next(0, 100);
            var requestMB = random.Next(1, 200);

            var quota = (long)quotaMB * 1024 * 1024;
            var used = quota * usedPercent / 100;
            var requestBytes = (long)requestMB * 1024 * 1024;
            var available = quota - used;
            var expectedResult = available >= requestBytes;

            var user = new User
            {
                Id = userId,
                Username = $"user_{i}",
                Email = $"user{i}@test.com",
                Role = UserRole.User,
                StorageQuota = quota,
                StorageUsed = used,
                IsActive = true
            };

            _userRepository.GetByIdAsync(userId).Returns(user);

            var service = CreateUserService();

            var result = await service.HasSufficientStorageAsync(userId, requestBytes);

            result.Should().Be(expectedResult,
                $"迭代 {i + 1}: 可用 {available}, 请求 {requestBytes}, 应返回 {expectedResult}");
        }
    }

    #endregion

    #region 辅助方法

    private UserService CreateUserService()
    {
        var auditService = Substitute.For<IAuditService>();
        var dataCleaner = Substitute.For<IUserDataCleaner>();
        dataCleaner.DeleteAllUserDataAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(0));
        return new UserService(
            _userRepository,
            _fileRepository,
            _httpContextAccessor,
            auditService,
            dataCleaner,
            _logger);
    }

    private void SetupCurrentUser(string userId, string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        _httpContextAccessor.HttpContext.Returns(httpContext);
    }

    #endregion
}
