using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Services;

/// <summary>
/// QuotaService 单元测试
/// </summary>
public class QuotaServiceTests
{
    private readonly Mock<IUserRepository> _userRepoMock = new();
    private readonly Mock<IQuotaRepository> _quotaRepoMock = new();
    private readonly Mock<IFileRepository> _fileRepoMock = new();
    private readonly Mock<IRoleService> _roleServiceMock = new();
    private readonly Mock<INotificationService> _notificationMock = new();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());
    private readonly Mock<ILogger<QuotaService>> _loggerMock = new();

    private QuotaService CreateService() => new(
        _userRepoMock.Object,
        _quotaRepoMock.Object,
        _fileRepoMock.Object,
        _roleServiceMock.Object,
        _notificationMock.Object,
        _cache,
        _loggerMock.Object);

    [Fact]
    public async Task GetUserQuotaAsync_ReturnsQuota()
    {
        // Arrange
        var userId = "user1";
        var user = new User
        {
            Id = userId,
            Username = "testuser",
            Email = "test@test.com",
            PasswordHash = "hash",
            Quota = new UserQuota
            {
                UserId = userId,
                StorageLimit = 1_073_741_824, // 1GB
                StorageUsed = 536_870_912     // 512MB
            }
        };
        _userRepoMock.Setup(r => r.GetByIdWithQuotaAsync(userId)).ReturnsAsync(user);
        _roleServiceMock.Setup(r => r.GetRoleQuotaDefaultsAsync(It.IsAny<UserRole>()))
            .ReturnsAsync(new RoleQuotaDefaults(1_073_741_824L, -1L, null, false));

        var service = CreateService();

        // Act
        var result = await service.GetUserQuotaAsync(userId);

        // Assert
        result.Should().NotBeNull();
        result.StorageUsed.Should().Be(536_870_912);
        result.StorageLimit.Should().Be(1_073_741_824);
        result.UsagePercent.Should().BeApproximately(50.0, 0.1);
    }

    [Fact]
    public async Task CheckAndNotifyQuotaWarningsAsync_SendsWarningWhenNearLimit()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "user1",
                Username = "nearuser",
                Email = "near@test.com",
                PasswordHash = "hash",
                IsActive = true,
                Quota = new UserQuota
                {
                    UserId = "user1",
                    StorageLimit = 1_000_000_000,
                    StorageUsed = 850_000_000 // 85%
                }
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveWithQuotaAsync()).ReturnsAsync(users);

        var service = CreateService();

        // Act
        await service.CheckAndNotifyQuotaWarningsAsync();

        // Assert — user notification sent with Warning level
        _notificationMock.Verify(
            n => n.NotifyUserAsync("user1", It.IsAny<string>(), It.IsAny<string>(), NotificationLevel.Warning),
            Times.Once);
    }

    [Fact]
    public async Task CheckAndNotifyQuotaWarningsAsync_SendsCriticalWhenAtLimit()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "user2",
                Username = "crituser",
                Email = "crit@test.com",
                PasswordHash = "hash",
                IsActive = true,
                Quota = new UserQuota
                {
                    UserId = "user2",
                    StorageLimit = 1_000_000_000,
                    StorageUsed = 960_000_000 // 96%
                }
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveWithQuotaAsync()).ReturnsAsync(users);

        var service = CreateService();

        // Act
        await service.CheckAndNotifyQuotaWarningsAsync();

        // Assert — user gets Error, admins get Error
        _notificationMock.Verify(
            n => n.NotifyUserAsync("user2", It.IsAny<string>(), It.IsAny<string>(), NotificationLevel.Error),
            Times.Once);
        _notificationMock.Verify(
            n => n.NotifyAdminsAsync(It.IsAny<string>(), It.IsAny<string>(), NotificationLevel.Error),
            Times.Once);
    }

    [Fact]
    public async Task CheckAndNotifyQuotaWarningsAsync_SkipsUnlimitedUsers()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "admin1",
                Username = "admin",
                Email = "admin@test.com",
                PasswordHash = "hash",
                IsActive = true,
                Quota = new UserQuota
                {
                    UserId = "admin1",
                    UnlimitedStorage = true,
                    StorageLimit = 0,
                    StorageUsed = 999_999_999
                }
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveWithQuotaAsync()).ReturnsAsync(users);

        var service = CreateService();

        // Act
        await service.CheckAndNotifyQuotaWarningsAsync();

        // Assert — no notifications sent
        _notificationMock.Verify(
            n => n.NotifyUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotificationLevel>()),
            Times.Never);
    }
}
