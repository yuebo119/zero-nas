using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Jobs;

namespace Nexus.Tests.Jobs;

/// <summary>
/// QuotaWarningJob 单元测试
/// </summary>
public class QuotaWarningJobTests
{
    private readonly Mock<IQuotaService> _quotaServiceMock = new();
    private readonly Mock<IUserRepository> _userRepoMock = new();
    private readonly Mock<IAuditService> _auditServiceMock = new();
    private readonly Mock<INotificationService> _notificationMock = new();
    private readonly Mock<ILogger<QuotaWarningJob>> _loggerMock = new();

    private QuotaWarningJob CreateJob() => new(
        _quotaServiceMock.Object,
        _userRepoMock.Object,
        _auditServiceMock.Object,
        _notificationMock.Object,
        _loggerMock.Object);

    [Fact]
    public async Task ExecuteAsync_WhenUserAt85Percent_SendsWarning()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "u1", Username = "testuser", Email = "t@t.com", PasswordHash = "h", IsActive = true
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveUsersAsync()).ReturnsAsync(users);
        _quotaServiceMock.Setup(q => q.GetUserQuotaAsync("u1")).ReturnsAsync(new UserQuotaDto(
            "u1", 1_000_000_000, 850_000_000, 150_000_000, 85.0, -1, null, false, null));

        var job = CreateJob();

        // Act
        await job.ExecuteAsync();

        // Assert — warning sent to user, NOT critical
        _notificationMock.Verify(
            n => n.NotifyUserAsync("u1", It.IsAny<string>(), It.Is<string>(m => m.Contains("85.0%")), NotificationLevel.Warning),
            Times.Once);
        _notificationMock.Verify(
            n => n.NotifyAdminsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotificationLevel>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUserAt96Percent_SendsCriticalToUserAndAdmins()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "u2", Username = "crituser", Email = "c@t.com", PasswordHash = "h", IsActive = true
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveUsersAsync()).ReturnsAsync(users);
        _quotaServiceMock.Setup(q => q.GetUserQuotaAsync("u2")).ReturnsAsync(new UserQuotaDto(
            "u2", 1_000_000_000, 960_000_000, 40_000_000, 96.0, -1, null, false, null));

        var job = CreateJob();

        // Act
        await job.ExecuteAsync();

        // Assert — critical to user + admins
        _notificationMock.Verify(
            n => n.NotifyUserAsync("u2", It.IsAny<string>(), It.IsAny<string>(), NotificationLevel.Error),
            Times.Once);
        _notificationMock.Verify(
            n => n.NotifyAdminsAsync(It.IsAny<string>(), It.IsAny<string>(), NotificationLevel.Error),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUserUnlimited_SkipsNotification()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "u3", Username = "admin", Email = "a@t.com", PasswordHash = "h", IsActive = true
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveUsersAsync()).ReturnsAsync(users);
        _quotaServiceMock.Setup(q => q.GetUserQuotaAsync("u3")).ReturnsAsync(new UserQuotaDto(
            "u3", -1, 999_999_999, long.MaxValue, 0, -1, null, true, null));

        var job = CreateJob();

        // Act
        await job.ExecuteAsync();

        // Assert — no notifications
        _notificationMock.Verify(
            n => n.NotifyUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotificationLevel>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUserAt50Percent_NoNotification()
    {
        // Arrange
        var users = new List<User>
        {
            new()
            {
                Id = "u4", Username = "safeuser", Email = "s@t.com", PasswordHash = "h", IsActive = true
            }
        };
        _userRepoMock.Setup(r => r.GetAllActiveUsersAsync()).ReturnsAsync(users);
        _quotaServiceMock.Setup(q => q.GetUserQuotaAsync("u4")).ReturnsAsync(new UserQuotaDto(
            "u4", 1_000_000_000, 500_000_000, 500_000_000, 50.0, -1, null, false, null));

        var job = CreateJob();

        // Act
        await job.ExecuteAsync();

        // Assert — no notifications for normal usage
        _notificationMock.Verify(
            n => n.NotifyUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotificationLevel>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoActiveUsers_CompletesWithoutError()
    {
        // Arrange
        _userRepoMock.Setup(r => r.GetAllActiveUsersAsync()).ReturnsAsync(new List<User>());

        var job = CreateJob();

        // Act & Assert — should complete without throwing
        await job.Invoking(j => j.ExecuteAsync()).Should().NotThrowAsync();
    }
}
