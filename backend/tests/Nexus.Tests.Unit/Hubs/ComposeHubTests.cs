// Nexus.Tests.Unit/Hubs/ComposeHubTests.cs
// ComposeHub 和 ComposeNotificationService 单元测试
// 验证 SignalR 实时通知功能：部署进度、服务日志、状态变更
// **Validates: Requirements 3.4, 4.3, 4.4, 9.1, 9.2, 9.3, 9.4**

using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Nexus.API.Hubs;
using Nexus.Core.DTOs;

namespace Nexus.Tests.Unit.Hubs;

/// <summary>
/// ComposeHub 和 ComposeNotificationService 单元测试
/// 验证 Compose SignalR Hub 的通知推送功能
/// </summary>
public class ComposeHubTests
{
    private readonly IHubContext<ComposeHub, IComposeHubClient> _hubContext;
    private readonly ILogger<ComposeNotificationService> _logger;
    private readonly IComposeHubClient _mockClient;

    public ComposeHubTests()
    {
        _hubContext = Substitute.For<IHubContext<ComposeHub, IComposeHubClient>>();
        _logger = Substitute.For<ILogger<ComposeNotificationService>>();
        _mockClient = Substitute.For<IComposeHubClient>();
    }

    /// <summary>
    /// 创建配置好 mock 的 ComposeNotificationService 实例
    /// 返回捕获的组名列表用于断言
    /// </summary>
    private (ComposeNotificationService service, List<string> capturedGroups) CreateService()
    {
        var mockClients = Substitute.For<IHubClients<IComposeHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new ComposeNotificationService(_hubContext, _logger);
        return (service, capturedGroups);
    }

    #region 组名生成测试

    /// <summary>
    /// 项目组名应使用正确的前缀格式
    /// </summary>
    [Fact]
    public void GetProjectGroupName_ShouldReturnCorrectFormat()
    {
        // Act
        var groupName = ComposeHub.GetProjectGroupName("proj-001");

        // Assert
        groupName.Should().Be("compose-project:proj-001");
    }

    /// <summary>
    /// 服务日志组名应使用正确的前缀格式
    /// </summary>
    [Fact]
    public void GetServiceLogGroupName_ShouldReturnCorrectFormat()
    {
        // Act
        var groupName = ComposeHub.GetServiceLogGroupName("proj-001", "nginx");

        // Assert
        groupName.Should().Be("compose-logs:proj-001:nginx");
    }

    /// <summary>
    /// 不同项目 ID 应生成不同的组名
    /// </summary>
    [Theory]
    [InlineData("proj-001")]
    [InlineData("proj-002")]
    [InlineData("my-project")]
    [InlineData("a")]
    public void GetProjectGroupName_DifferentIds_ShouldGenerateUniqueNames(string projectId)
    {
        // Act
        var groupName = ComposeHub.GetProjectGroupName(projectId);

        // Assert
        groupName.Should().Be($"compose-project:{projectId}");
        groupName.Should().StartWith("compose-project:");
    }

    /// <summary>
    /// 不同服务名应生成不同的日志组名
    /// </summary>
    [Theory]
    [InlineData("proj-001", "nginx")]
    [InlineData("proj-001", "redis")]
    [InlineData("proj-002", "nginx")]
    [InlineData("proj-002", "mysql")]
    public void GetServiceLogGroupName_DifferentParams_ShouldGenerateUniqueNames(
        string projectId, string serviceName)
    {
        // Act
        var groupName = ComposeHub.GetServiceLogGroupName(projectId, serviceName);

        // Assert
        groupName.Should().Be($"compose-logs:{projectId}:{serviceName}");
        groupName.Should().StartWith("compose-logs:");
    }

    #endregion

    #region SendDeployProgressAsync 测试

    /// <summary>
    /// 部署进度应发送到正确的项目组
    /// Requirements: 3.4 - 部署过程中实时推送进度
    /// </summary>
    [Fact]
    public async Task SendDeployProgressAsync_ShouldSendToCorrectProjectGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var progress = new ComposeDeployProgressDto(
            ProjectId: "proj-001",
            Stage: "pulling",
            Message: "正在拉取镜像 nginx:latest",
            ProgressPercent: 30
        );

        // Act
        await service.SendDeployProgressAsync(progress);

