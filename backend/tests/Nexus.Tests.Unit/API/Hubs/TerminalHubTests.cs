// TerminalHub 单元测试
// 测试 TerminalHub 的各个方法，使用 NSubstitute mock 所有依赖
// Requirements: 2.1, 2.2, 3.2, 5.7, 7.2

using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.API.Hubs;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Nexus.Tests.Unit.API.Hubs;

/// <summary>
/// TerminalHub 单元测试。
/// 通过 mock ITerminalService、ITerminalSessionManager 和 SignalR Hub 上下文，
/// 验证 Hub 方法的行为正确性。
///
/// 测试场景：
/// - 连接/断开事件处理
/// - 会话创建/关闭流程
/// - Resize 消息转发
/// - 历史数据发送
/// - 输入数据 Base64 解码
///
/// Requirements: 2.1, 2.2, 3.2, 5.7, 7.2
/// </summary>
public class TerminalHubTests : IDisposable
{
    private readonly ITerminalService _mockTerminalService;
    private readonly ITerminalSessionManager _mockSessionManager;
    private readonly ILogger<TerminalHub> _logger;
    private readonly HubCallerContext _mockHubContext;
    private readonly IHubCallerClients<ITerminalHubClient> _mockClients;
    private readonly ITerminalHubClient _mockCallerClient;
    private readonly TerminalHub _hub;

    /// <summary>
    /// 默认测试连接 ID
    /// </summary>
    private const string TestConnectionId = "conn-test-001";

    /// <summary>
    /// 默认测试用户 ID
    /// </summary>
    private const string TestUserId = "user-001";

    /// <summary>
    /// 默认测试用户名
    /// </summary>
    private const string TestUserName = "admin-user";

    public TerminalHubTests()
    {
        _mockTerminalService = Substitute.For<ITerminalService>();
        _mockSessionManager = Substitute.For<ITerminalSessionManager>();
        _logger = NullLogger<TerminalHub>.Instance;

        // 会话归属：默认让被请求的会话都属于当前测试用户，
        // 既有用例继续聚焦“转发/错误处理”；越权路径由专门用例覆盖。
        _mockTerminalService.GetSessionAsync(Arg.Any<string>())
            .Returns(ci => Task.FromResult<TerminalSessionDto?>(new TerminalSessionDto(
                ci.ArgAt<string>(0), "container-1", "test-container", "bash", "active",
                DateTime.UtcNow, TestUserId, TestUserName)));

        // 创建 Hub 实例
        _hub = new TerminalHub(_mockTerminalService, _mockSessionManager, _logger);

        // Mock Hub 上下文
        _mockHubContext = Substitute.For<HubCallerContext>();
        _mockHubContext.ConnectionId.Returns(TestConnectionId);

        // Mock ClaimsPrincipal（管理员用户）
        SetupUserClaims(TestUserId, TestUserName, "Admin");

        // Mock IHubCallerClients<ITerminalHubClient>
        _mockClients = Substitute.For<IHubCallerClients<ITerminalHubClient>>();
        _mockCallerClient = Substitute.For<ITerminalHubClient>();
        _mockClients.Caller.Returns(_mockCallerClient);
        _mockClients.Client(Arg.Any<string>()).Returns(_mockCallerClient);

        // 通过反射设置 Hub 的 Context 和 Clients 属性（只读属性）
        // Context 在基类 Hub 上声明，无歧义
        var contextProperty = typeof(Hub).GetProperty("Context")!;
        contextProperty.SetValue(_hub, _mockHubContext);

        // Clients 在 Hub 和 Hub<T> 上都有声明，使用 DeclaredOnly 避免 AmbiguousMatchException
        var clientsProperty = typeof(Hub<ITerminalHubClient>)
            .GetProperty("Clients", System.Reflection.BindingFlags.Instance |
                                     System.Reflection.BindingFlags.Public |
                                     System.Reflection.BindingFlags.DeclaredOnly)!;
        clientsProperty.SetValue(_hub, _mockClients);
    }

