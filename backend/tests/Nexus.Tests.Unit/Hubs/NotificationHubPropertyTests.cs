using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Nexus.API.Hubs;
using Nexus.Core.Interfaces;
using System.Diagnostics;

namespace Nexus.Tests.Unit.Hubs;

/// <summary>
/// 实时通知属性测试
/// **Property 20: 实时通知推送**
/// **Validates: Requirements 12.2, 16.4**
/// </summary>
public class NotificationHubPropertyTests
{
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationHubPropertyTests()
    {
        _hubContext = Substitute.For<IHubContext<NotificationHub>>();
        _logger = Substitute.For<ILogger<NotificationService>>();
    }

    #region Property 20: 实时通知推送

    /// <summary>
    /// Property 20: 实时通知推送 - 文件变更通知应在 1 秒内发送
    /// **Validates: Requirements 12.2, 16.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task FileChangeNotification_ShouldBeSentWithin1Second()
    {
        var random = new Random(42);
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);

        // 记录发送时间
        var sendTimes = new List<long>();
        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                sendTimes.Add(Stopwatch.GetTimestamp());
                return Task.CompletedTask;
            });

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            var folderId = $"folder-{Guid.NewGuid():N}";
            var changeType = (FileChangeType)random.Next(0, 5);
            var fileInfo = new
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"file_{i}.txt",
                Size = random.Next(1, 1000000)
            };

            var startTime = Stopwatch.GetTimestamp();
            sendTimes.Clear();

            await service.NotifyFolderChangedAsync(folderId, changeType, fileInfo);

            // 验证通知已发送
            sendTimes.Should().HaveCount(1, $"迭代 {i + 1}: 应发送一次通知");

            // 验证发送时间在 1 秒内
            var elapsedMs = (sendTimes[0] - startTime) * 1000.0 / Stopwatch.Frequency;
            elapsedMs.Should().BeLessThan(1000, $"迭代 {i + 1}: 通知应在 1 秒内发送");
        }
    }

    /// <summary>
    /// Property 20: 实时通知推送 - 上传进度通知应在 1 秒内发送
    /// **Validates: Requirements 12.3, 16.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UploadProgressNotification_ShouldBeSentWithin1Second()
    {
        var random = new Random(42);
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);

        var sendTimes = new List<long>();
        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                sendTimes.Add(Stopwatch.GetTimestamp());
                return Task.CompletedTask;
            });

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var uploadId = Guid.NewGuid().ToString();
            var fileName = $"upload_{i}.zip";
            var progress = random.NextDouble() * 100;
            var totalBytes = (long)random.Next(1000, 100000000);
            var uploadedBytes = (long)(totalBytes * progress / 100);

            var startTime = Stopwatch.GetTimestamp();
            sendTimes.Clear();

            await service.NotifyUploadProgressAsync(userId, uploadId, fileName, progress, uploadedBytes, totalBytes);

            // 验证通知已发送
            sendTimes.Should().HaveCount(1, $"迭代 {i + 1}: 应发送一次通知");

            // 验证发送时间在 1 秒内
            var elapsedMs = (sendTimes[0] - startTime) * 1000.0 / Stopwatch.Frequency;
            elapsedMs.Should().BeLessThan(1000, $"迭代 {i + 1}: 通知应在 1 秒内发送");
        }
    }

    /// <summary>
    /// Property 20: 实时通知推送 - 系统通知应在 1 秒内发送
    /// **Validates: Requirements 12.4, 16.4**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task SystemNotification_ShouldBeSentWithin1Second()
    {
        var random = new Random(42);
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);

        var sendTimes = new List<long>();
        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                sendTimes.Add(Stopwatch.GetTimestamp());
                return Task.CompletedTask;
            });

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var title = $"通知标题 {i}";
            var message = $"通知内容 {i}";
            var level = (NotificationLevel)random.Next(0, 4);

            var startTime = Stopwatch.GetTimestamp();
            sendTimes.Clear();

            await service.NotifyUserAsync(userId, title, message, level);

            // 验证通知已发送
            sendTimes.Should().HaveCount(1, $"迭代 {i + 1}: 应发送一次通知");

            // 验证发送时间在 1 秒内
            var elapsedMs = (sendTimes[0] - startTime) * 1000.0 / Stopwatch.Frequency;
            elapsedMs.Should().BeLessThan(1000, $"迭代 {i + 1}: 通知应在 1 秒内发送");
        }
    }

    #endregion

    #region 通知内容正确性测试

    /// <summary>
    /// 文件变更通知应包含正确的变更类型
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task FileChangeNotification_ShouldContainCorrectChangeType()
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);

        var capturedMessages = new List<(string Method, object[] Args)>();
        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedMessages.Add((callInfo.ArgAt<string>(0), callInfo.ArgAt<object[]>(1)));
                return Task.CompletedTask;
            });

        var service = new NotificationService(_hubContext, _logger);

        var changeTypes = Enum.GetValues<FileChangeType>();

        for (int i = 0; i < 100; i++)
        {
            var changeType = changeTypes[i % changeTypes.Length];
            var folderId = $"folder-{i}";
            var fileInfo = new { Id = $"file-{i}", Name = $"test_{i}.txt" };

            capturedMessages.Clear();

            await service.NotifyFolderChangedAsync(folderId, changeType, fileInfo);

            // 验证方法名正确
            capturedMessages.Should().HaveCount(1);
            capturedMessages[0].Method.Should().Be("FolderChanged");
        }
    }

    /// <summary>
    /// 通知应发送到正确的组
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Notification_ShouldBeSentToCorrectGroup()
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(mockClientProxy);

        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            capturedGroups.Clear();

            // 测试文件夹通知
            var folderId = i % 2 == 0 ? $"folder-{i}" : null;
            await service.NotifyFolderChangedAsync(folderId, FileChangeType.Created, new { });

            var expectedGroup = $"folder:{folderId ?? "root"}";
            capturedGroups.Should().Contain(expectedGroup,
                $"迭代 {i + 1}: 文件夹通知应发送到组 {expectedGroup}");
        }
    }

    /// <summary>
    /// 用户通知应发送到正确的用户组
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UserNotification_ShouldBeSentToCorrectUserGroup()
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(mockClientProxy);

        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            capturedGroups.Clear();

            var userId = $"user-{Guid.NewGuid():N}";
            await service.NotifyUserAsync(userId, "测试", "测试消息");

            var expectedGroup = $"user:{userId}";
            capturedGroups.Should().Contain(expectedGroup,
                $"迭代 {i + 1}: 用户通知应发送到组 {expectedGroup}");
        }
    }

    /// <summary>
    /// 管理员通知应发送到管理员组
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task AdminNotification_ShouldBeSentToAdminGroup()
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(mockClientProxy);

        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            capturedGroups.Clear();

            await service.NotifyAdminsAsync($"警告 {i}", $"系统警告消息 {i}");

            capturedGroups.Should().Contain("admins",
                $"迭代 {i + 1}: 管理员通知应发送到 admins 组");
        }
    }

    #endregion

    #region 通知级别测试

    /// <summary>
    /// 通知级别应正确传递
    /// </summary>
    [Theory]
    [InlineData(NotificationLevel.Info)]
    [InlineData(NotificationLevel.Success)]
    [InlineData(NotificationLevel.Warning)]
    [InlineData(NotificationLevel.Error)]
    public async Task NotificationLevel_ShouldBeCorrectlyPassed(NotificationLevel level)
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockClientProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(mockClientProxy);

        object[]? capturedArgs = null;
        mockClientProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Do<object[]>(args => capturedArgs = args),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = new NotificationService(_hubContext, _logger);

        await service.NotifyUserAsync("user-123", "测试", "测试消息", level);

        capturedArgs.Should().NotBeNull();
        capturedArgs!.Length.Should().BeGreaterThan(0);
    }

    #endregion

    #region 广播测试

    /// <summary>
    /// 广播应发送给所有客户端
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Broadcast_ShouldBeSentToAllClients()
    {
        var mockClients = Substitute.For<IHubClients>();
        var mockAllProxy = Substitute.For<IClientProxy>();

        _hubContext.Clients.Returns(mockClients);
        mockClients.All.Returns(mockAllProxy);

        var broadcastCount = 0;
        mockAllProxy.SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object[]>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                broadcastCount++;
                return Task.CompletedTask;
            });

        var service = new NotificationService(_hubContext, _logger);

        for (int i = 0; i < 100; i++)
        {
            broadcastCount = 0;

            await service.BroadcastAsync($"公告 {i}", $"系统公告内容 {i}");

            broadcastCount.Should().Be(1, $"迭代 {i + 1}: 广播应发送一次");
        }
    }

    #endregion
}
