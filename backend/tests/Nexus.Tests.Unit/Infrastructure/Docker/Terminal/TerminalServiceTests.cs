// TerminalService 单元测试
// 测试：容器未运行时返回 TERM_001、Docker 不可用时返回 TERM_002、
// Shell 不可用时返回 TERM_005、会话不存在时返回 TERM_003、
// 会话已关闭时返回 TERM_004、正常流程（创建/关闭/查询/检测）
// 使用 NSubstitute mock DockerClient
// _Requirements: 1.4, 1.5, 4.4_

using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Docker.Terminal;
using Nexus.Shared.Constants;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// TerminalService 单元测试。
/// 覆盖错误场景（TERM_001 ~ TERM_005）和正常流程（创建、关闭、查询、Shell 检测）。
/// 使用 NSubstitute mock IDockerClient，通过 internal 构造函数注入。
/// </summary>
public class TerminalServiceTests : IDisposable
{
    private readonly IDockerClient _mockDockerClient;
    private readonly IExecOperations _mockExecOps;
    private readonly IContainerOperations _mockContainerOps;
    private readonly ISystemOperations _mockSystemOps;
    private readonly ITerminalSessionManager _mockSessionManager;
    private readonly ILogger<TerminalService> _logger;
    private readonly TerminalService _service;

    /// <summary>
    /// 默认输出回调（不做任何处理）
    /// </summary>
    private static readonly Func<string, byte[], Task> NoOpOutput = (_, _) => Task.CompletedTask;

    public TerminalServiceTests()
    {
        _mockDockerClient = Substitute.For<IDockerClient>();
        _mockExecOps = Substitute.For<IExecOperations>();
        _mockContainerOps = Substitute.For<IContainerOperations>();
        _mockSystemOps = Substitute.For<ISystemOperations>();

        _mockDockerClient.Exec.Returns(_mockExecOps);
        _mockDockerClient.Containers.Returns(_mockContainerOps);
        _mockDockerClient.System.Returns(_mockSystemOps);

        _mockSessionManager = Substitute.For<ITerminalSessionManager>();
        _logger = NullLogger<TerminalService>.Instance;

        _service = new TerminalService(_mockDockerClient, _mockSessionManager, _logger);
    }

    public void Dispose() => _service.Dispose();

    /// <summary>
    /// 创建默认的终端会话请求
    /// </summary>
    private static CreateTerminalSessionRequest CreateDefaultRequest(
        string containerId = "container-abc123",
        string? shell = null,
        int cols = 120,
        int rows = 30,
        string? userId = "user-1",
        string? userName = "test-user") =>
        new(containerId, shell, cols, rows, userId, userName, "conn-001");

    /// <summary>
    /// 配置 Docker Ping 成功（Docker 服务可用）
    /// </summary>
    private void SetupDockerAvailable()
    {
        _mockSystemOps.PingAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
    }

