using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Nexus.API.Hubs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Tests.Unit.Hubs;

/// <summary>
/// 站内通知持久化测试（P2-12 锁定测试）
///
/// 覆盖：用户通知与广播通知落库（UserId 归属正确）、
/// 落库失败不影响 SignalR 实时推送。
/// </summary>
public class NotificationPersistenceTests
{
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationPersistenceTests()
    {
        _hubContext = Substitute.For<IHubContext<NotificationHub>>();
        _logger = Substitute.For<ILogger<NotificationService>>();

        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);
        mockClients.All.Returns(mockClientProxy);
    }

    [Fact]
    public async Task NotifyUserAsync_ShouldPersistWithUserId()
    {
        var repository = new FakeNotificationRepository();
        var service = new NotificationService(_hubContext, _logger, repository);

        await service.NotifyUserAsync("user-42", "标题", "内容", NotificationLevel.Warning);

        var saved = repository.Created.Should().ContainSingle().Subject;
        saved.UserId.Should().Be("user-42");
        saved.Title.Should().Be("标题");
        saved.Message.Should().Be("内容");
        saved.Level.Should().Be("Warning");
        saved.IsRead.Should().BeFalse();
    }

    [Fact]
    public async Task BroadcastAsync_ShouldPersistWithNullUserId()
    {
        var repository = new FakeNotificationRepository();
        var service = new NotificationService(_hubContext, _logger, repository);

        await service.BroadcastAsync("系统维护", "今晚升级", NotificationLevel.Info);

        var saved = repository.Created.Should().ContainSingle().Subject;
        saved.UserId.Should().BeNull("广播通知 UserId 为 null，所有用户可见");
        saved.Title.Should().Be("系统维护");
    }

    [Fact]
    public async Task NotifyAdminsAsync_ShouldPersistBroadcast()
    {
        var repository = new FakeNotificationRepository();
        var service = new NotificationService(_hubContext, _logger, repository);

        await service.NotifyAdminsAsync("安全告警", "多次登录失败", NotificationLevel.Error);

        repository.Created.Should().ContainSingle().Which.UserId.Should().BeNull();
    }

    [Fact]
    public async Task NotifyUserAsync_WhenRepositoryFails_ShouldStillPush()
    {
        var repository = new ThrowingNotificationRepository();
        var service = new NotificationService(_hubContext, _logger, repository);

        // 落库失败不得抛异常阻断实时推送
        var act = async () => await service.NotifyUserAsync("user-1", "标题", "内容");
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task NotifyUserAsync_WithoutRepository_ShouldStillPush()
    {
        // 兼容旧构造（无仓储参数）：只推送不落库
        var service = new NotificationService(_hubContext, _logger);

        var act = async () => await service.NotifyUserAsync("user-1", "标题", "内容");
        await act.Should().NotThrowAsync();
    }
}

/// <summary>
/// 内存版通知仓储（测试用）
/// </summary>
internal class FakeNotificationRepository : INotificationRepository
{
    public List<Notification> Created { get; } = [];

    public Task<Notification> CreateAsync(Notification notification, CancellationToken ct = default)
    {
        Created.Add(notification);
        return Task.FromResult(notification);
    }

    public Task<(List<Notification> Items, int Total)> GetByUserPagedAsync(
        string userId, bool unreadOnly, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult((new List<Notification>(), 0));

    public Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> MarkReadAsync(string id, string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> MarkAllReadAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> DeleteAsync(string id, string userId, CancellationToken ct = default) =>
        Task.FromResult(0);
}

/// <summary>
/// 恒定抛异常的通知仓储（测试降级行为）
/// </summary>
internal class ThrowingNotificationRepository : INotificationRepository
{
    public Task<Notification> CreateAsync(Notification notification, CancellationToken ct = default) =>
        throw new InvalidOperationException("数据库写入失败");

    public Task<(List<Notification> Items, int Total)> GetByUserPagedAsync(
        string userId, bool unreadOnly, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult((new List<Notification>(), 0));

    public Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> MarkReadAsync(string id, string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> MarkAllReadAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    public Task<int> DeleteAsync(string id, string userId, CancellationToken ct = default) =>
        Task.FromResult(0);
}
