using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Nexus.API.Hubs;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using System.Diagnostics;

namespace Nexus.Tests.Unit.Hubs;

/// <summary>
/// 备份 Hub 单元测试
/// 验证 SignalR 实时通知功能
/// **Validates: Requirements 3.6**
/// </summary>
public class BackupHubTests
{
    private readonly IHubContext<BackupHub, IBackupHubClient> _hubContext;
    private readonly ILogger<BackupNotificationService> _logger;
    private readonly IBackupHubClient _mockClient;

    public BackupHubTests()
    {
        _hubContext = Substitute.For<IHubContext<BackupHub, IBackupHubClient>>();
        _logger = Substitute.For<ILogger<BackupNotificationService>>();
        _mockClient = Substitute.For<IBackupHubClient>();
    }

    #region SendProgressUpdateAsync 测试

    /// <summary>
    /// 进度更新应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendProgressUpdateAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var progress = new BackupProgressDto
        {
            TaskId = "task-001",
            PlanId = "plan-001",
            PlanName = "测试计划",
            Status = BackupStatus.Running,
            Progress = 50
        };

        // Act
        await service.SendProgressUpdateAsync(progress);

        // Assert
        capturedGroups.Should().Contain("backup-task:task-001");
        await _mockClient.Received(1).OnBackupProgressUpdate(Arg.Is<BackupProgressDto>(p => p.TaskId == "task-001"));
    }

    /// <summary>
    /// 进度更新应在 1 秒内发送
    /// **Validates: Requirements 3.6, 16.4**
    /// </summary>
    [Fact]
    public async Task SendProgressUpdateAsync_ShouldBeSentWithin1Second()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var sendTimes = new List<long>();
        _mockClient.OnBackupProgressUpdate(Arg.Any<BackupProgressDto>())
            .Returns(callInfo =>
            {
                sendTimes.Add(Stopwatch.GetTimestamp());
                return Task.CompletedTask;
            });

        var service = new BackupNotificationService(_hubContext, _logger);

        // Act & Assert - 100 次迭代
        for (int i = 0; i < 100; i++)
        {
            var progress = new BackupProgressDto
            {
                TaskId = $"task-{i:D3}",
                PlanId = "plan-001",
                Progress = i
            };

            var startTime = Stopwatch.GetTimestamp();
            sendTimes.Clear();

            await service.SendProgressUpdateAsync(progress);

            sendTimes.Should().HaveCount(1, $"迭代 {i + 1}: 应发送一次进度更新");

            var elapsedMs = (sendTimes[0] - startTime) * 1000.0 / Stopwatch.Frequency;
            elapsedMs.Should().BeLessThan(1000, $"迭代 {i + 1}: 进度更新应在 1 秒内发送");
        }
    }

    #endregion

    #region SendBackupCompletedAsync 测试

    /// <summary>
    /// 备份完成通知应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendBackupCompletedAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var result = new BackupResultDto
        {
            TaskId = "task-001",
            PlanId = "plan-001",
            PlanName = "测试计划",
            Status = BackupStatus.Completed,
            TotalFiles = 100,
            TotalSize = 1024 * 1024
        };

        // Act
        await service.SendBackupCompletedAsync(result);

        // Assert
        capturedGroups.Should().Contain("backup-task:task-001");
        await _mockClient.Received(1).OnBackupCompleted(Arg.Is<BackupResultDto>(r => r.TaskId == "task-001"));
    }

    #endregion

    #region SendBackupFailedAsync 测试

    /// <summary>
    /// 备份失败通知应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendBackupFailedAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var error = new BackupErrorDto
        {
            TaskId = "task-001",
            PlanId = "plan-001",
            PlanName = "测试计划",
            ErrorMessage = "磁盘空间不足",
            Timestamp = DateTime.UtcNow
        };

        // Act
        await service.SendBackupFailedAsync(error);

        // Assert
        capturedGroups.Should().Contain("backup-task:task-001");
        await _mockClient.Received(1).OnBackupFailed(Arg.Is<BackupErrorDto>(e => e.TaskId == "task-001"));
    }

    #endregion

    #region SendRestoreProgressUpdateAsync 测试

    /// <summary>
    /// 恢复进度更新应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendRestoreProgressUpdateAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var progress = new RestoreProgressDto
        {
            TaskId = "restore-001",
            Status = RestoreStatus.Running,
            Progress = 30
        };

        // Act
        await service.SendRestoreProgressUpdateAsync(progress);

        // Assert
        capturedGroups.Should().Contain("backup-task:restore-001");
        await _mockClient.Received(1).OnRestoreProgressUpdate(Arg.Is<RestoreProgressDto>(p => p.TaskId == "restore-001"));
    }

    #endregion

    #region SendRestoreCompletedAsync 测试

    /// <summary>
    /// 恢复完成通知应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendRestoreCompletedAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var result = new RestoreResultDto
        {
            TaskId = "restore-001",
            BackupId = "backup-001",
            Status = RestoreStatus.Completed,
            TotalFiles = 50
        };

        // Act
        await service.SendRestoreCompletedAsync(result);

        // Assert
        capturedGroups.Should().Contain("backup-task:restore-001");
        await _mockClient.Received(1).OnRestoreCompleted(Arg.Is<RestoreResultDto>(r => r.TaskId == "restore-001"));
    }

    #endregion

    #region SendRestoreFailedAsync 测试

    /// <summary>
    /// 恢复失败通知应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendRestoreFailedAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var error = new RestoreErrorDto
        {
            TaskId = "restore-001",
            BackupId = "backup-001",
            ErrorMessage = "文件访问被拒绝",
            Timestamp = DateTime.UtcNow
        };

        // Act
        await service.SendRestoreFailedAsync(error);

        // Assert
        capturedGroups.Should().Contain("backup-task:restore-001");
        await _mockClient.Received(1).OnRestoreFailed(Arg.Is<RestoreErrorDto>(e => e.TaskId == "restore-001"));
    }

    #endregion

    #region SendLogEntryAsync 测试

    /// <summary>
    /// 日志条目应发送到正确的任务组
    /// </summary>
    [Fact]
    public async Task SendLogEntryAsync_ShouldSendToCorrectGroup()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var capturedGroups = new List<string>();
        mockClients.Group(Arg.Do<string>(g => capturedGroups.Add(g))).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var entry = new ExecutionLogEntryDto
        {
            Id = "log-001",
            TaskId = "task-001",
            Timestamp = DateTime.UtcNow,
            Level = "info",
            Message = "开始备份文件"
        };

        // Act
        await service.SendLogEntryAsync("task-001", entry);

        // Assert
        capturedGroups.Should().Contain("backup-task:task-001");
        await _mockClient.Received(1).OnLogEntry(Arg.Is<ExecutionLogEntryDto>(e => e.Id == "log-001"));
    }

    /// <summary>
    /// 不同级别的日志条目应正确发送
    /// </summary>
    [Theory]
    [InlineData("info")]
    [InlineData("warning")]
    [InlineData("error")]
    public async Task SendLogEntryAsync_ShouldSendDifferentLevels(string level)
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var service = new BackupNotificationService(_hubContext, _logger);

        var entry = new ExecutionLogEntryDto
        {
            Id = $"log-{level}",
            TaskId = "task-001",
            Timestamp = DateTime.UtcNow,
            Level = level,
            Message = $"测试 {level} 级别日志"
        };

        // Act
        await service.SendLogEntryAsync("task-001", entry);

        // Assert
        await _mockClient.Received(1).OnLogEntry(Arg.Is<ExecutionLogEntryDto>(e => e.Level == level));
    }

    #endregion

    #region 并发测试

    /// <summary>
    /// 多个任务的进度更新应能并发发送
    /// </summary>
    [Fact]
    public async Task SendProgressUpdateAsync_ShouldHandleConcurrentUpdates()
    {
        // Arrange
        var mockClients = Substitute.For<IHubClients<IBackupHubClient>>();
        _hubContext.Clients.Returns(mockClients);
        mockClients.Group(Arg.Any<string>()).Returns(_mockClient);

        var receivedCount = 0;
        _mockClient.OnBackupProgressUpdate(Arg.Any<BackupProgressDto>())
            .Returns(callInfo =>
            {
                Interlocked.Increment(ref receivedCount);
                return Task.CompletedTask;
            });

        var service = new BackupNotificationService(_hubContext, _logger);

        // Act - 并发发送 100 个进度更新
        var tasks = Enumerable.Range(0, 100).Select(i =>
        {
            var progress = new BackupProgressDto
            {
                TaskId = $"task-{i:D3}",
                PlanId = "plan-001",
                Progress = i
            };
            return service.SendProgressUpdateAsync(progress);
        });

        await Task.WhenAll(tasks);

        // Assert
        receivedCount.Should().Be(100);
    }

    #endregion
}
