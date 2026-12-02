using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Storage;

namespace Nexus.Tests.Unit.Storage;

/// <summary>
/// 备份进度服务单元测试
/// 验证备份进度跟踪、速度计算和任务管理功能
/// **Validates: Requirements 3.1, 3.2, 3.3, 3.4**
/// </summary>
public class BackupProgressServiceTests
{
    private readonly ILogger<BackupProgressService> _logger;
    private readonly BackupProgressService _service;

    public BackupProgressServiceTests()
    {
        _logger = Substitute.For<ILogger<BackupProgressService>>();
        _service = new BackupProgressService(_logger);
    }

    #region StartTracking 测试

    /// <summary>
    /// 开始跟踪任务后应能获取初始进度
    /// </summary>
    [Fact]
    public void StartTracking_ShouldCreateInitialProgress()
    {
        // Arrange
        var taskId = "task-001";
        var planId = "plan-001";
        var planName = "测试备份计划";
        var totalFiles = 100;
        var totalSize = 1024 * 1024 * 100L; // 100MB

        // Act
        _service.StartTracking(taskId, planId, planName, totalFiles, totalSize);
        var progress = _service.GetProgress(taskId);

        // Assert
        progress.Should().NotBeNull();
        progress!.TaskId.Should().Be(taskId);
        progress.PlanId.Should().Be(planId);
        progress.PlanName.Should().Be(planName);
        progress.TotalFiles.Should().Be(totalFiles);
        progress.TotalSize.Should().Be(totalSize);
        progress.ProcessedFiles.Should().Be(0);
        progress.ProcessedSize.Should().Be(0);
        progress.Progress.Should().Be(0);
        progress.Status.Should().Be(BackupStatus.Running);
    }

    [Fact]
    public void CompleteTracking_应保留最终进度并释放运行状态()
    {
        _service.StartTracking("task-001", "plan-001", "测试", 10, 100);
        _service.UpdateProgress(new BackupProgressDto
        {
            TaskId = "task-001",
            PlanId = "plan-001",
            PlanName = "测试",
            Status = BackupStatus.Running,
            TotalFiles = 10,
            ProcessedFiles = 10,
            TotalSize = 100,
            ProcessedSize = 100,
            Progress = 100
        });

        _service.CompleteTracking("task-001", BackupStatus.Completed);

        _service.GetProgress("task-001")!.Status.Should().Be(BackupStatus.Completed);
        _service.GetRunningTasks().Should().BeEmpty();
        _service.IsTaskRunning("task-001").Should().BeFalse();
    }

    /// <summary>
    /// 空任务 ID 不应创建进度
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void StartTracking_WithEmptyTaskId_ShouldNotCreateProgress(string? taskId)
    {
        // Act
        _service.StartTracking(taskId!, "plan-001", "测试", 100, 1000);
        var progress = _service.GetProgress(taskId!);

        // Assert
        progress.Should().BeNull();
    }

    #endregion

    #region UpdateProgress 测试

    /// <summary>
    /// 更新进度应正确存储新值
    /// </summary>
    [Fact]
    public void UpdateProgress_ShouldStoreNewValues()
    {
        // Arrange
        var taskId = "task-002";
        _service.StartTracking(taskId, "plan-001", "测试", 100, 1000);

        var updatedProgress = new BackupProgressDto
        {
            TaskId = taskId,
            PlanId = "plan-001",
            PlanName = "测试",
            Status = BackupStatus.Running,
            TotalFiles = 100,
            ProcessedFiles = 50,
            TotalSize = 1000,
            ProcessedSize = 500,
            Progress = 50,
            CurrentFile = "test.txt",
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            Errors = []
        };

        // Act
        _service.UpdateProgress(updatedProgress);
        var progress = _service.GetProgress(taskId);

        // Assert
        progress.Should().NotBeNull();
        progress!.ProcessedFiles.Should().Be(50);
        progress.ProcessedSize.Should().Be(500);
        progress.CurrentFile.Should().Be("test.txt");
    }

    /// <summary>
    /// 空任务 ID 的进度更新应被忽略
    /// </summary>
    [Fact]
    public void UpdateProgress_WithEmptyTaskId_ShouldBeIgnored()
    {
        // Arrange
        var progress = new BackupProgressDto
        {
            TaskId = "",
            PlanId = "plan-001",
            Status = BackupStatus.Running
        };

        // Act & Assert - 不应抛出异常
        var action = () => _service.UpdateProgress(progress);
        action.Should().NotThrow();
    }

    #endregion

    #region GetRunningTasks 测试

