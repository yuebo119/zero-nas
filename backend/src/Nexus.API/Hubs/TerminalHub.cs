// Nexus.API/Hubs/TerminalHub.cs
// 容器终端 SignalR Hub，负责 WebSocket 连接管理和终端数据消息路由
// Requirements: 2.1, 2.2, 2.3, 2.4, 3.2, 5.1, 5.4, 5.5, 5.6, 6.1, 6.2, 7.2, 9.2, 9.4

using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Hubs;

/// <summary>
/// 终端 Hub 客户端接口。
/// 定义服务器可以调用的客户端方法，用于向前端推送终端相关事件。
/// </summary>
public interface ITerminalHubClient
{
    /// <summary>
    /// 会话创建成功通知
    /// </summary>
    /// <param name="session">创建成功的终端会话信息</param>
    Task SessionCreated(TerminalSessionDto session);

    /// <summary>
    /// 接收终端输出数据（Base64 编码的二进制数据）。
    /// 当 exec 实例产生 stdout/stderr 输出时，通过此方法推送至前端。
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="data">Base64 编码的输出数据</param>
    Task ReceiveOutput(string sessionId, string data);

    /// <summary>
    /// 会话已关闭通知
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="reason">关闭原因</param>
    Task SessionClosed(string sessionId, string reason);

    /// <summary>
    /// 会话错误通知
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="error">错误信息</param>
    Task SessionError(string sessionId, string error);

    /// <summary>
    /// 空闲警告通知
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="remainingSeconds">剩余秒数（警告期内）</param>
    Task IdleWarning(string sessionId, int remainingSeconds);

    /// <summary>
    /// 接收历史输出数据（Base64 编码），用于重连时恢复终端内容
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="data">Base64 编码的历史数据</param>
    Task ReceiveHistory(string sessionId, string data);
}