    /// <summary>
    /// 配置 Docker Ping 失败（Docker 服务不可用）
    /// </summary>
    private void SetupDockerUnavailable()
    {
        _mockSystemOps.PingAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException("Docker 连接超时"));
    }

    /// <summary>
    /// 配置容器检查返回运行中的容器
    /// </summary>
    private void SetupContainerRunning(string containerId = "container-abc123", string containerName = "test-nginx")
    {
        _mockContainerOps.InspectContainerAsync(
            containerId,
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContainerInspectResponse
            {
                Name = $"/{containerName}",
                State = new ContainerState { Running = true }
            }));
    }

    /// <summary>
    /// 配置容器检查返回已停止的容器
    /// </summary>
    private void SetupContainerStopped(string containerId = "container-abc123")
    {
        _mockContainerOps.InspectContainerAsync(
            containerId,
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContainerInspectResponse
            {
                Name = "/test-nginx",
                State = new ContainerState { Running = false }
            }));
    }

    /// <summary>
    /// 配置容器不存在（抛出 DockerContainerNotFoundException）
    /// </summary>
    private void SetupContainerNotFound(string containerId = "container-abc123")
    {
        _mockContainerOps.InspectContainerAsync(
            containerId,
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new DockerContainerNotFoundException(
                System.Net.HttpStatusCode.NotFound, "容器不存在"));
    }

    /// <summary>
    /// 配置 exec 创建和启动成功（用于完整的 CreateSession 流程）。
    /// 使用计数器跟踪 execId 与 shell 的映射关系，支持 shell 可用性检测。
    /// </summary>
    private void SetupExecSuccess(HashSet<string>? availableShells = null)
    {
        availableShells ??= ["/bin/bash", "/bin/sh"];

        var execCounter = 0;
        var execIdToShell = new Dictionary<string, string>();

        _mockExecOps.ExecCreateContainerAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerExecCreateParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var parameters = callInfo.ArgAt<ContainerExecCreateParameters>(1);
                var shell = parameters.Cmd?.FirstOrDefault() ?? string.Empty;
                var execId = $"exec-{Interlocked.Increment(ref execCounter):D4}";
                lock (execIdToShell)
                {
                    execIdToShell[execId] = shell;
                }
                return Task.FromResult(new ContainerExecCreateResponse { ID = execId });
            });

        _mockExecOps.StartAndAttachContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var emptyStream = new MemoryStream(Array.Empty<byte>());
                return Task.FromResult(new MultiplexedStream(emptyStream, multiplexed: true));
            });

        _mockExecOps.InspectContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var execId = callInfo.ArgAt<string>(0);
                string shell;
                lock (execIdToShell)
                {
                    shell = execIdToShell.GetValueOrDefault(execId, string.Empty);
                }
                var exitCode = availableShells.Contains(shell) ? 0L : 1L;
                return Task.FromResult(new ContainerExecInspectResponse
                {
                    ExitCode = exitCode,
                    Running = true
                });
            });

        _mockExecOps.ResizeContainerExecTtyAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerResizeParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
    }

    #region 1. CreateSessionAsync - Docker 不可用时抛出 NexusException(TERM_002)

    /// <summary>
    /// Docker 服务不可用时，CreateSessionAsync 应抛出 NexusException，错误码为 TERM_002
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_DockerUnavailable_ShouldThrowTerm002()
    {
        // Arrange
        SetupDockerUnavailable();
        var request = CreateDefaultRequest();

        // Act
        var act = () => _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermDockerUnavailable);
        ex.Which.StatusCode.Should().Be(503);
        ex.Which.Message.Should().Contain("Docker 服务不可用");
    }

    #endregion

    #region 2. CreateSessionAsync - 容器不存在时抛出 NexusException(TERM_001)

    /// <summary>
    /// 容器不存在时（DockerContainerNotFoundException），
    /// CreateSessionAsync 应抛出 NexusException，错误码为 TERM_001
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_ContainerNotFound_ShouldThrowTerm001()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerNotFound();
        var request = CreateDefaultRequest();

        // Act
        var act = () => _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermContainerNotRunning);
        ex.Which.StatusCode.Should().Be(400);
        ex.Which.Message.Should().Contain("容器未运行");
    }

    #endregion

    #region 3. CreateSessionAsync - 容器未运行时抛出 NexusException(TERM_001)

    /// <summary>
    /// 容器存在但未运行时，CreateSessionAsync 应抛出 NexusException，错误码为 TERM_001
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_ContainerStopped_ShouldThrowTerm001()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerStopped();
        var request = CreateDefaultRequest();

        // Act
        var act = () => _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermContainerNotRunning);
        ex.Which.StatusCode.Should().Be(400);
    }

    #endregion

    #region 4. DetectShellAsync - 所有 shell 都不可用时抛出 NexusException(TERM_005)

    /// <summary>
    /// 容器中无任何可用 shell 时，DetectShellAsync 应抛出 NexusException，错误码为 TERM_005
    /// </summary>
    [Fact]
    public async Task DetectShellAsync_NoShellAvailable_ShouldThrowTerm005()
    {
        // Arrange - 所有 shell 都不可用
        SetupExecSuccess(availableShells: []);

        // Act
        var act = () => _service.DetectShellAsync("container-abc123");

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermShellUnavailable);
        ex.Which.StatusCode.Should().Be(400);
        ex.Which.Message.Should().Contain("无可用的 shell");
    }

    #endregion

    #region 5. WriteInputAsync - 会话不存在时抛出 NexusException(TERM_003)

    /// <summary>
    /// 会话不存在时，WriteInputAsync 应抛出 NexusException，错误码为 TERM_003
    /// </summary>
    [Fact]
    public async Task WriteInputAsync_SessionNotFound_ShouldThrowTerm003()
    {
        // Arrange - SessionManager 返回 null
        _mockSessionManager.GetSession("non-existent-session").Returns((ITerminalSession?)null);

        // Act
        var act = () => _service.WriteInputAsync("non-existent-session", [0x41]);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermSessionNotFound);
        ex.Which.StatusCode.Should().Be(404);
    }

    #endregion

    #region 6. ResizeAsync - 会话不存在时抛出 NexusException(TERM_003)

    /// <summary>
    /// 会话不存在时，ResizeAsync 应抛出 NexusException，错误码为 TERM_003
    /// </summary>
    [Fact]
    public async Task ResizeAsync_SessionNotFound_ShouldThrowTerm003()
    {
        // Arrange
        _mockSessionManager.GetSession("ghost-session").Returns((ITerminalSession?)null);

        // Act
        var act = () => _service.ResizeAsync("ghost-session", 80, 24);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermSessionNotFound);
        ex.Which.StatusCode.Should().Be(404);
    }

    #endregion

    #region 7. WriteInputAsync - 会话已关闭时抛出 NexusException(TERM_004)

    /// <summary>
    /// 会话已关闭（CancellationSource 已取消）时，WriteInputAsync 应抛出 NexusException，错误码为 TERM_004
    /// </summary>
    [Fact]
    public async Task WriteInputAsync_SessionClosed_ShouldThrowTerm004()
    {
        // Arrange - 创建一个已取消的会话
        var session = new TerminalSession
        {
            SessionId = "closed-session",
            ContainerId = "container-abc123",
            ContainerName = "test-nginx",
            Shell = "/bin/bash"
        };
        // 取消 CancellationSource 模拟会话已关闭
        await session.CancellationSource.CancelAsync();

        _mockSessionManager.GetSession("closed-session").Returns(session);

        // Act
        var act = () => _service.WriteInputAsync("closed-session", [0x41]);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermSessionClosed);
        ex.Which.StatusCode.Should().Be(410);
    }

    #endregion

    #region 8. CreateSessionAsync - 成功创建会话并返回正确的 DTO

    /// <summary>
    /// 正常流程：成功创建终端会话，返回包含正确信息的 TerminalSessionDto
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_ValidRequest_ShouldReturnCorrectDto()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess();

        var request = CreateDefaultRequest(
            containerId: "container-abc123",
            shell: "/bin/bash",
            cols: 100,
            rows: 40,
            userId: "user-42",
            userName: "admin");

        // Act
        var result = await _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        result.Should().NotBeNull();
        result.ContainerId.Should().Be("container-abc123");
        result.ContainerName.Should().Be("test-nginx");
        result.Shell.Should().Be("/bin/bash");
        result.Status.Should().Be("active");
        result.UserId.Should().Be("user-42");
        result.UserName.Should().Be("admin");
        result.SessionId.Should().NotBeNullOrWhiteSpace();
    }

    #endregion

    #region 9. CreateSessionAsync - 指定 shell 时使用指定的 shell

    /// <summary>
    /// 指定 shell 为 /bin/sh 时，创建的会话应使用 /bin/sh
    /// </summary>
    [Theory]
    [InlineData("/bin/bash")]
    [InlineData("/bin/sh")]
    public async Task CreateSessionAsync_WithSpecifiedShell_ShouldUseSpecifiedShell(string shell)
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess(availableShells: ["/bin/bash", "/bin/sh"]);

        var request = CreateDefaultRequest(shell: shell);

        // Act
        var result = await _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        result.Shell.Should().Be(shell);
    }

    #endregion

    #region 10. CreateSessionAsync - 未指定 shell 时自动检测

    /// <summary>
    /// 未指定 shell 时，应自动检测并使用优先级最高的可用 shell
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_WithoutShell_ShouldAutoDetect()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess(availableShells: ["/bin/bash", "/bin/sh"]);

        var request = CreateDefaultRequest(shell: null);

        // Act
        var result = await _service.CreateSessionAsync(request, NoOpOutput);

        // Assert - 应自动检测到 /bin/bash（优先级最高）
        result.Shell.Should().Be("/bin/bash");
    }

    /// <summary>
    /// 未指定 shell 且 bash 不可用时，应回退到 /bin/sh
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_WithoutShell_BashUnavailable_ShouldFallbackToSh()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess(availableShells: ["/bin/sh"]); // 只有 sh 可用

        var request = CreateDefaultRequest(shell: null);

        // Act
        var result = await _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        result.Shell.Should().Be("/bin/sh");
    }

    #endregion

    #region 11. DetectShellAsync - 优先返回 /bin/bash

    /// <summary>
    /// 当 /bin/bash 和 /bin/sh 都可用时，DetectShellAsync 应优先返回 /bin/bash
    /// </summary>
    [Fact]
    public async Task DetectShellAsync_BothAvailable_ShouldReturnBash()
    {
        // Arrange
        SetupExecSuccess(availableShells: ["/bin/bash", "/bin/sh"]);

        // Act
        var result = await _service.DetectShellAsync("container-abc123");

        // Assert
        result.Should().Be("/bin/bash");
    }

    #endregion

    #region 12. DetectShellAsync - bash 不可用时返回 /bin/sh

    /// <summary>
    /// 当 /bin/bash 不可用但 /bin/sh 可用时，DetectShellAsync 应返回 /bin/sh
    /// </summary>
    [Fact]
    public async Task DetectShellAsync_OnlyShAvailable_ShouldReturnSh()
    {
        // Arrange
        SetupExecSuccess(availableShells: ["/bin/sh"]);

        // Act
        var result = await _service.DetectShellAsync("container-abc123");

        // Assert
        result.Should().Be("/bin/sh");
    }

    #endregion

    #region 13. CloseSessionAsync - 成功关闭会话并从 SessionManager 注销

    /// <summary>
    /// 关闭存在的会话时，应调用 SessionManager.UnregisterSession
    /// </summary>
    [Fact]
    public async Task CloseSessionAsync_ExistingSession_ShouldUnregisterFromSessionManager()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "close-001",
            ContainerId = "container-abc123",
            ContainerName = "test-nginx",
            Shell = "/bin/bash",
            UserId = "user-1"
        };
        _mockSessionManager.GetSession("close-001").Returns(session);

        // Act
        await _service.CloseSessionAsync("close-001", "用户关闭");

        // Assert
        _mockSessionManager.Received(1).UnregisterSession("close-001");
    }

    #endregion

    #region 14. CloseSessionAsync - 关闭不存在的会话不抛异常

    /// <summary>
    /// 关闭不存在的会话时，不应抛出异常（仅记录警告日志）
    /// </summary>
    [Fact]
    public async Task CloseSessionAsync_NonExistentSession_ShouldNotThrow()
    {
        // Arrange
        _mockSessionManager.GetSession("ghost-session").Returns((ITerminalSession?)null);

        // Act
        var act = () => _service.CloseSessionAsync("ghost-session");

        // Assert
        await act.Should().NotThrowAsync();
    }

    /// <summary>
    /// 关闭不存在的会话时，不应调用 UnregisterSession
    /// </summary>
    [Fact]
    public async Task CloseSessionAsync_NonExistentSession_ShouldNotCallUnregister()
    {
        // Arrange
        _mockSessionManager.GetSession("ghost-session").Returns((ITerminalSession?)null);

        // Act
        await _service.CloseSessionAsync("ghost-session");

        // Assert
        _mockSessionManager.DidNotReceive().UnregisterSession(Arg.Any<string>());
    }

    #endregion

    #region 15. GetActiveSessionsAsync - 返回所有活跃会话

    /// <summary>
    /// GetActiveSessionsAsync 应返回 SessionManager 中所有活跃会话的 DTO 列表
    /// </summary>
    [Fact]
    public async Task GetActiveSessionsAsync_ShouldReturnAllActiveSessions()
    {
        // Arrange
        var sessions = new List<ITerminalSession>
        {
            new TerminalSession
            {
                SessionId = "s1", ContainerId = "c1", ContainerName = "nginx",
                Shell = "/bin/bash", UserId = "u1", UserName = "admin"
            },
            new TerminalSession
            {
                SessionId = "s2", ContainerId = "c2", ContainerName = "redis",
                Shell = "/bin/sh", UserId = "u2", UserName = "user"
            }
        };
        _mockSessionManager.GetAllSessions().Returns(sessions.AsReadOnly());

        // Act
        var result = await _service.GetActiveSessionsAsync();

        // Assert
        result.Should().HaveCount(2);
        result[0].SessionId.Should().Be("s1");
        result[0].ContainerName.Should().Be("nginx");
        result[1].SessionId.Should().Be("s2");
        result[1].ContainerName.Should().Be("redis");
    }

    /// <summary>
    /// 无活跃会话时，GetActiveSessionsAsync 应返回空列表
    /// </summary>
    [Fact]
    public async Task GetActiveSessionsAsync_NoSessions_ShouldReturnEmptyList()
    {
        // Arrange
        _mockSessionManager.GetAllSessions()
            .Returns(new List<ITerminalSession>().AsReadOnly());

        // Act
        var result = await _service.GetActiveSessionsAsync();

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region 16. GetSessionAsync - 返回指定会话

    /// <summary>
    /// GetSessionAsync 应返回指定会话的 DTO
    /// </summary>
    [Fact]
    public async Task GetSessionAsync_ExistingSession_ShouldReturnDto()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "get-001",
            ContainerId = "container-abc123",
            ContainerName = "test-nginx",
            Shell = "/bin/bash",
            UserId = "user-1",
            UserName = "admin"
        };
        _mockSessionManager.GetSession("get-001").Returns(session);

        // Act
        var result = await _service.GetSessionAsync("get-001");

        // Assert
        result.Should().NotBeNull();
        result!.SessionId.Should().Be("get-001");
        result.ContainerId.Should().Be("container-abc123");
        result.ContainerName.Should().Be("test-nginx");
        result.Shell.Should().Be("/bin/bash");
        result.UserId.Should().Be("user-1");
    }

    #endregion

    #region 17. GetSessionAsync - 会话不存在时返回 null

    /// <summary>
    /// 会话不存在时，GetSessionAsync 应返回 null
    /// </summary>
    [Fact]
    public async Task GetSessionAsync_NonExistentSession_ShouldReturnNull()
    {
        // Arrange
        _mockSessionManager.GetSession("non-existent").Returns((ITerminalSession?)null);

        // Act
        var result = await _service.GetSessionAsync("non-existent");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region 18. GetSessionHistory - 返回历史数据

    /// <summary>
    /// GetSessionHistory 应委托给 SessionManager.GetHistory
    /// </summary>
    [Fact]
    public void GetSessionHistory_ShouldDelegateToSessionManager()
    {
        // Arrange
        var historyData = new byte[] { 0x48, 0x65, 0x6C, 0x6C, 0x6F }; // "Hello"
        _mockSessionManager.GetHistory("hist-001").Returns(historyData);

        // Act
        var result = _service.GetSessionHistory("hist-001");

        // Assert
        result.Should().Equal(historyData);
    }

    /// <summary>
    /// 会话不存在时，GetSessionHistory 应返回 SessionManager 返回的空数组
    /// </summary>
    [Fact]
    public void GetSessionHistory_NonExistentSession_ShouldReturnEmpty()
    {
        // Arrange
        _mockSessionManager.GetHistory("ghost").Returns(Array.Empty<byte>());

        // Act
        var result = _service.GetSessionHistory("ghost");

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region 19. IsSessionAliveAsync - 会话不存在时返回 false

    /// <summary>
    /// 会话不存在时，IsSessionAliveAsync 应返回 false
    /// </summary>
    [Fact]
    public async Task IsSessionAliveAsync_SessionNotFound_ShouldReturnFalse()
    {
        // Arrange
        _mockSessionManager.GetSession("ghost").Returns((ITerminalSession?)null);

        // Act
        var result = await _service.IsSessionAliveAsync("ghost");

        // Assert
        result.Should().BeFalse();
    }

    /// <summary>
    /// 会话存在但 ExecId 为空时，IsSessionAliveAsync 应返回 false
    /// </summary>
    [Fact]
    public async Task IsSessionAliveAsync_EmptyExecId_ShouldReturnFalse()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "alive-001",
            ExecId = string.Empty
        };
        _mockSessionManager.GetSession("alive-001").Returns(session);

        // Act
        var result = await _service.IsSessionAliveAsync("alive-001");

        // Assert
        result.Should().BeFalse();
    }

    /// <summary>
    /// exec 实例仍在运行时，IsSessionAliveAsync 应返回 true
    /// </summary>
    [Fact]
    public async Task IsSessionAliveAsync_ExecRunning_ShouldReturnTrue()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "alive-002",
            ExecId = "exec-0001"
        };
        _mockSessionManager.GetSession("alive-002").Returns(session);

        _mockExecOps.InspectContainerExecAsync("exec-0001", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContainerExecInspectResponse { Running = true }));

        // Act
        var result = await _service.IsSessionAliveAsync("alive-002");

        // Assert
        result.Should().BeTrue();
    }

    /// <summary>
    /// exec 实例已停止时，IsSessionAliveAsync 应返回 false
    /// </summary>
    [Fact]
    public async Task IsSessionAliveAsync_ExecStopped_ShouldReturnFalse()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "alive-003",
            ExecId = "exec-0002"
        };
        _mockSessionManager.GetSession("alive-003").Returns(session);

        _mockExecOps.InspectContainerExecAsync("exec-0002", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContainerExecInspectResponse { Running = false }));

        // Act
        var result = await _service.IsSessionAliveAsync("alive-003");

        // Assert
        result.Should().BeFalse();
    }

    /// <summary>
    /// Docker API 异常时，IsSessionAliveAsync 应返回 false（不抛异常）
    /// </summary>
    [Fact]
    public async Task IsSessionAliveAsync_DockerApiException_ShouldReturnFalse()
    {
        // Arrange
        var session = new TerminalSession
        {
            SessionId = "alive-004",
            ExecId = "exec-0003"
        };
        _mockSessionManager.GetSession("alive-004").Returns(session);

        _mockExecOps.InspectContainerExecAsync("exec-0003", Arg.Any<CancellationToken>())
            .ThrowsAsync(new DockerApiException(System.Net.HttpStatusCode.InternalServerError, "Docker API 错误"));

        // Act
        var result = await _service.IsSessionAliveAsync("alive-004");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region 20. CreateSessionAsync - 注册会话到 SessionManager

    /// <summary>
    /// 成功创建会话后，应调用 SessionManager.RegisterSession
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_Success_ShouldRegisterSession()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess();

        var request = CreateDefaultRequest(shell: "/bin/bash");

        // Act
        await _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        _mockSessionManager.Received(1).RegisterSession(Arg.Any<ITerminalSession>());
    }

    #endregion

    #region 21. CreateSessionAsync - 指定的 shell 不可用时抛出 TERM_005

    /// <summary>
    /// 指定的 shell 在容器中不可用时，应抛出 NexusException(TERM_005)
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_SpecifiedShellUnavailable_ShouldThrowTerm005()
    {
        // Arrange
        SetupDockerAvailable();
        SetupContainerRunning();
        SetupExecSuccess(availableShells: ["/bin/sh"]); // 只有 sh 可用

        var request = CreateDefaultRequest(shell: "/bin/zsh"); // 指定 zsh

        // Act
        var act = () => _service.CreateSessionAsync(request, NoOpOutput);

        // Assert
        var ex = await act.Should().ThrowAsync<NexusException>();
        ex.Which.ErrorCode.Should().Be(ErrorCodes.TermShellUnavailable);
        ex.Which.StatusCode.Should().Be(400);
        ex.Which.Message.Should().Contain("/bin/zsh");
    }

    #endregion

    #region 22. CreateSessionAsync - 参数验证

    /// <summary>
    /// request 为 null 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_NullRequest_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => _service.CreateSessionAsync(null!, NoOpOutput);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    /// <summary>
    /// onOutput 回调为 null 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public async Task CreateSessionAsync_NullOnOutput_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => _service.CreateSessionAsync(CreateDefaultRequest(), null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    #endregion

    #region 23. WriteInputAsync - 参数验证

    /// <summary>
    /// sessionId 为空时应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task WriteInputAsync_EmptyOrNullSessionId_ShouldThrowArgumentException(string? sessionId)
    {
        // Act
        var act = () => _service.WriteInputAsync(sessionId!, [0x41]);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>
    /// data 为 null 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public async Task WriteInputAsync_NullData_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => _service.WriteInputAsync("session-001", null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    #endregion

    #region 24. ResizeAsync - 参数验证

    /// <summary>
    /// sessionId 为空时应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ResizeAsync_EmptyOrNullSessionId_ShouldThrowArgumentException(string? sessionId)
    {
        // Act
        var act = () => _service.ResizeAsync(sessionId!, 80, 24);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    #endregion

    #region 25. DetectShellAsync - 参数验证

    /// <summary>
    /// containerId 为空时应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task DetectShellAsync_EmptyOrNullContainerId_ShouldThrowArgumentException(string? containerId)
    {
        // Act
        var act = () => _service.DetectShellAsync(containerId!);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    #endregion

    #region 26. CloseSessionAsync - 参数验证

    /// <summary>
    /// sessionId 为空时应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task CloseSessionAsync_EmptyOrNullSessionId_ShouldThrowArgumentException(string? sessionId)
    {
        // Act
        var act = () => _service.CloseSessionAsync(sessionId!);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    #endregion
}
