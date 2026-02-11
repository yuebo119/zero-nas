// SessionManager 单元测试
// 测试：注册/注销会话、获取用户会话、RecordActivity 重置计时器、
// CleanupUserSessions、CleanupAllSessions、Dispose
// _Requirements: 4.1, 4.2, 4.4, 4.5, 9.4, 9.5_

using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Infrastructure.Docker.Terminal;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// TerminalSessionManager 单元测试。
/// 覆盖注册/注销、用户会话查询、活动记录、清理和释放等核心场景。
/// </summary>
public class SessionManagerTests : IDisposable
{
    private readonly TerminalSessionManager _manager;
    private readonly DateTime _baseTime = new(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private DateTime _currentTime;

    public SessionManagerTests()
    {
        _currentTime = _baseTime;
        _manager = new TerminalSessionManager(
            NullLogger<TerminalSessionManager>.Instance,
            () => _currentTime);
    }

    public void Dispose() => _manager.Dispose();

    /// <summary>
    /// 创建测试用终端会话
    /// </summary>
    private static TerminalSession CreateSession(
        string? sessionId = null,
        string? userId = null,
        string? containerId = null,
        string? containerName = null,
        string shell = "/bin/sh") =>
        new()
        {
            SessionId = sessionId ?? Guid.NewGuid().ToString("N"),
            UserId = userId ?? "user-1",
            ContainerId = containerId ?? "container-abc123",
            ContainerName = containerName ?? "test-nginx",
            Shell = shell
        };

    #region 1. RegisterSession 测试

    /// <summary>
    /// 注册成功后 GetSession 应返回该会话
    /// </summary>
    [Fact]
    public void RegisterSession_ValidSession_GetSessionShouldReturnIt()
    {
        // Arrange
        var session = CreateSession(sessionId: "sess-001");

        // Act
        _manager.RegisterSession(session);

        // Assert
        var result = _manager.GetSession("sess-001");
        result.Should().NotBeNull();
        result!.SessionId.Should().Be("sess-001");
    }

    /// <summary>
    /// 注册成功后 GetAllSessions 应包含该会话
    /// </summary>
    [Fact]
    public void RegisterSession_ValidSession_GetAllSessionsShouldContainIt()
    {
        // Arrange
        var session = CreateSession(sessionId: "sess-002");

        // Act
        _manager.RegisterSession(session);

        // Assert
        var all = _manager.GetAllSessions();
        all.Should().ContainSingle(s => s.SessionId == "sess-002");
    }

    /// <summary>
    /// 注册 null 会话应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void RegisterSession_NullSession_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => _manager.RegisterSession(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// 重复注册同一 sessionId 应抛出 InvalidOperationException
    /// </summary>
    [Fact]
    public void RegisterSession_DuplicateSessionId_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var session1 = CreateSession(sessionId: "dup-id");
        var session2 = CreateSession(sessionId: "dup-id");
        _manager.RegisterSession(session1);

        // Act
        var act = () => _manager.RegisterSession(session2);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*已存在*");
    }

    /// <summary>
    /// 注册多个不同会话应全部可查询
    /// </summary>
    [Fact]
    public void RegisterSession_MultipleSessions_AllShouldBeRetrievable()
    {
        // Arrange
        var s1 = CreateSession(sessionId: "s1");
        var s2 = CreateSession(sessionId: "s2");
        var s3 = CreateSession(sessionId: "s3");

        // Act
        _manager.RegisterSession(s1);
        _manager.RegisterSession(s2);
        _manager.RegisterSession(s3);

        // Assert
        _manager.GetAllSessions().Should().HaveCount(3);
        _manager.GetSession("s1").Should().NotBeNull();
        _manager.GetSession("s2").Should().NotBeNull();
        _manager.GetSession("s3").Should().NotBeNull();
    }

    #endregion

    #region 2. UnregisterSession 测试

    /// <summary>
    /// 注销后 GetSession 应返回 null
    /// </summary>
    [Fact]
    public void UnregisterSession_ExistingSession_GetSessionShouldReturnNull()
    {
        // Arrange
        var session = CreateSession(sessionId: "unreg-001");
        _manager.RegisterSession(session);

        // Act
        _manager.UnregisterSession("unreg-001");

        // Assert
        _manager.GetSession("unreg-001").Should().BeNull();
    }

    /// <summary>
    /// 注销后 GetAllSessions 不应包含该会话
    /// </summary>
    [Fact]
    public void UnregisterSession_ExistingSession_GetAllSessionsShouldNotContainIt()
    {
        // Arrange
        var session = CreateSession(sessionId: "unreg-002");
        _manager.RegisterSession(session);

        // Act
        _manager.UnregisterSession("unreg-002");

        // Assert
        _manager.GetAllSessions().Should().NotContain(s => s.SessionId == "unreg-002");
    }