    public void Dispose()
    {
        _hub.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 设置用户 Claims（用于模拟不同用户身份）
    /// </summary>
    private void SetupUserClaims(string? userId, string? userName, string role)
    {
        var claims = new List<Claim>();
        if (userId != null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
        if (userName != null)
            claims.Add(new Claim(ClaimTypes.Name, userName));
        claims.Add(new Claim(ClaimTypes.Role, role));

        var identity = new ClaimsIdentity(claims, "test");
        var principal = new ClaimsPrincipal(identity);
        _mockHubContext.User.Returns(principal);
    }

    #region 连接/断开事件测试

    /// <summary>
    /// 测试 1: OnConnectedAsync - 正常连接，记录用户映射。
    /// 验证管理员用户连接时不会中止连接。
    /// Requirements: 6.1, 6.2
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_WithValidUser_ShouldNotAbortConnection()
    {
        // Act
        await _hub.OnConnectedAsync();

        // Assert - 不应调用 Abort
        _mockHubContext.DidNotReceive().Abort();
    }

    /// <summary>
    /// 测试 2: OnConnectedAsync - 无用户 ID 时中止连接。
    /// 当 ClaimsPrincipal 中没有 NameIdentifier claim 时，应调用 Context.Abort()。
    /// Requirements: 6.1
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_WithoutUserId_ShouldAbortConnection()
    {
        // Arrange - 设置无用户 ID 的 Claims
        SetupUserClaims(null, TestUserName, "Admin");

        // Act
        await _hub.OnConnectedAsync();

        // Assert - 应调用 Abort
        _mockHubContext.Received(1).Abort();
    }

    /// <summary>
    /// 测试 3: OnDisconnectedAsync - 正常断开，启动延迟清理。
    /// 验证断开连接后不会立即清理会话（60 秒延迟）。
    /// Requirements: 9.4
    /// </summary>
    [Fact]
    public async Task OnDisconnectedAsync_ShouldNotImmediatelyCleanupSessions()
    {
        // Arrange - 先连接
        await _hub.OnConnectedAsync();

        // Act - 断开连接
        await _hub.OnDisconnectedAsync(null);

        // Assert - 不应立即调用 CleanupUserSessionsAsync（有 60 秒延迟）
        await _mockSessionManager.DidNotReceive().CleanupUserSessionsAsync(Arg.Any<string>());
    }

    /// <summary>
    /// 测试 3b: OnDisconnectedAsync - 异常断开也应启动延迟清理。
    /// Requirements: 9.4
    /// </summary>
    [Fact]
    public async Task OnDisconnectedAsync_WithException_ShouldNotImmediatelyCleanup()
    {
        // Arrange - 先连接
        await _hub.OnConnectedAsync();

        // Act - 异常断开
        await _hub.OnDisconnectedAsync(new InvalidOperationException("连接异常"));

        // Assert - 不应立即清理
        await _mockSessionManager.DidNotReceive().CleanupUserSessionsAsync(Arg.Any<string>());
    }

    #endregion

    #region 会话创建测试

    /// <summary>
    /// 测试 4: CreateSession - 成功创建会话，调用 SessionCreated。
    /// 验证创建成功后通过 Clients.Caller.SessionCreated 通知客户端。
    /// Requirements: 2.1, 2.2
    /// </summary>
    [Fact]
    public async Task CreateSession_Success_ShouldCallSessionCreated()
    {
        // Arrange
        var request = new CreateTerminalSessionRequest(
            ContainerId: "container-abc123",
            Shell: "/bin/bash",
            Cols: 120,
            Rows: 30);

        var expectedSession = new TerminalSessionDto(
            SessionId: "session-001",
            ContainerId: "container-abc123",
            ContainerName: "my-app",
            Shell: "/bin/bash",
            Status: "active",
            CreatedAt: DateTime.UtcNow,
            UserId: TestUserId,
            UserName: TestUserName);

        _mockTerminalService.CreateSessionAsync(
            Arg.Any<CreateTerminalSessionRequest>(),
            Arg.Any<Func<string, byte[], Task>>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedSession);

        // Act
        await _hub.CreateSession(request);

        // Assert - 应通知客户端会话创建成功
        await _mockCallerClient.Received(1).SessionCreated(expectedSession);
    }

    /// <summary>
    /// 测试 5: CreateSession - 创建失败时调用 SessionError。
    /// 验证 TerminalService 抛出异常时，通过 SessionError 通知客户端。
    /// Requirements: 2.1
    /// </summary>
    [Fact]
    public async Task CreateSession_Failure_ShouldCallSessionError()
    {
        // Arrange
        var request = new CreateTerminalSessionRequest(
            ContainerId: "container-not-running",
            Shell: "/bin/bash");

        var errorMessage = "容器未运行，无法创建终端会话 (TERM_001)";
        _mockTerminalService.CreateSessionAsync(
            Arg.Any<CreateTerminalSessionRequest>(),
            Arg.Any<Func<string, byte[], Task>>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException(errorMessage));

        // Act
        await _hub.CreateSession(request);

        // Assert - 应通知客户端错误，sessionId 为空字符串
        await _mockCallerClient.Received(1).SessionError(string.Empty, errorMessage);
        // 不应调用 SessionCreated
        await _mockCallerClient.DidNotReceive().SessionCreated(Arg.Any<TerminalSessionDto>());
    }

    /// <summary>
    /// 测试 6: CreateSession - 请求中注入了正确的 UserId、UserName、ConnectionId。
    /// 验证 Hub 从 Context.User 提取用户信息并注入到请求中。
    /// Requirements: 2.1, 6.1
    /// </summary>
    [Fact]
    public async Task CreateSession_ShouldEnrichRequestWithUserInfo()
    {
        // Arrange
        var request = new CreateTerminalSessionRequest(
            ContainerId: "container-abc123",
            Shell: "/bin/bash",
            Cols: 80,
            Rows: 24);

        CreateTerminalSessionRequest? capturedRequest = null;

        _mockTerminalService.CreateSessionAsync(
            Arg.Do<CreateTerminalSessionRequest>(r => capturedRequest = r),
            Arg.Any<Func<string, byte[], Task>>(),
            Arg.Any<CancellationToken>())
            .Returns(new TerminalSessionDto(
                "session-001", "container-abc123", "my-app",
                "/bin/bash", "active", DateTime.UtcNow,
                TestUserId, TestUserName));

        // Act
        await _hub.CreateSession(request);

        // Assert - 验证请求中注入了用户信息
        capturedRequest.Should().NotBeNull();
        capturedRequest!.UserId.Should().Be(TestUserId);
        capturedRequest.UserName.Should().Be(TestUserName);
        capturedRequest.ConnectionId.Should().Be(TestConnectionId);
        // 原始请求参数应保持不变
        capturedRequest.ContainerId.Should().Be("container-abc123");
        capturedRequest.Shell.Should().Be("/bin/bash");
        capturedRequest.Cols.Should().Be(80);
        capturedRequest.Rows.Should().Be(24);
    }

    #endregion

    #region 输入发送测试

    /// <summary>
    /// 测试 7: SendInput - 正确解码 Base64 并调用 WriteInputAsync。
    /// 验证 Base64 编码的输入数据被正确解码后传递给 TerminalService。
    /// Requirements: 2.1, 2.3
    /// </summary>
    [Fact]
    public async Task SendInput_ValidBase64_ShouldDecodeAndCallWriteInput()
    {
        // Arrange
        var originalData = "ls\n"u8.ToArray(); // "ls\n"
        var base64Data = Convert.ToBase64String(originalData);
        var sessionId = "session-001";

        byte[]? capturedData = null;
        _mockTerminalService.WriteInputAsync(
            Arg.Any<string>(),
            Arg.Do<byte[]>(d => capturedData = d),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await _hub.SendInput(sessionId, base64Data);

        // Assert
        await _mockTerminalService.Received(1).WriteInputAsync(
            sessionId,
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>());
        capturedData.Should().NotBeNull();
        capturedData.Should().BeEquivalentTo(originalData);
    }

    /// <summary>
    /// 测试 8: SendInput - Base64 格式无效时调用 SessionError。
    /// 验证无效的 Base64 字符串触发 FormatException 并通知客户端错误。
    /// Requirements: 2.3
    /// </summary>
    [Fact]
    public async Task SendInput_InvalidBase64_ShouldCallSessionError()
    {
        // Arrange
        var sessionId = "session-001";
        var invalidBase64 = "这不是有效的Base64!!!@@@";

        // Act
        await _hub.SendInput(sessionId, invalidBase64);

        // Assert - 应通知客户端 Base64 解码失败
        await _mockCallerClient.Received(1).SessionError(
            sessionId,
            Arg.Is<string>(msg => msg.Contains("Base64")));
        // 不应调用 WriteInputAsync
        await _mockTerminalService.DidNotReceive().WriteInputAsync(
            Arg.Any<string>(),
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// 测试 2d: CreateSession —— 会话按连接登记，断开清理只作用于本连接。
    /// 回归背景：旧实现按 userId 清理全部会话，同一用户多标签页时
    /// 关掉一个标签会在 60 秒后把另一个标签正在用的终端一起关掉。
    /// </summary>
    [Fact]
    public async Task CreateSession_ShouldRegisterSessionUnderCallerConnectionOnly()
    {
        TerminalConnectionSessions.Clear();
        _mockTerminalService.CreateSessionAsync(
                Arg.Any<CreateTerminalSessionRequest>(), Arg.Any<Func<string, byte[], Task>>())
            .Returns(Task.FromResult(new TerminalSessionDto(
                "sess-of-conn", "container-1", "test-container", "bash", "active",
                DateTime.UtcNow, TestUserId, TestUserName)));

        await _hub.CreateSession(new CreateTerminalSessionRequest(ContainerId: "container-1"));

        TerminalConnectionSessions.PeekSessions(TestConnectionId).Should().Contain("sess-of-conn",
            "本连接创建的会话必须登记在自己名下");

        // 另一个连接取自己的会话时不应带走本连接的会话
        var otherConnectionSessions = TerminalConnectionSessions.TakeSessions("conn-other");
        otherConnectionSessions.Should().BeEmpty();
        TerminalConnectionSessions.PeekSessions(TestConnectionId).Should().Contain("sess-of-conn",
            "清理他人连接不能移除本连接的登记");

        TerminalConnectionSessions.TakeSessions(TestConnectionId).Should().Contain("sess-of-conn");
        TerminalConnectionSessions.PeekSessions(TestConnectionId).Should().BeEmpty("取出后登记应被移除");
    }

    /// <summary>
    /// 测试 8c: 他人会话 —— 不允许注入输入（否则管理员之间可互相操作 shell）。
    /// </summary>
    [Fact]
    public async Task SendInput_WithOtherUsersSession_ShouldBeRejectedAndNotForwarded()
    {
        // Arrange
        var sessionId = "session-of-other-admin";
        var base64Data = Convert.ToBase64String("rm -rf /\n"u8.ToArray());
        _mockTerminalService.GetSessionAsync(sessionId)
            .Returns(Task.FromResult<TerminalSessionDto?>(new TerminalSessionDto(
                sessionId, "container-9", "other-container", "bash", "active",
                DateTime.UtcNow, "another-user", "another-admin")));

        // Act
        await _hub.SendInput(sessionId, base64Data);

        // Assert
        await _mockTerminalService.DidNotReceive().WriteInputAsync(
            Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        await _mockCallerClient.Received(1).SessionError(
            sessionId, Arg.Is<string>(msg => msg.Contains("无权")));
    }

    /// <summary>
    /// 测试 8b: SendInput - WriteInputAsync 抛出异常时调用 SessionError。
    /// Requirements: 2.1
    /// </summary>
    [Fact]
    public async Task SendInput_ServiceThrows_ShouldCallSessionError()
    {
        // Arrange
        var sessionId = "session-001";
        var base64Data = Convert.ToBase64String("A"u8.ToArray());
        var errorMessage = "终端会话不存在 (TERM_003)";

        _mockTerminalService.WriteInputAsync(
            Arg.Any<string>(),
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException(errorMessage));

        // Act
        await _hub.SendInput(sessionId, base64Data);

        // Assert
        await _mockCallerClient.Received(1).SessionError(sessionId, errorMessage);
    }

    #endregion

    #region 终端大小调整测试

    /// <summary>
    /// 测试 9: ResizeTerminal - 正确调用 ResizeAsync。
    /// 验证 Hub 将 cols 和 rows 参数正确传递给 TerminalService。
    /// Requirements: 3.2
    /// </summary>
    [Fact]
    public async Task ResizeTerminal_Success_ShouldCallResizeAsync()
    {
        // Arrange
        var sessionId = "session-001";
        var cols = 160;
        var rows = 48;

        _mockTerminalService.ResizeAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await _hub.ResizeTerminal(sessionId, cols, rows);

        // Assert
        await _mockTerminalService.Received(1).ResizeAsync(
            sessionId, cols, rows, Arg.Any<CancellationToken>());
        // 不应调用 SessionError
        await _mockCallerClient.DidNotReceive().SessionError(
            Arg.Any<string>(), Arg.Any<string>());
    }

    /// <summary>
    /// 测试 10: ResizeTerminal - 失败时调用 SessionError。
    /// 验证 TerminalService.ResizeAsync 抛出异常时通知客户端。
    /// Requirements: 3.2
    /// </summary>
    [Fact]
    public async Task ResizeTerminal_Failure_ShouldCallSessionError()
    {
        // Arrange
        var sessionId = "session-001";
        var errorMessage = "终端会话不存在 (TERM_003)";

        _mockTerminalService.ResizeAsync(
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException(errorMessage));

        // Act
        await _hub.ResizeTerminal(sessionId, 120, 30);

        // Assert
        await _mockCallerClient.Received(1).SessionError(sessionId, errorMessage);
    }

    #endregion

    #region 会话关闭测试

    /// <summary>
    /// 测试 11: CloseSession - 成功关闭并调用 SessionClosed。
    /// 验证关闭成功后通过 Clients.Caller.SessionClosed 通知客户端。
    /// Requirements: 5.7
    /// </summary>
    [Fact]
    public async Task CloseSession_Success_ShouldCallSessionClosed()
    {
        // Arrange
        var sessionId = "session-001";

        _mockTerminalService.CloseSessionAsync(
            Arg.Any<string>(),
            Arg.Any<string>())
            .Returns(Task.CompletedTask);

        // Act
        await _hub.CloseSession(sessionId);

        // Assert
        await _mockTerminalService.Received(1).CloseSessionAsync(sessionId, "用户关闭");
        await _mockCallerClient.Received(1).SessionClosed(sessionId, "用户关闭");
        // 不应调用 SessionError
        await _mockCallerClient.DidNotReceive().SessionError(
            Arg.Any<string>(), Arg.Any<string>());
    }

    /// <summary>
    /// 测试 12: CloseSession - 失败时调用 SessionError。
    /// 验证 TerminalService.CloseSessionAsync 抛出异常时通知客户端。
    /// Requirements: 5.7
    /// </summary>
    [Fact]
    public async Task CloseSession_Failure_ShouldCallSessionError()
    {
        // Arrange
        var sessionId = "session-not-exist";
        var errorMessage = "终端会话不存在 (TERM_003)";

        _mockTerminalService.CloseSessionAsync(
            Arg.Any<string>(),
            Arg.Any<string>())
            .ThrowsAsync(new KeyNotFoundException(errorMessage));

        // Act
        await _hub.CloseSession(sessionId);

        // Assert
        await _mockCallerClient.Received(1).SessionError(sessionId, errorMessage);
        // 不应调用 SessionClosed
        await _mockCallerClient.DidNotReceive().SessionClosed(
            Arg.Any<string>(), Arg.Any<string>());
    }

    #endregion

    #region 获取会话列表测试

    /// <summary>
    /// 测试 13: GetSessions - 返回所有活跃会话。
    /// 验证 Hub 获取会话列表后逐个通过 SessionCreated 发送给客户端。
    /// Requirements: 7.2
    /// </summary>
    [Fact]
    public async Task GetSessions_ShouldReturnAllActiveSessions()
    {
        // Arrange
        var sessions = new List<TerminalSessionDto>
        {
            new("session-001", "container-a", "app-a", "/bin/bash", "active",
                DateTime.UtcNow.AddMinutes(-10), TestUserId, TestUserName),
            new("session-002", "container-b", "app-b", "/bin/sh", "active",
                DateTime.UtcNow.AddMinutes(-5), TestUserId, TestUserName),
            new("session-003", "container-c", "app-c", "/bin/zsh", "active",
                DateTime.UtcNow.AddMinutes(-1), TestUserId, TestUserName)
        };

        _mockTerminalService.GetActiveSessionsAsync()
            .Returns(Task.FromResult<IReadOnlyList<TerminalSessionDto>>(sessions));

        // Act
        await _hub.GetSessions();

        // Assert - 应为每个会话调用一次 SessionCreated
        await _mockCallerClient.Received(3).SessionCreated(Arg.Any<TerminalSessionDto>());
        await _mockCallerClient.Received(1).SessionCreated(sessions[0]);
        await _mockCallerClient.Received(1).SessionCreated(sessions[1]);
        await _mockCallerClient.Received(1).SessionCreated(sessions[2]);
        _mockTerminalService.Received(3).RebindOutputCallback(
            Arg.Any<string>(), TestConnectionId, Arg.Any<Func<string, byte[], Task>>());
    }

    /// <summary>
    /// 测试 13b: GetSessions - 无活跃会话时不调用 SessionCreated。
    /// </summary>
    [Fact]
    public async Task GetSessions_Empty_ShouldNotCallSessionCreated()
    {
        // Arrange
        _mockTerminalService.GetActiveSessionsAsync()
            .Returns(Task.FromResult<IReadOnlyList<TerminalSessionDto>>(
                []));

        // Act
        await _hub.GetSessions();

        // Assert
        await _mockCallerClient.DidNotReceive().SessionCreated(Arg.Any<TerminalSessionDto>());
        await _mockCallerClient.DidNotReceive().SessionError(
            Arg.Any<string>(), Arg.Any<string>());
    }

    /// <summary>
    /// 测试 13c: GetSessions - 服务异常时调用 SessionError。
    /// </summary>
    [Fact]
    public async Task GetSessions_Failure_ShouldCallSessionError()
    {
        // Arrange
        var errorMessage = "获取会话列表失败";
        _mockTerminalService.GetActiveSessionsAsync()
            .ThrowsAsync(new Exception(errorMessage));

        // Act
        await _hub.GetSessions();

        // Assert
        await _mockCallerClient.Received(1).SessionError(string.Empty, errorMessage);
    }

    #endregion

    [Fact]
    public void TerminalConnectionSessions_Transfer应把清理归属迁移到新连接()
    {
        TerminalConnectionSessions.Clear();
        TerminalConnectionSessions.Register("old-connection", "session-1");

        TerminalConnectionSessions.Transfer("session-1", "new-connection");

        TerminalConnectionSessions.PeekSessions("old-connection").Should().BeEmpty();
        TerminalConnectionSessions.TakeSessions("new-connection").Should().Contain("session-1");
    }

    #region 输出回调测试

    /// <summary>
    /// 测试: CreateSession 的 onOutput 回调应将数据 Base64 编码后通过 ReceiveOutput 推送。
    /// 验证 Hub 设置的输出回调正确地将 byte[] 转为 Base64 字符串。
    /// Requirements: 2.2, 2.3
    /// </summary>
    [Fact]
    public async Task CreateSession_OutputCallback_ShouldBase64EncodeAndPush()
    {
        // Arrange
        var request = new CreateTerminalSessionRequest(
            ContainerId: "container-abc123",
            Shell: "/bin/bash");

        Func<string, byte[], Task>? capturedOnOutput = null;

        _mockTerminalService.CreateSessionAsync(
            Arg.Any<CreateTerminalSessionRequest>(),
            Arg.Do<Func<string, byte[], Task>>(cb => capturedOnOutput = cb),
            Arg.Any<CancellationToken>())
            .Returns(new TerminalSessionDto(
                "session-001", "container-abc123", "my-app",
                "/bin/bash", "active", DateTime.UtcNow,
                TestUserId, TestUserName));

        // Act - 创建会话以捕获回调
        await _hub.CreateSession(request);

        // Assert - 回调应被捕获
        capturedOnOutput.Should().NotBeNull();

        // 模拟终端输出
        var outputData = "Hello"u8.ToArray(); // "Hello"
        var expectedBase64 = Convert.ToBase64String(outputData);

        await capturedOnOutput!("session-001", outputData);

        // 验证通过 ReceiveOutput 推送了 Base64 编码的数据
        await _mockCallerClient.Received(1).ReceiveOutput("session-001", expectedBase64);
    }

    #endregion

    #region 连接重连取消清理测试

    /// <summary>
    /// 测试: 用户断开后重连应取消延迟清理定时器。
    /// 验证 OnConnectedAsync 中取消之前的清理 CancellationTokenSource。
    /// Requirements: 5.5, 5.6, 9.4
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_AfterDisconnect_ShouldCancelCleanupTimer()
    {
        // Arrange - 先连接再断开
        await _hub.OnConnectedAsync();
        await _hub.OnDisconnectedAsync(null);

        // Act - 重新连接（模拟新的连接 ID）
        var newConnectionId = "conn-test-002";
        _mockHubContext.ConnectionId.Returns(newConnectionId);
        await _hub.OnConnectedAsync();

        // Assert - 不应清理会话（清理定时器已被取消）
        // 等待一小段时间确认清理未执行
        await Task.Delay(100);
        await _mockSessionManager.DidNotReceive().CleanupUserSessionsAsync(Arg.Any<string>());
    }

    #endregion
}