    /// <summary>
    /// 应返回所有正在运行的任务
    /// </summary>
    [Fact]
    public void GetRunningTasks_ShouldReturnAllRunningTasks()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "计划1", 100, 1000);
        _service.StartTracking("task-002", "plan-002", "计划2", 200, 2000);
        _service.StartTracking("task-003", "plan-003", "计划3", 300, 3000);

        // Act
        var runningTasks = _service.GetRunningTasks();

        // Assert
        runningTasks.Should().HaveCount(3);
        runningTasks.Should().Contain(t => t.TaskId == "task-001");
        runningTasks.Should().Contain(t => t.TaskId == "task-002");
        runningTasks.Should().Contain(t => t.TaskId == "task-003");
    }

    /// <summary>
    /// 已取消的任务不应出现在运行中任务列表
    /// </summary>
    [Fact]
    public void GetRunningTasks_ShouldNotIncludeCancelledTasks()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "计划1", 100, 1000);
        _service.StartTracking("task-002", "plan-002", "计划2", 200, 2000);
        _service.MarkAsCancelled("task-001");

        // Act
        var runningTasks = _service.GetRunningTasks();

        // Assert
        runningTasks.Should().HaveCount(1);
        runningTasks.Should().Contain(t => t.TaskId == "task-002");
        runningTasks.Should().NotContain(t => t.TaskId == "task-001");
    }

    #endregion

    #region IsTaskRunning 测试

    /// <summary>
    /// 正在运行的任务应返回 true
    /// </summary>
    [Fact]
    public void IsTaskRunning_WithRunningTask_ShouldReturnTrue()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);

        // Act
        var isRunning = _service.IsTaskRunning("task-001");

        // Assert
        isRunning.Should().BeTrue();
    }

    /// <summary>
    /// 不存在的任务应返回 false
    /// </summary>
    [Fact]
    public void IsTaskRunning_WithNonExistentTask_ShouldReturnFalse()
    {
        // Act
        var isRunning = _service.IsTaskRunning("non-existent");

        // Assert
        isRunning.Should().BeFalse();
    }

    /// <summary>
    /// 已取消的任务应返回 false
    /// </summary>
    [Fact]
    public void IsTaskRunning_WithCancelledTask_ShouldReturnFalse()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);
        _service.MarkAsCancelled("task-001");

        // Act
        var isRunning = _service.IsTaskRunning("task-001");

        // Assert
        isRunning.Should().BeFalse();
    }

    #endregion

    #region MarkAsCancelled 测试

    /// <summary>
    /// 标记取消后任务状态应变为 Cancelled
    /// </summary>
    [Fact]
    public void MarkAsCancelled_ShouldUpdateStatusToCancelled()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);

        // Act
        _service.MarkAsCancelled("task-001");
        var progress = _service.GetProgress("task-001");

        // Assert
        progress.Should().NotBeNull();
        progress!.Status.Should().Be(BackupStatus.Cancelled);
    }

    /// <summary>
    /// 标记取消后取消令牌应被触发
    /// </summary>
    [Fact]
    public void MarkAsCancelled_ShouldTriggerCancellationToken()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);
        var token = _service.GetCancellationToken("task-001");

        // Act
        _service.MarkAsCancelled("task-001");

        // Assert
        token.IsCancellationRequested.Should().BeTrue();
    }

    #endregion

    #region IsCancellationRequested 测试

    /// <summary>
    /// 未取消的任务应返回 false
    /// </summary>
    [Fact]
    public void IsCancellationRequested_WithNonCancelledTask_ShouldReturnFalse()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);

        // Act
        var isCancelled = _service.IsCancellationRequested("task-001");

        // Assert
        isCancelled.Should().BeFalse();
    }

    /// <summary>
    /// 已取消的任务应返回 true
    /// </summary>
    [Fact]
    public void IsCancellationRequested_WithCancelledTask_ShouldReturnTrue()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);
        _service.MarkAsCancelled("task-001");

        // Act
        var isCancelled = _service.IsCancellationRequested("task-001");

        // Assert
        isCancelled.Should().BeTrue();
    }

    #endregion

    #region StopTracking 测试

    /// <summary>
    /// 停止跟踪后应无法获取进度
    /// </summary>
    [Fact]
    public void StopTracking_ShouldRemoveProgress()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);

        // Act
        _service.StopTracking("task-001");
        var progress = _service.GetProgress("task-001");

        // Assert
        progress.Should().BeNull();
    }

    /// <summary>
    /// 停止跟踪后取消令牌应被释放
    /// </summary>
    [Fact]
    public void StopTracking_ShouldDisposeCancellationToken()
    {
        // Arrange
        _service.StartTracking("task-001", "plan-001", "测试", 100, 1000);

        // Act
        _service.StopTracking("task-001");
        var newToken = _service.GetCancellationToken("task-001");

        // Assert
        newToken.Should().Be(CancellationToken.None);
    }

    #endregion

    #region GetCancellationToken 测试

    /// <summary>
    /// 不存在的任务应返回 CancellationToken.None
    /// </summary>
    [Fact]
    public void GetCancellationToken_WithNonExistentTask_ShouldReturnNone()
    {
        // Act
        var token = _service.GetCancellationToken("non-existent");

        // Assert
        token.Should().Be(CancellationToken.None);
    }

    /// <summary>
    /// 空任务 ID 应返回 CancellationToken.None
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void GetCancellationToken_WithEmptyTaskId_ShouldReturnNone(string? taskId)
    {
        // Act
        var token = _service.GetCancellationToken(taskId!);

        // Assert
        token.Should().Be(CancellationToken.None);
    }

    #endregion
}