    /// <summary>
    /// 注销不存在的 sessionId 不应抛出异常（仅记录警告）
    /// </summary>
    [Fact]
    public void UnregisterSession_NonExistentSessionId_ShouldNotThrow()
    {
        // Act
        var act = () => _manager.UnregisterSession("non-existent-id");

        // Assert
        act.Should().NotThrow();
    }

    /// <summary>
    /// 注销空字符串应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void UnregisterSession_EmptyOrNullSessionId_ShouldThrowArgumentException(string? sessionId)
    {
        // Act
        var act = () => _manager.UnregisterSession(sessionId!);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// 注销后历史缓冲区应被清空
    /// </summary>
    [Fact]
    public void UnregisterSession_ShouldClearHistoryBuffer()
    {
        // Arrange
        var session = CreateSession(sessionId: "unreg-hist");
        _manager.RegisterSession(session);
        _manager.AppendToHistory("unreg-hist", new byte[] { 1, 2, 3 });

        // Act
        _manager.UnregisterSession("unreg-hist");

        // Assert - 会话不存在时 GetHistory 返回空数组
        _manager.GetHistory("unreg-hist").Should().BeEmpty();
    }

    #endregion

    #region 3. GetUserSessions 测试

    /// <summary>
    /// 返回指定用户的所有会话
    /// </summary>
    [Fact]
    public void GetUserSessions_ShouldReturnOnlySessionsForSpecifiedUser()
    {
        // Arrange
        var s1 = CreateSession(sessionId: "u1-s1", userId: "user-alpha");
        var s2 = CreateSession(sessionId: "u1-s2", userId: "user-alpha");
        var s3 = CreateSession(sessionId: "u2-s1", userId: "user-beta");
        _manager.RegisterSession(s1);
        _manager.RegisterSession(s2);
        _manager.RegisterSession(s3);

        // Act
        var userAlphaSessions = _manager.GetUserSessions("user-alpha");

        // Assert
        userAlphaSessions.Should().HaveCount(2);
        userAlphaSessions.Should().AllSatisfy(s => s.UserId.Should().Be("user-alpha"));
    }

    /// <summary>
    /// 不同用户的会话互不干扰
    /// </summary>
    [Fact]
    public void GetUserSessions_DifferentUsers_ShouldBeIsolated()
    {
        // Arrange
        var s1 = CreateSession(sessionId: "iso-1", userId: "alice");
        var s2 = CreateSession(sessionId: "iso-2", userId: "bob");
        _manager.RegisterSession(s1);
        _manager.RegisterSession(s2);

        // Act
        var aliceSessions = _manager.GetUserSessions("alice");
        var bobSessions = _manager.GetUserSessions("bob");

        // Assert
        aliceSessions.Should().ContainSingle(s => s.SessionId == "iso-1");
        bobSessions.Should().ContainSingle(s => s.SessionId == "iso-2");
        aliceSessions.Should().NotContain(s => s.SessionId == "iso-2");
        bobSessions.Should().NotContain(s => s.SessionId == "iso-1");
    }

    /// <summary>
    /// 空 userId 应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GetUserSessions_EmptyOrNullUserId_ShouldThrowArgumentException(string? userId)
    {
        // Act
        var act = () => _manager.GetUserSessions(userId!);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// 用户无会话时应返回空列表
    /// </summary>
    [Fact]
    public void GetUserSessions_NoSessionsForUser_ShouldReturnEmptyList()
    {
        // Arrange
        var session = CreateSession(userId: "user-x");
        _manager.RegisterSession(session);

        // Act
        var result = _manager.GetUserSessions("user-y");

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region 4. RecordActivity 测试

    /// <summary>
    /// RecordActivity 应更新 LastActivityAt 为注入的当前时间
    /// </summary>
    [Fact]
    public void RecordActivity_ShouldUpdateLastActivityAt()
    {
        // Arrange
        var session = CreateSession(sessionId: "act-001");
        _manager.RegisterSession(session);

        // 推进时间 5 分钟
        var newTime = _baseTime.AddMinutes(5);
        _currentTime = newTime;

        // Act
        _manager.RecordActivity("act-001");

        // Assert - RecordActivity 使用注入的 _utcNowProvider 更新 LastActivityAt
        var updated = _manager.GetSession("act-001") as TerminalSession;
        updated.Should().NotBeNull();
        updated!.LastActivityAt.Should().Be(newTime);
    }

    /// <summary>
    /// 对不存在的 sessionId 调用 RecordActivity 不应抛出异常
    /// </summary>
    [Fact]
    public void RecordActivity_NonExistentSessionId_ShouldNotThrow()
    {
        // Act
        var act = () => _manager.RecordActivity("ghost-session");

        // Assert
        act.Should().NotThrow();
    }

    /// <summary>
    /// 空或 null sessionId 调用 RecordActivity 不应抛出异常（静默忽略）
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void RecordActivity_EmptyOrNullSessionId_ShouldNotThrow(string? sessionId)
    {
        // Act
        var act = () => _manager.RecordActivity(sessionId!);

        // Assert
        act.Should().NotThrow();
    }

    /// <summary>
    /// RecordActivity 后空闲检测不应触发警告或超时
    /// </summary>
    [Fact]
    public void RecordActivity_ShouldPreventIdleWarningAndTimeout()
    {
        // Arrange
        var session = CreateSession(sessionId: "act-idle");
        _manager.RegisterSession(session);

        // 推进时间到 36 分钟（超过超时阈值 35 分钟）
        _currentTime = _baseTime.AddMinutes(36);

        // 在空闲检测前记录活动
        _manager.RecordActivity("act-idle");

        var warningTriggered = false;
        var timeoutTriggered = false;
        _manager.OnIdleWarning = (_, _) => warningTriggered = true;
        _manager.OnSessionTimeout = (_, _) => timeoutTriggered = true;

        // Act
        _manager.TriggerIdleCheck();

        // Assert
        warningTriggered.Should().BeFalse();
        timeoutTriggered.Should().BeFalse();
        _manager.GetSession("act-idle").Should().NotBeNull();
    }

    #endregion

    #region 5. CleanupUserSessionsAsync 测试

    /// <summary>
    /// 清理指定用户的所有会话
    /// </summary>
    [Fact]
    public async Task CleanupUserSessionsAsync_ShouldRemoveAllUserSessions()
    {
        // Arrange
        var s1 = CreateSession(sessionId: "cu-1", userId: "cleanup-user");
        var s2 = CreateSession(sessionId: "cu-2", userId: "cleanup-user");
        _manager.RegisterSession(s1);
        _manager.RegisterSession(s2);

        // Act
        await _manager.CleanupUserSessionsAsync("cleanup-user");

        // Assert
        _manager.GetUserSessions("cleanup-user").Should().BeEmpty();
        _manager.GetSession("cu-1").Should().BeNull();
        _manager.GetSession("cu-2").Should().BeNull();
    }

    /// <summary>
    /// 清理不应影响其他用户的会话
    /// </summary>
    [Fact]
    public async Task CleanupUserSessionsAsync_ShouldNotAffectOtherUsers()
    {
        // Arrange
        var s1 = CreateSession(sessionId: "cu-a1", userId: "user-a");
        var s2 = CreateSession(sessionId: "cu-b1", userId: "user-b");
        var s3 = CreateSession(sessionId: "cu-b2", userId: "user-b");
        _manager.RegisterSession(s1);
        _manager.RegisterSession(s2);
        _manager.RegisterSession(s3);

        // Act
        await _manager.CleanupUserSessionsAsync("user-a");

        // Assert - user-a 的会话被清理
        _manager.GetUserSessions("user-a").Should().BeEmpty();

        // Assert - user-b 的会话不受影响
        _manager.GetUserSessions("user-b").Should().HaveCount(2);
        _manager.GetSession("cu-b1").Should().NotBeNull();
        _manager.GetSession("cu-b2").Should().NotBeNull();
    }

    /// <summary>
    /// 清理不存在的用户不应抛出异常
    /// </summary>
    [Fact]
    public async Task CleanupUserSessionsAsync_NonExistentUser_ShouldNotThrow()
    {
        // Act
        var act = () => _manager.CleanupUserSessionsAsync("nobody");

        // Assert
        await act.Should().NotThrowAsync();
    }

    /// <summary>
    /// 空 userId 应抛出 ArgumentException
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task CleanupUserSessionsAsync_EmptyOrNullUserId_ShouldThrowArgumentException(string? userId)
    {
        // Act
        var act = () => _manager.CleanupUserSessionsAsync(userId!);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    #endregion

    #region 6. CleanupAllSessionsAsync 测试

    /// <summary>
    /// 清理所有会话
    /// </summary>
    [Fact]
    public async Task CleanupAllSessionsAsync_ShouldRemoveAllSessions()
    {
        // Arrange
        _manager.RegisterSession(CreateSession(sessionId: "ca-1", userId: "u1"));
        _manager.RegisterSession(CreateSession(sessionId: "ca-2", userId: "u2"));
        _manager.RegisterSession(CreateSession(sessionId: "ca-3", userId: "u3"));

        // Act
        await _manager.CleanupAllSessionsAsync();

        // Assert
        _manager.GetAllSessions().Should().BeEmpty();
    }

    /// <summary>
    /// 清理后 GetAllSessions 返回空列表
    /// </summary>
    [Fact]
    public async Task CleanupAllSessionsAsync_GetAllSessions_ShouldReturnEmptyList()
    {
        // Arrange
        _manager.RegisterSession(CreateSession(sessionId: "ca-e1"));
        _manager.RegisterSession(CreateSession(sessionId: "ca-e2"));

        // Act
        await _manager.CleanupAllSessionsAsync();

        // Assert
        var result = _manager.GetAllSessions();
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    /// <summary>
    /// 无会话时清理不应抛出异常
    /// </summary>
    [Fact]
    public async Task CleanupAllSessionsAsync_NoSessions_ShouldNotThrow()
    {
        // Act
        var act = () => _manager.CleanupAllSessionsAsync();

        // Assert
        await act.Should().NotThrowAsync();
    }

    #endregion

    #region 7. Dispose 测试

    /// <summary>
    /// Dispose 后所有会话应被清理
    /// </summary>
    [Fact]
    public void Dispose_ShouldCleanupAllSessions()
    {
        // Arrange
        using var manager = new TerminalSessionManager(
            NullLogger<TerminalSessionManager>.Instance);
        manager.RegisterSession(CreateSession(sessionId: "disp-1"));
        manager.RegisterSession(CreateSession(sessionId: "disp-2"));

        // Act
        manager.Dispose();

        // Assert
        manager.GetAllSessions().Should().BeEmpty();
    }

    /// <summary>
    /// 多次 Dispose 不应抛出异常
    /// </summary>
    [Fact]
    public void Dispose_CalledMultipleTimes_ShouldNotThrow()
    {
        // Arrange
        var manager = new TerminalSessionManager(
            NullLogger<TerminalSessionManager>.Instance);
        manager.RegisterSession(CreateSession(sessionId: "disp-multi"));

        // Act
        var act = () =>
        {
            manager.Dispose();
            manager.Dispose();
            manager.Dispose();
        };

        // Assert
        act.Should().NotThrow();
    }

    #endregion

    #region 8. GetSession 边界测试

    /// <summary>
    /// 空或 null sessionId 调用 GetSession 应返回 null
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GetSession_EmptyOrNullSessionId_ShouldReturnNull(string? sessionId)
    {
        // Act
        var result = _manager.GetSession(sessionId!);

        // Assert
        result.Should().BeNull();
    }

    /// <summary>
    /// 不存在的 sessionId 调用 GetSession 应返回 null
    /// </summary>
    [Fact]
    public void GetSession_NonExistentSessionId_ShouldReturnNull()
    {
        // Act
        var result = _manager.GetSession("does-not-exist");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region 9. AppendToHistory / GetHistory 测试

    /// <summary>
    /// 追加历史数据后 GetHistory 应返回该数据
    /// </summary>
    [Fact]
    public void AppendToHistory_ShouldBeRetrievableViaGetHistory()
    {
        // Arrange
        var session = CreateSession(sessionId: "hist-001");
        _manager.RegisterSession(session);
        var data = new byte[] { 0x48, 0x65, 0x6C, 0x6C, 0x6F }; // "Hello"

        // Act
        _manager.AppendToHistory("hist-001", data);

        // Assert
        _manager.GetHistory("hist-001").Should().Equal(data);
    }

    /// <summary>
    /// 对不存在的会话追加历史数据不应抛出异常
    /// </summary>
    [Fact]
    public void AppendToHistory_NonExistentSession_ShouldNotThrow()
    {
        // Act
        var act = () => _manager.AppendToHistory("ghost", new byte[] { 1, 2, 3 });

        // Assert
        act.Should().NotThrow();
    }

    /// <summary>
    /// 对不存在的会话获取历史数据应返回空数组
    /// </summary>
    [Fact]
    public void GetHistory_NonExistentSession_ShouldReturnEmptyArray()
    {
        // Act
        var result = _manager.GetHistory("ghost");

        // Assert
        result.Should().BeEmpty();
    }

    /// <summary>
    /// 空或 null sessionId 获取历史数据应返回空数组
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GetHistory_EmptyOrNullSessionId_ShouldReturnEmptyArray(string? sessionId)
    {
        // Act
        var result = _manager.GetHistory(sessionId!);

        // Assert
        result.Should().BeEmpty();
    }

    #endregion
}
