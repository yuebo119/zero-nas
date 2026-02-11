// Nexus.Infrastructure/Docker/Terminal/TerminalSessionManager.cs
// 终端会话管理器，负责会话生命周期管理、空闲检测、历史缓存

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Docker.Terminal;

/// <summary>
/// 终端会话管理器实现。
/// 使用 ConcurrentDictionary 存储活跃会话，内部 Timer 定期检查空闲会话，
/// 支持空闲警告通知和超时自动关闭。
/// </summary>
public class TerminalSessionManager : ITerminalSessionManager
{
    /// <summary>
    /// 空闲阈值：30 分钟无活动标记为空闲
    /// </summary>
    internal static readonly TimeSpan IdleThreshold = TimeSpan.FromMinutes(30);

    /// <summary>
    /// 超时阈值：空闲 30 分钟 + 警告期 5 分钟 = 35 分钟后自动关闭
    /// </summary>
    internal static readonly TimeSpan TimeoutThreshold = TimeSpan.FromMinutes(35);

    /// <summary>
    /// 空闲检测定时器间隔：每分钟检查一次
    /// </summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, TerminalSession> _sessions = new();
    private readonly ILogger<TerminalSessionManager> _logger;
    private readonly Timer _idleCheckTimer;
    private readonly Func<DateTime> _utcNowProvider;
    private bool _disposed;

    /// <summary>
    /// 空闲警告回调：参数为 (sessionId, 剩余秒数)
    /// 由 TerminalHub 注册，用于向客户端发送空闲警告通知
    /// </summary>
    public Action<string, int>? OnIdleWarning { get; set; }

    /// <summary>
    /// 会话超时回调：参数为 (sessionId, 关闭原因)
    /// 由 TerminalHub 注册，用于通知客户端会话已被自动关闭
    /// </summary>
    public Action<string, string>? OnSessionTimeout { get; set; }

    /// <summary>
    /// 创建终端会话管理器
    /// </summary>
    /// <param name="logger">日志记录器</param>
    public TerminalSessionManager(ILogger<TerminalSessionManager> logger)
        : this(logger, () => DateTime.UtcNow)
    {
    }

    /// <summary>
    /// 创建终端会话管理器（支持注入时间提供器，便于测试）
    /// </summary>
    /// <param name="logger">日志记录器</param>
    /// <param name="utcNowProvider">UTC 时间提供器</param>
    internal TerminalSessionManager(ILogger<TerminalSessionManager> logger, Func<DateTime> utcNowProvider)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _utcNowProvider = utcNowProvider ?? throw new ArgumentNullException(nameof(utcNowProvider));

        // 启动空闲检测定时器，每分钟检查一次
        _idleCheckTimer = new Timer(
            callback: _ => CheckIdleSessions(),
            state: null,
            dueTime: CheckInterval,
            period: CheckInterval);