/// <summary>
/// 容器终端 SignalR Hub。
/// 负责管理终端 WebSocket 连接、消息路由和用户认证。
/// 仅管理员可访问（AdminOnly 策略）。
/// 
/// 数据流：xterm.js ↔ SignalR WebSocket ↔ TerminalHub ↔ TerminalService ↔ Docker Engine API
/// 
/// Requirements: 2.1, 2.2, 2.3, 2.4, 3.2, 5.4, 5.5, 5.6, 6.1, 6.2, 7.2, 9.2, 9.4
/// </summary>
[Authorize(Policy = "AdminOnly")]
public class TerminalHub(
    ITerminalService terminalService,
    ITerminalSessionManager sessionManager,
    ILogger<TerminalHub> logger) : Hub<ITerminalHubClient>
{
    private readonly ITerminalService _terminalService = terminalService;
    private readonly ITerminalSessionManager _sessionManager = sessionManager;
    private readonly ILogger<TerminalHub> _logger = logger;

    /// <summary>
    /// connectionId → userId 映射，用于断开连接时查找用户
    /// </summary>
    private static readonly ConcurrentDictionary<string, string> ConnectionUserMap = new();

    /// <summary>
    /// userId → CancellationTokenSource 映射，用于取消延迟清理定时器（用户在 60 秒内重连时取消清理）
    /// </summary>
    private static readonly ConcurrentDictionary<string, CancellationTokenSource> DisconnectCleanupTokens = new();

    /// <summary>
    /// 客户端连接时调用。
    /// 验证 JWT Token 和 Admin 角色，记录连接日志。
    /// 如果用户之前断开且有待执行的清理定时器，取消该定时器。
    /// Requirements: 6.1, 6.2, 5.5, 5.6
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        var userName = GetUserName();

        if (string.IsNullOrEmpty(userId))
        {
            _logger.LogWarning("终端 Hub 连接被拒绝：无法获取用户 ID，ConnectionId={ConnectionId}", Context.ConnectionId);
            Context.Abort();
            return;
        }

        // 记录连接映射
        ConnectionUserMap[Context.ConnectionId] = userId;

        // 如果用户之前断开且有待执行的清理定时器，取消该定时器（用户在 60 秒内重连）
        if (DisconnectCleanupTokens.TryRemove(userId, out var existingCts))
        {
            _logger.LogInformation(
                "用户重连，取消延迟清理定时器: UserId={UserId}, ConnectionId={ConnectionId}",
                userId, Context.ConnectionId);
            existingCts.Cancel();
            existingCts.Dispose();
        }

        _logger.LogInformation(
            "终端 Hub 客户端连接: ConnectionId={ConnectionId}, UserId={UserId}, UserName={UserName}",
            Context.ConnectionId, userId, userName);

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// 客户端断开连接时调用。
    /// 启动 60 秒延迟清理定时器，如果用户在 60 秒内未重连，则清理该用户的所有终端会话。
    /// Requirements: 9.4
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var connectionId = Context.ConnectionId;

        if (!ConnectionUserMap.TryRemove(connectionId, out var userId))
        {
            _logger.LogWarning("终端 Hub 客户端断开但未找到用户映射: ConnectionId={ConnectionId}", connectionId);
            await base.OnDisconnectedAsync(exception);
            return;
        }

        if (exception != null)
        {
            _logger.LogWarning(exception,
                "终端 Hub 客户端异常断开: ConnectionId={ConnectionId}, UserId={UserId}",
                connectionId, userId);
        }
        else
        {
            _logger.LogInformation(
                "终端 Hub 客户端断开: ConnectionId={ConnectionId}, UserId={UserId}",
                connectionId, userId);
        }

        // 启动 60 秒延迟清理定时器（只清理本连接创建的会话）
        var cleanupCts = new CancellationTokenSource();

        // 如果已有该用户的清理定时器，先取消旧的
        if (DisconnectCleanupTokens.TryRemove(userId, out var oldCts))
        {
            oldCts.Cancel();
            oldCts.Dispose();
        }

        DisconnectCleanupTokens[userId] = cleanupCts;

        var ownedSessionIds = TerminalConnectionSessions.TakeSessions(connectionId);

        // 启动后台延迟清理任务
        _ = DelayedCleanupAsync(userId, ownedSessionIds, cleanupCts.Token);

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 创建终端会话。
    /// 从 Context.User 获取用户信息，调用 ITerminalService 创建会话，
    /// 设置输出回调将数据通过 Base64 编码推送至客户端。
    /// Requirements: 2.1, 2.2, 2.3, 6.1
    /// </summary>
    /// <param name="request">创建终端会话请求</param>
    public async Task CreateSession(CreateTerminalSessionRequest request)
    {
        var userId = GetUserId();
        var userName = GetUserName();
        var connectionId = Context.ConnectionId;

        _logger.LogInformation(
            "创建终端会话请求: ContainerId={ContainerId}, Shell={Shell}, UserId={UserId}, ConnectionId={ConnectionId}",
            request.ContainerId, request.Shell, userId, connectionId);

        try
        {
            // 设置用户信息和连接 ID
            var enrichedRequest = request with
            {
                UserId = userId,
                UserName = userName,
                ConnectionId = connectionId
            };

            // 输出回调：将 byte[] 用 Base64 编码后通过 SignalR 推送至指定客户端
            async Task OnOutput(string sessionId, byte[] data)
            {
                var base64Data = Convert.ToBase64String(data);
                await Clients.Client(connectionId).ReceiveOutput(sessionId, base64Data);
            }

            var session = await _terminalService.CreateSessionAsync(enrichedRequest, OnOutput);

            // 登记归属：断开时只清理本连接创建的会话，避免多标签页互相误杀
            TerminalConnectionSessions.Register(connectionId, session.SessionId);

            // 通知调用者会话创建成功
            await Clients.Caller.SessionCreated(session);

            _logger.LogInformation(
                "终端会话创建成功: SessionId={SessionId}, ContainerId={ContainerId}, Shell={Shell}",
                session.SessionId, session.ContainerId, session.Shell);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "创建终端会话失败: ContainerId={ContainerId}, UserId={UserId}, Error={Error}",
                request.ContainerId, userId, ex.Message);

            // 通知调用者会话创建失败
            await Clients.Caller.SessionError(string.Empty, ex.Message);
        }
    }

    /// <summary>
    /// 发送输入数据到终端会话。
    /// 将 Base64 编码的字符串解码为 byte[]，写入 exec 实例的标准输入流。
    /// Requirements: 2.1, 2.3
    /// </summary>
    /// <param name="sessionId">目标会话 ID</param>
    /// <param name="data">Base64 编码的输入数据</param>
    public async Task SendInput(string sessionId, string data)
    {
        try
        {
            if (!await IsCallerSessionOwnerAsync(sessionId))
            {
                await Clients.Caller.SessionError(sessionId, "无权操作该终端会话");
                return;
            }

            // Base64 解码
            var bytes = Convert.FromBase64String(data);
            await _terminalService.WriteInputAsync(sessionId, bytes);
        }
        catch (FormatException ex)
        {
            _logger.LogWarning("终端输入 Base64 解码失败: SessionId={SessionId}, Error={Error}",
                sessionId, ex.Message);
            await Clients.Caller.SessionError(sessionId, "输入数据格式无效（Base64 解码失败）");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "发送终端输入失败: SessionId={SessionId}", sessionId);
            await Clients.Caller.SessionError(sessionId, ex.Message);
        }
    }

    /// <summary>
    /// 调整终端窗口大小。
    /// Requirements: 3.2
    /// </summary>
    /// <param name="sessionId">目标会话 ID</param>
    /// <param name="cols">新的列数</param>
    /// <param name="rows">新的行数</param>
    public async Task ResizeTerminal(string sessionId, int cols, int rows)
    {
        try
        {
            if (!await IsCallerSessionOwnerAsync(sessionId))
            {
                await Clients.Caller.SessionError(sessionId, "无权操作该终端会话");
                return;
            }

            await _terminalService.ResizeAsync(sessionId, cols, rows);

            _logger.LogDebug("终端窗口大小已调整: SessionId={SessionId}, Cols={Cols}, Rows={Rows}",
                sessionId, cols, rows);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "调整终端大小失败: SessionId={SessionId}, Cols={Cols}, Rows={Rows}",
                sessionId, cols, rows);
            await Clients.Caller.SessionError(sessionId, ex.Message);
        }
    }

    /// <summary>
    /// 关闭终端会话。
    /// Requirements: 5.1
    /// </summary>
    /// <param name="sessionId">要关闭的会话 ID</param>
    public async Task CloseSession(string sessionId)
    {
        try
        {
            if (!await IsCallerSessionOwnerAsync(sessionId))
            {
                await Clients.Caller.SessionError(sessionId, "无权操作该终端会话");
                return;
            }

            await _terminalService.CloseSessionAsync(sessionId, "用户关闭");

            // 通知调用者会话已关闭
            await Clients.Caller.SessionClosed(sessionId, "用户关闭");

            _logger.LogInformation("终端会话已关闭: SessionId={SessionId}", sessionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "关闭终端会话失败: SessionId={SessionId}", sessionId);
            await Clients.Caller.SessionError(sessionId, ex.Message);
        }
    }

    /// <summary>
    /// 获取所有活跃的终端会话列表。
    /// Requirements: 5.4
    /// </summary>
    public async Task GetSessions()
    {
        try
        {
            var sessions = await _terminalService.GetActiveSessionsAsync();
            var userId = GetUserId();

            // 逐个发送当前用户的会话信息（复用 SessionCreated 事件），并重绑输出回调。
            foreach (var session in sessions.Where(s => s.UserId == userId))
            {
                async Task OnOutput(string sessionId, byte[] data)
                {
                    await Clients.Client(Context.ConnectionId).ReceiveOutput(sessionId, Convert.ToBase64String(data));
                }
                _terminalService.RebindOutputCallback(session.SessionId, Context.ConnectionId, OnOutput);
                TerminalConnectionSessions.Transfer(session.SessionId, Context.ConnectionId);
                await Clients.Caller.SessionCreated(session);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取终端会话列表失败");
            await Clients.Caller.SessionError(string.Empty, ex.Message);
        }
    }

    /// <summary>
    /// 读取当前用户终端会话的历史输出，用于重连恢复画面。
    /// </summary>
    public async Task GetSessionHistory(string sessionId)
    {
        if (!await IsCallerSessionOwnerAsync(sessionId))
        {
            await Clients.Caller.SessionError(sessionId, "无权读取该终端会话");
            return;
        }

        var history = _terminalService.GetSessionHistory(sessionId);
        if (history.Length > 0)
        {
            await Clients.Caller.ReceiveHistory(sessionId, Convert.ToBase64String(history));
        }
    }

    /// <summary>
    /// 延迟清理本连接创建的会话。
    /// 等待 60 秒后（用户重连会取消等待），关闭该连接创建且仍在运行的会话。
    /// 只清自己创建的：按 userId 全清会把同一用户另一个标签页的终端一起关掉。
    /// Requirements: 9.4
    /// </summary>
    /// <param name="userId">用户 ID（仅用于日志）</param>
    /// <param name="ownedSessionIds">断开连接所拥有的会话 ID</param>
    /// <param name="cancellationToken">取消令牌（用户重连时取消）</param>
    private async Task DelayedCleanupAsync(
        string userId, IReadOnlyList<string> ownedSessionIds, CancellationToken cancellationToken)
    {
        try
        {
            // 等待 60 秒
            await Task.Delay(60_000, cancellationToken);

            // 60 秒内未被取消，执行清理
            _logger.LogInformation(
                "连接断开超过 60 秒，清理该连接的 {Count} 个终端会话: UserId={UserId}",
                ownedSessionIds.Count, userId);

            foreach (var sessionId in ownedSessionIds)
            {
                try
                {
                    await _terminalService.CloseSessionAsync(sessionId, "连接断开");
                }
                catch (Exception ex)
                {
                    // 单个会话关闭失败不影响其余会话
                    _logger.LogWarning(ex, "关闭断开连接的终端会话失败: SessionId={SessionId}", sessionId);
                }
            }

            // 清理完成后移除清理令牌
            DisconnectCleanupTokens.TryRemove(userId, out _);
        }
        catch (OperationCanceledException)
        {
            // 用户在 60 秒内重连，清理被取消
            _logger.LogDebug("延迟清理已取消（用户重连）: UserId={UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "延迟清理终端会话失败: UserId={UserId}", userId);
            DisconnectCleanupTokens.TryRemove(userId, out _);
        }
    }

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string? GetUserId()
    {
        return Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// 会话归属校验：终端可以直接往他人 shell 写命令，只能操作自己创建的会话。
    /// 会话不存在时同样返回 false（与无权不可区分，避免探测会话 ID）。
    /// </summary>
    private async Task<bool> IsCallerSessionOwnerAsync(string sessionId)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return false;
        }

        var session = await _terminalService.GetSessionAsync(sessionId);
        return session != null && string.Equals(session.UserId, userId, StringComparison.Ordinal);
    }

    /// <summary>
    /// 获取当前用户名
    /// </summary>
    private string? GetUserName()
    {
        return Context.User?.FindFirst(ClaimTypes.Name)?.Value;
    }
}