        // Assert
        capturedGroups.Should().Contain("compose-project:proj-001");
        await _mockClient.Received(1).OnDeployProgress(
            Arg.Is<ComposeDeployProgressDto>(p =>
                p.ProjectId == "proj-001" &&
                p.Stage == "pulling" &&
                p.ProgressPercent == 30));
    }

    /// <summary>
    /// 不同阶段的部署进度应正确发送
    /// Requirements: 3.4 - 支持 pulling、creating、starting、completed、failed 阶段
    /// </summary>
    [Theory]
    [InlineData("pulling", 10)]
    [InlineData("creating", 40)]
    [InlineData("starting", 70)]
    [InlineData("completed", 100)]
    [InlineData("failed", 50)]
    public async Task SendDeployProgressAsync_DifferentStages_ShouldSendCorrectly(
        string stage, int progressPercent)
    {
        // Arrange
        var (service, _) = CreateService();

        var progress = new ComposeDeployProgressDto(
            ProjectId: "proj-001",
            Stage: stage,
            Message: $"阶段: {stage}",
            ProgressPercent: progressPercent
        );

        // Act
        await service.SendDeployProgressAsync(progress);

        // Assert
        await _mockClient.Received(1).OnDeployProgress(
            Arg.Is<ComposeDeployProgressDto>(p =>
                p.Stage == stage && p.ProgressPercent == progressPercent));
    }

    /// <summary>
    /// 部署进度推送应在 500ms 内完成
    /// Requirements: 9.2 - 500ms 内将消息推送到已订阅的客户端
    /// </summary>
    [Fact]
    public async Task SendDeployProgressAsync_ShouldCompletedWithin500ms()
    {
        // Arrange
        var (service, _) = CreateService();

        // Act & Assert - 100 次迭代验证性能
        for (int i = 0; i < 100; i++)
        {
            var progress = new ComposeDeployProgressDto(
                ProjectId: $"proj-{i:D3}",
                Stage: "pulling",
                Message: $"迭代 {i}",
                ProgressPercent: i
            );

            var sw = Stopwatch.StartNew();
            await service.SendDeployProgressAsync(progress);
            sw.Stop();

            sw.ElapsedMilliseconds.Should().BeLessThan(500,
                $"迭代 {i + 1}: 部署进度推送应在 500ms 内完成");
        }
    }

    #endregion

    #region SendDeployCompletedAsync 测试

    /// <summary>
    /// 部署完成通知应发送到正确的项目组
    /// Requirements: 3.4 - 部署完成时通知客户端
    /// </summary>
    [Fact]
    public async Task SendDeployCompletedAsync_ShouldSendToCorrectProjectGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var result = new DockerOperationResult(
            Success: true,
            Message: "部署成功"
        );

        // Act
        await service.SendDeployCompletedAsync("proj-001", result);

        // Assert
        capturedGroups.Should().Contain("compose-project:proj-001");
        await _mockClient.Received(1).OnDeployCompleted(
            Arg.Is<DockerOperationResult>(r => r.Success == true && r.Message == "部署成功"));
    }

    /// <summary>
    /// 部署完成通知应包含正确的结果信息
    /// </summary>
    [Theory]
    [InlineData(true, "所有服务启动成功")]
    [InlineData(true, null)]
    public async Task SendDeployCompletedAsync_ShouldContainCorrectResult(
        bool success, string? message)
    {
        // Arrange
        var (service, _) = CreateService();
        var result = new DockerOperationResult(Success: success, Message: message);

        // Act
        await service.SendDeployCompletedAsync("proj-001", result);

        // Assert
        await _mockClient.Received(1).OnDeployCompleted(
            Arg.Is<DockerOperationResult>(r => r.Success == success && r.Message == message));
    }

    #endregion

    #region SendDeployFailedAsync 测试

    /// <summary>
    /// 部署失败通知应发送到正确的项目组
    /// Requirements: 3.4 - 部署失败时通知客户端
    /// </summary>
    [Fact]
    public async Task SendDeployFailedAsync_ShouldSendToCorrectProjectGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var error = new DockerOperationResult(
            Success: false,
            Message: "镜像拉取失败: nginx:latest"
        );

        // Act
        await service.SendDeployFailedAsync("proj-001", error);

        // Assert
        capturedGroups.Should().Contain("compose-project:proj-001");
        await _mockClient.Received(1).OnDeployFailed(
            Arg.Is<DockerOperationResult>(e =>
                e.Success == false &&
                e.Message!.Contains("镜像拉取失败")));
    }

    /// <summary>
    /// 不同错误消息的部署失败通知应正确发送
    /// </summary>
    [Theory]
    [InlineData("镜像拉取失败")]
    [InlineData("端口冲突: 80 已被占用")]
    [InlineData("磁盘空间不足")]
    [InlineData("网络创建失败")]
    public async Task SendDeployFailedAsync_DifferentErrors_ShouldSendCorrectly(string errorMessage)
    {
        // Arrange
        var (service, _) = CreateService();
        var error = new DockerOperationResult(Success: false, Message: errorMessage);

        // Act
        await service.SendDeployFailedAsync("proj-001", error);

        // Assert
        await _mockClient.Received(1).OnDeployFailed(
            Arg.Is<DockerOperationResult>(e => e.Message == errorMessage));
    }

    #endregion

    #region SendServiceLogAsync 测试

    /// <summary>
    /// 服务日志应发送到正确的服务日志组
    /// Requirements: 4.3, 9.1 - 通过 SignalR 推送实时日志
    /// </summary>
    [Fact]
    public async Task SendServiceLogAsync_ShouldSendToCorrectServiceLogGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var logEntry = new ComposeLogEntryDto(
            ProjectId: "proj-001",
            ServiceName: "nginx",
            Line: "2024-01-01 00:00:00 [info] 启动成功",
            Timestamp: DateTime.UtcNow
        );

        // Act
        await service.SendServiceLogAsync(logEntry);

        // Assert
        capturedGroups.Should().Contain("compose-logs:proj-001:nginx");
        await _mockClient.Received(1).OnServiceLog(
            Arg.Is<ComposeLogEntryDto>(l =>
                l.ProjectId == "proj-001" &&
                l.ServiceName == "nginx" &&
                l.Line.Contains("启动成功")));
    }

    /// <summary>
    /// 不同服务的日志应发送到各自的组
    /// Requirements: 9.4 - 支持同时订阅多个服务的日志流
    /// </summary>
    [Fact]
    public async Task SendServiceLogAsync_DifferentServices_ShouldSendToRespectiveGroups()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var nginxLog = new ComposeLogEntryDto(
            ProjectId: "proj-001",
            ServiceName: "nginx",
            Line: "nginx 日志",
            Timestamp: DateTime.UtcNow
        );

        var redisLog = new ComposeLogEntryDto(
            ProjectId: "proj-001",
            ServiceName: "redis",
            Line: "redis 日志",
            Timestamp: DateTime.UtcNow
        );

        var mysqlLog = new ComposeLogEntryDto(
            ProjectId: "proj-001",
            ServiceName: "mysql",
            Line: "mysql 日志",
            Timestamp: DateTime.UtcNow
        );

        // Act
        await service.SendServiceLogAsync(nginxLog);
        await service.SendServiceLogAsync(redisLog);
        await service.SendServiceLogAsync(mysqlLog);

        // Assert - 每个服务的日志应发送到各自的组
        capturedGroups.Should().Contain("compose-logs:proj-001:nginx");
        capturedGroups.Should().Contain("compose-logs:proj-001:redis");
        capturedGroups.Should().Contain("compose-logs:proj-001:mysql");
        capturedGroups.Should().HaveCount(3);
    }

    /// <summary>
    /// 日志推送应在 500ms 内完成
    /// Requirements: 9.2 - 500ms 内将日志推送到已订阅的客户端
    /// </summary>
    [Fact]
    public async Task SendServiceLogAsync_ShouldCompletedWithin500ms()
    {
        // Arrange
        var (service, _) = CreateService();

        // Act & Assert - 100 次迭代验证性能
        for (int i = 0; i < 100; i++)
        {
            var logEntry = new ComposeLogEntryDto(
                ProjectId: "proj-001",
                ServiceName: "nginx",
                Line: $"日志行 {i}",
                Timestamp: DateTime.UtcNow
            );

            var sw = Stopwatch.StartNew();
            await service.SendServiceLogAsync(logEntry);
            sw.Stop();

            sw.ElapsedMilliseconds.Should().BeLessThan(500,
                $"迭代 {i + 1}: 日志推送应在 500ms 内完成");
        }
    }

    #endregion

    #region SendServiceStatusChangedAsync 测试

    /// <summary>
    /// 服务状态变更应发送到正确的项目组
    /// </summary>
    [Fact]
    public async Task SendServiceStatusChangedAsync_ShouldSendToCorrectProjectGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        var status = new ComposeServiceStatusChangedDto(
            ProjectId: "proj-001",
            ServiceName: "nginx",
            OldStatus: "stopped",
            NewStatus: "running",
            Timestamp: DateTime.UtcNow
        );

        // Act
        await service.SendServiceStatusChangedAsync(status);

        // Assert
        capturedGroups.Should().Contain("compose-project:proj-001");
        await _mockClient.Received(1).OnServiceStatusChanged(
            Arg.Is<ComposeServiceStatusChangedDto>(s =>
                s.ProjectId == "proj-001" &&
                s.ServiceName == "nginx" &&
                s.OldStatus == "stopped" &&
                s.NewStatus == "running"));
    }

    /// <summary>
    /// 不同状态转换应正确发送
    /// </summary>
    [Theory]
    [InlineData("stopped", "running")]
    [InlineData("running", "stopped")]
    [InlineData("running", "error")]
    [InlineData("error", "running")]
    [InlineData("stopped", "error")]
    public async Task SendServiceStatusChangedAsync_DifferentTransitions_ShouldSendCorrectly(
        string oldStatus, string newStatus)
    {
        // Arrange
        var (service, _) = CreateService();

        var status = new ComposeServiceStatusChangedDto(
            ProjectId: "proj-001",
            ServiceName: "nginx",
            OldStatus: oldStatus,
            NewStatus: newStatus,
            Timestamp: DateTime.UtcNow
        );

        // Act
        await service.SendServiceStatusChangedAsync(status);

        // Assert
        await _mockClient.Received(1).OnServiceStatusChanged(
            Arg.Is<ComposeServiceStatusChangedDto>(s =>
                s.OldStatus == oldStatus && s.NewStatus == newStatus));
    }

    #endregion

    #region 并发测试

    /// <summary>
    /// 多个项目的通知应能并发发送
    /// </summary>
    [Fact]
    public async Task NotificationService_ShouldHandleConcurrentNotifications()
    {
        // Arrange
        var (service, _) = CreateService();

        var receivedProgressCount = 0;
        var receivedLogCount = 0;

        _mockClient.OnDeployProgress(Arg.Any<ComposeDeployProgressDto>())
            .Returns(callInfo =>
            {
                Interlocked.Increment(ref receivedProgressCount);
                return Task.CompletedTask;
            });

        _mockClient.OnServiceLog(Arg.Any<ComposeLogEntryDto>())
            .Returns(callInfo =>
            {
                Interlocked.Increment(ref receivedLogCount);
                return Task.CompletedTask;
            });

        // Act - 并发发送 50 个进度更新和 50 个日志条目
        var progressTasks = Enumerable.Range(0, 50).Select(i =>
            service.SendDeployProgressAsync(new ComposeDeployProgressDto(
                ProjectId: $"proj-{i:D3}",
                Stage: "pulling",
                Message: $"进度 {i}",
                ProgressPercent: i * 2
            )));

        var logTasks = Enumerable.Range(0, 50).Select(i =>
            service.SendServiceLogAsync(new ComposeLogEntryDto(
                ProjectId: $"proj-{i:D3}",
                ServiceName: "nginx",
                Line: $"日志 {i}",
                Timestamp: DateTime.UtcNow
            )));

        await Task.WhenAll(progressTasks.Concat(logTasks));

        // Assert
        receivedProgressCount.Should().Be(50);
        receivedLogCount.Should().Be(50);
    }

    #endregion

    #region 消息隔离测试

    /// <summary>
    /// 项目事件和服务日志应使用不同的组
    /// 确保部署进度不会发送到日志组，日志不会发送到项目组
    /// </summary>
    [Fact]
    public async Task NotificationService_ProjectEventsAndLogs_ShouldUseDistinctGroups()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        // Act - 发送部署进度（应到项目组）
        await service.SendDeployProgressAsync(new ComposeDeployProgressDto(
            ProjectId: "proj-001",
            Stage: "pulling",
            Message: "拉取镜像",
            ProgressPercent: 50
        ));

        // Act - 发送服务日志（应到日志组）
        await service.SendServiceLogAsync(new ComposeLogEntryDto(
            ProjectId: "proj-001",
            ServiceName: "nginx",
            Line: "日志行",
            Timestamp: DateTime.UtcNow
        ));

        // Assert - 两种消息使用不同的组
        capturedGroups.Should().HaveCount(2);
        capturedGroups[0].Should().Be("compose-project:proj-001");
        capturedGroups[1].Should().Be("compose-logs:proj-001:nginx");
    }

    /// <summary>
    /// 部署完成和部署失败应发送到同一个项目组
    /// </summary>
    [Fact]
    public async Task NotificationService_DeployCompletedAndFailed_ShouldUseSameProjectGroup()
    {
        // Arrange
        var (service, capturedGroups) = CreateService();

        // Act
        await service.SendDeployCompletedAsync("proj-001",
            new DockerOperationResult(Success: true, Message: "成功"));
        await service.SendDeployFailedAsync("proj-001",
            new DockerOperationResult(Success: false, Message: "失败"));

        // Assert - 两者都发送到同一个项目组
        capturedGroups.Should().HaveCount(2);
        capturedGroups.Should().AllBe("compose-project:proj-001");
    }

    #endregion
}