        _logger.LogInformation("终端会话管理器已初始化，空闲检测间隔: {Interval} 分钟", CheckInterval.TotalMinutes);
    }

    /// <inheritdoc />
    public void RegisterSession(ITerminalSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        // 内部使用具体类型 TerminalSession 以访问 HistoryBuffer 等属性
        if (session is not TerminalSession terminalSession)
        {
            throw new ArgumentException(
                $"会话类型必须为 {nameof(TerminalSession)}，实际类型: {session.GetType().Name}",
                nameof(session));
        }

        if (!_sessions.TryAdd(terminalSession.SessionId, terminalSession))
        {
            throw new InvalidOperationException($"会话 ID '{terminalSession.SessionId}' 已存在，无法重复注册");
        }

        _logger.LogInformation(
            "终端会话已注册: SessionId={SessionId}, ContainerId={ContainerId}, Shell={Shell}, UserId={UserId}",
            terminalSession.SessionId, terminalSession.ContainerId, terminalSession.Shell, terminalSession.UserId);
    }

    /// <inheritdoc />
    public void UnregisterSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        if (_sessions.TryRemove(sessionId, out var session))
        {
            // 清空历史缓冲区
            session.HistoryBuffer.Clear();

            // 释放会话资源（关闭流、取消令牌等）
            session.Dispose();

            _logger.LogInformation(
                "终端会话已注销: SessionId={SessionId}, ContainerId={ContainerId}, UserId={UserId}",
                session.SessionId, session.ContainerId, session.UserId);
        }
        else
        {
            _logger.LogWarning("尝试注销不存在的终端会话: SessionId={SessionId}", sessionId);
        }
    }

    /// <inheritdoc />
    public ITerminalSession? GetSession(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return null;

        _sessions.TryGetValue(sessionId, out var session);
        return session;
    }

    /// <inheritdoc />
    public IReadOnlyList<ITerminalSession> GetAllSessions()
    {
        return _sessions.Values.ToList<ITerminalSession>().AsReadOnly();
    }

    /// <inheritdoc />
    public IReadOnlyList<ITerminalSession> GetUserSessions(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return _sessions.Values
            .Where(s => s.UserId == userId)
            .ToList<ITerminalSession>()
            .AsReadOnly();
    }

    /// <inheritdoc />
    public void RecordActivity(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return;

        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.LastActivityAt = _utcNowProvider();
        }
    }

    /// <inheritdoc />
    public void AppendToHistory(string sessionId, byte[] data)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || data is null || data.Length == 0)
            return;

        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.HistoryBuffer.Write(data);
        }
    }

    /// <inheritdoc />
    public byte[] GetHistory(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return [];

        if (_sessions.TryGetValue(sessionId, out var session))
        {
            return session.HistoryBuffer.ToArray();
        }

        return [];
    }

    /// <inheritdoc />
    public Task CleanupUserSessionsAsync(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var userSessions = _sessions.Values
            .Where(s => s.UserId == userId)
            .Select(s => s.SessionId)
            .ToList();

        foreach (var sessionId in userSessions)
        {
            UnregisterSession(sessionId);
        }

        if (userSessions.Count > 0)
        {
            _logger.LogInformation(
                "已清理用户的所有终端会话: UserId={UserId}, 清理数量={Count}",
                userId, userSessions.Count);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task CleanupAllSessionsAsync()
    {
        var sessionIds = _sessions.Keys.ToList();

        foreach (var sessionId in sessionIds)
        {
            UnregisterSession(sessionId);
        }

        if (sessionIds.Count > 0)
        {
            _logger.LogInformation("已清理所有终端会话，清理数量: {Count}", sessionIds.Count);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 手动触发空闲检测，供测试使用。
    /// 生产环境中由内部 Timer 自动调用 CheckIdleSessions。
    /// </summary>
    internal void TriggerIdleCheck() => CheckIdleSessions();

    /// <summary>
    /// 空闲检测核心逻辑，由定时器定期调用。
    /// 检查所有活跃会话的最后活动时间：
    /// - 超过 35 分钟（超时阈值）：自动关闭会话
    /// - 超过 30 分钟（空闲阈值）：发送空闲警告
    /// </summary>
    private void CheckIdleSessions()
    {
        if (_disposed)
            return;

        var now = _utcNowProvider();

        foreach (var session in _sessions.Values)
        {
            var idleDuration = now - session.LastActivityAt;

            if (idleDuration >= TimeoutThreshold)
            {
                // 超过 35 分钟，自动关闭会话
                _logger.LogWarning(
                    "终端会话因空闲超时被自动关闭: SessionId={SessionId}, 空闲时长={IdleMinutes:F1} 分钟",
                    session.SessionId, idleDuration.TotalMinutes);

                try
                {
                    OnSessionTimeout?.Invoke(session.SessionId, "会话因空闲超时被自动关闭");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "执行会话超时回调失败: SessionId={SessionId}", session.SessionId);
                }

                UnregisterSession(session.SessionId);
            }
            else if (idleDuration >= IdleThreshold)
            {
                // 超过 30 分钟但未超过 35 分钟，发送空闲警告
                var remainingSeconds = (int)(TimeoutThreshold - idleDuration).TotalSeconds;

                _logger.LogInformation(
                    "终端会话空闲警告: SessionId={SessionId}, 剩余 {RemainingSeconds} 秒后自动关闭",
                    session.SessionId, remainingSeconds);

                try
                {
                    OnIdleWarning?.Invoke(session.SessionId, remainingSeconds);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "执行空闲警告回调失败: SessionId={SessionId}", session.SessionId);
                }
            }
        }
    }

    /// <summary>
    /// 释放管理器持有的所有资源：停止定时器、清理所有会话
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        // 停止空闲检测定时器
        _idleCheckTimer.Dispose();

        // 清理所有会话
        CleanupAllSessionsAsync().GetAwaiter().GetResult();

        _logger.LogInformation("终端会话管理器已释放");

        GC.SuppressFinalize(this);
    }
}
