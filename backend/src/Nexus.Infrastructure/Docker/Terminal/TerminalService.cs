// Nexus.Infrastructure/Docker/Terminal/TerminalService.cs
// 容器终端服务实现，负责与 Docker Engine 交互，管理 exec 实例的生命周期

using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Shared.Constants;

namespace Nexus.Infrastructure.Docker.Terminal;

/// <summary>
/// 容器终端服务实现。
/// 封装 Docker exec 操作，提供终端会话的创建、输入输出、调整大小和关闭等功能。
/// 通过 ITerminalSessionManager 管理会话生命周期，通过 ILogger 记录审计日志。
/// </summary>
public class TerminalService : ITerminalService
{
    /// <summary>
    /// Shell 检测优先级列表：/bin/bash 优先于 /bin/sh
    /// </summary>
    private static readonly string[] ShellPriority = ["/bin/bash", "/bin/sh"];

    /// <summary>
    /// 输出读取缓冲区大小（4KB）
    /// </summary>
    private const int OutputBufferSize = 4096;

    private readonly IDockerClient _dockerClient;
    private readonly ITerminalSessionManager _sessionManager;
    private readonly ILogger<TerminalService> _logger;
    private bool _disposed;

    /// <summary>
    /// 创建终端服务实例
    /// </summary>
    /// <param name="sessionManager">会话管理器</param>
    /// <param name="logger">日志记录器</param>
    public TerminalService(
        ITerminalSessionManager sessionManager,
        ILogger<TerminalService> logger)
    {
        _sessionManager = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // 根据操作系统选择 Docker 连接方式
        var dockerUri = OperatingSystem.IsWindows()
            ? new Uri("npipe://./pipe/docker_engine")
            : new Uri("unix:///var/run/docker.sock");

        _dockerClient = new DockerClientConfiguration(dockerUri).CreateClient();
    }

    /// <summary>
    /// 内部构造函数，支持注入 IDockerClient 接口，便于单元测试。
    /// 使用接口而非具体类型，遵循依赖倒置原则（DIP），使 Docker API 可被 mock。
    /// </summary>
    internal TerminalService(
        IDockerClient dockerClient,
        ITerminalSessionManager sessionManager,
        ILogger<TerminalService> logger)
    {
        _dockerClient = dockerClient ?? throw new ArgumentNullException(nameof(dockerClient));
        _sessionManager = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<TerminalSessionDto> CreateSessionAsync(
        CreateTerminalSessionRequest request,
        Func<string, byte[], Task> onOutput,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(onOutput);

        // 1. 验证 Docker 服务可用性
        if (!await IsDockerAvailableAsync())
        {
            throw new NexusException(
                ErrorCodes.TermDockerUnavailable,
                "Docker 服务不可用",
                statusCode: 503);
        }

        // 2. 验证容器运行状态
        ContainerInspectResponse containerInfo;
        try
        {
            containerInfo = await _dockerClient.Containers.InspectContainerAsync(
                request.ContainerId, cancellationToken);
        }
        catch (DockerContainerNotFoundException)
        {
            throw new NexusException(
                ErrorCodes.TermContainerNotRunning,
                "容器未运行，无法创建终端会话",
                statusCode: 400);
        }

        if (!containerInfo.State.Running)
        {
            throw new NexusException(
                ErrorCodes.TermContainerNotRunning,
                "容器未运行，无法创建终端会话",
                statusCode: 400);
        }

        // 3. 检测或使用指定的 shell
        var shell = request.Shell;
        if (string.IsNullOrWhiteSpace(shell))
        {
            shell = await DetectShellAsync(request.ContainerId, cancellationToken);
        }
        else
        {
            // 验证指定的 shell 是否可用
            if (!await IsShellAvailableAsync(request.ContainerId, shell, cancellationToken))
            {
                throw new NexusException(
                    ErrorCodes.TermShellUnavailable,
                    $"指定的 shell '{shell}' 在容器中不可用",
                    statusCode: 400);
            }
        }

        // 4. 创建 Docker exec 实例
        var execCreateResponse = await _dockerClient.Exec.ExecCreateContainerAsync(
            request.ContainerId,
            new ContainerExecCreateParameters
            {
                AttachStdin = true,
                AttachStdout = true,
                AttachStderr = true,
                Tty = true,
                Cmd = [shell]
            },
            cancellationToken);

        // 5. 启动并附加 exec 数据流
        var stream = await _dockerClient.Exec.StartAndAttachContainerExecAsync(
            execCreateResponse.ID,
            tty: true,
            cancellationToken);

        // 6. 创建终端会话对象
        var containerName = containerInfo.Name.TrimStart('/');
        var session = new TerminalSession
        {
            ContainerId = request.ContainerId,
            ContainerName = containerName,
            ExecId = execCreateResponse.ID,
            Shell = shell,
            UserId = request.UserId ?? string.Empty,
            UserName = request.UserName ?? string.Empty,
            ConnectionId = request.ConnectionId ?? string.Empty,
            OutputCallback = onOutput,
            Cols = request.Cols,
            Rows = request.Rows,
            MultiplexedStream = stream
        };

        // 7. 调整初始终端大小
        try
        {
            await _dockerClient.Exec.ResizeContainerExecTtyAsync(
                execCreateResponse.ID,
                new ContainerResizeParameters
                {
                    Width = (uint)request.Cols,
                    Height = (uint)request.Rows
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "调整终端初始大小失败: ExecId={ExecId}, Cols={Cols}, Rows={Rows}",
                execCreateResponse.ID, request.Cols, request.Rows);
            // 初始 resize 失败不影响会话创建
        }

        // 8. 注册会话到 SessionManager
        _sessionManager.RegisterSession(session);

        // 9. 启动输出读取循环（后台任务）
        _ = ReadOutputLoopAsync(session, onOutput);

        // 10. 记录审计日志
        _logger.LogInformation(
            "终端会话已创建 [审计]: UserId={UserId}, ContainerId={ContainerId}, " +
            "ContainerName={ContainerName}, Shell={Shell}, SessionId={SessionId}, " +
            "操作时间={Timestamp}",
            session.UserId, session.ContainerId, session.ContainerName,
            session.Shell, session.SessionId, DateTime.UtcNow);

        return ToDto(session);
    }

    /// <inheritdoc />
    public async Task WriteInputAsync(string sessionId, byte[] data, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(data);

        var session = GetActiveSession(sessionId);

        if (session.MultiplexedStream is null)
        {
            throw new NexusException(
                ErrorCodes.TermSessionClosed,
                "终端会话已关闭，输入流不可用",
                statusCode: 410);
        }

        await session.MultiplexedStream.WriteAsync(data, 0, data.Length, cancellationToken);

        // 记录活动，重置空闲计时器
        _sessionManager.RecordActivity(sessionId);
    }

    /// <inheritdoc />
    public async Task ResizeAsync(string sessionId, int cols, int rows, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        var session = GetActiveSession(sessionId);

        await _dockerClient.Exec.ResizeContainerExecTtyAsync(
            session.ExecId,
            new ContainerResizeParameters
            {
                Width = (uint)cols,
                Height = (uint)rows
            },
            cancellationToken);

        // 更新会话的行列数
        session.Cols = cols;
        session.Rows = rows;

        _logger.LogDebug(
            "终端大小已调整: SessionId={SessionId}, Cols={Cols}, Rows={Rows}",
            sessionId, cols, rows);
    }

    /// <inheritdoc />
    public async Task CloseSessionAsync(string sessionId, string reason = "用户关闭")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        if (_sessionManager.GetSession(sessionId) is not TerminalSession session)
        {
            _logger.LogWarning("尝试关闭不存在的终端会话: SessionId={SessionId}", sessionId);
            return;
        }

        var createdAt = session.CreatedAt;
        var userId = session.UserId;
        var duration = DateTime.UtcNow - createdAt;

        // 1. 取消 CancellationToken，终止输出读取循环
        try
        {
            if (!session.CancellationSource.IsCancellationRequested)
            {
                await session.CancellationSource.CancelAsync();
            }
        }
        catch (ObjectDisposedException)
        {
            // 忽略已释放的情况
        }

        // 2. 从 SessionManager 注销会话（内部会关闭流和释放资源）
        _sessionManager.UnregisterSession(sessionId);

        // 3. 记录审计日志
        _logger.LogInformation(
            "终端会话已关闭 [审计]: UserId={UserId}, SessionId={SessionId}, " +
            "会话持续时间={Duration}, 关闭原因={Reason}, 操作时间={Timestamp}",
            userId, sessionId, duration, reason, DateTime.UtcNow);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TerminalSessionDto>> GetActiveSessionsAsync()
    {
        var sessions = _sessionManager.GetAllSessions();
        var dtos = sessions
            .Select(s => ToDto(s))
            .ToList()
            .AsReadOnly();

        return Task.FromResult<IReadOnlyList<TerminalSessionDto>>(dtos);
    }

    /// <inheritdoc />
    public Task<TerminalSessionDto?> GetSessionAsync(string sessionId)
    {
        var session = _sessionManager.GetSession(sessionId);
        return Task.FromResult(session is not null ? ToDto(session) : null);
    }

    /// <inheritdoc />
    public async Task<bool> IsSessionAliveAsync(string sessionId)
    {
        if (_sessionManager.GetSession(sessionId) is not TerminalSession session || string.IsNullOrEmpty(session.ExecId))
            return false;

        try
        {
            var execInspect = await _dockerClient.Exec.InspectContainerExecAsync(session.ExecId);
            return execInspect.Running;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "检查 exec 实例状态失败: SessionId={SessionId}, ExecId={ExecId}",
                sessionId, session.ExecId);
            return false;
        }
    }

    /// <inheritdoc />
    public byte[] GetSessionHistory(string sessionId)
    {
        return _sessionManager.GetHistory(sessionId);
    }

    public void RebindOutputCallback(string sessionId, string connectionId, Func<string, byte[], Task> onOutput)
    {
        var session = _sessionManager.GetSession(sessionId)
            ?? throw new KeyNotFoundException($"终端会话不存在: {sessionId}");
        session.ConnectionId = connectionId;
        session.OutputCallback = onOutput;
    }

    /// <inheritdoc />
    public async Task<string> DetectShellAsync(string containerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerId);

        foreach (var shell in ShellPriority)
        {
            if (await IsShellAvailableAsync(containerId, shell, cancellationToken))
            {
                _logger.LogDebug(
                    "检测到可用 shell: ContainerId={ContainerId}, Shell={Shell}",
                    containerId, shell);
                return shell;
            }
        }

        throw new NexusException(
            ErrorCodes.TermShellUnavailable,
            "容器中无可用的 shell（已尝试 /bin/bash、/bin/sh）",
            statusCode: 400);
    }

    /// <summary>
    /// 检测指定 shell 在容器中是否可用。
    /// 通过创建一个临时 exec 实例执行 shell 的 --version 或 -c exit 命令来验证。
    /// </summary>
    private async Task<bool> IsShellAvailableAsync(
        string containerId, string shell, CancellationToken cancellationToken)
    {
        try
        {
            var execCreateResponse = await _dockerClient.Exec.ExecCreateContainerAsync(
                containerId,
                new ContainerExecCreateParameters
                {
                    AttachStdin = false,
                    AttachStdout = true,
                    AttachStderr = true,
                    Tty = false,
                    Cmd = [shell, "-c", "exit 0"]
                },
                cancellationToken);

            using var stream = await _dockerClient.Exec.StartAndAttachContainerExecAsync(
                execCreateResponse.ID,
                tty: false,
                cancellationToken);

            // 等待 exec 完成，读取输出以确保流被消费
            using var stdout = new MemoryStream();
            using var stderr = new MemoryStream();
            await stream.CopyOutputToAsync(null, stdout, stderr, cancellationToken);

            // 检查 exec 退出码
            var execInspect = await _dockerClient.Exec.InspectContainerExecAsync(
                execCreateResponse.ID, cancellationToken);

            return execInspect.ExitCode == 0;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex,
                "Shell 检测失败: ContainerId={ContainerId}, Shell={Shell}",
                containerId, shell);
            return false;
        }
    }

    /// <summary>
    /// 检查 Docker 服务是否可用
    /// </summary>
    private async Task<bool> IsDockerAvailableAsync()
    {
        try
        {
            await _dockerClient.System.PingAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Docker 服务不可用");
            return false;
        }
    }

    /// <summary>
    /// 输出读取循环，持续从 exec 输出流读取数据并通过回调转发。
    /// 同时将输出数据追加到会话的历史缓冲区。
    /// </summary>
    private async Task ReadOutputLoopAsync(
        TerminalSession session,
        Func<string, byte[], Task> onOutput)
    {
        var buffer = new byte[OutputBufferSize];
        var cancellationToken = session.CancellationSource.Token;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var stream = session.MultiplexedStream;
                if (stream is null)
                    break;

                MultiplexedStream.ReadResult readResult;
                try
                {
                    readResult = await stream.ReadOutputAsync(buffer, 0, buffer.Length, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (readResult.EOF)
                {
                    // 流已结束（exec 实例已终止）
                    _logger.LogInformation(
                        "终端输出流已结束: SessionId={SessionId}",
                        session.SessionId);
                    break;
                }

                if (readResult.Count == 0)
                    continue;

                var data = buffer[..readResult.Count];

                // 追加到历史缓冲区
                _sessionManager.AppendToHistory(session.SessionId, data);

                // 通过回调转发输出数据
                try
                {
                    if (session.OutputCallback != null)
                    {
                        await session.OutputCallback(session.SessionId, data);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "转发终端输出失败: SessionId={SessionId}",
                        session.SessionId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 正常取消，忽略
        }
        catch (ObjectDisposedException)
        {
            // 流已被释放（会话关闭），正常退出
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "终端输出读取循环异常: SessionId={SessionId}",
                session.SessionId);
        }
        finally
        {
            _logger.LogDebug(
                "终端输出读取循环已退出: SessionId={SessionId}",
                session.SessionId);
        }
    }

    /// <summary>
    /// 获取活跃的终端会话，不存在或已关闭时抛出异常
    /// </summary>
    private TerminalSession GetActiveSession(string sessionId)
    {
        var session = _sessionManager.GetSession(sessionId) as TerminalSession ?? throw new NexusException(
                ErrorCodes.TermSessionNotFound,
                $"终端会话不存在: {sessionId}",
                statusCode: 404);
        if (session.CancellationSource.IsCancellationRequested)
        {
            throw new NexusException(
                ErrorCodes.TermSessionClosed,
                "终端会话已关闭",
                statusCode: 410);
        }

        return session;
    }

    /// <summary>
    /// 将 ITerminalSession 转换为 TerminalSessionDto
    /// </summary>
    private static TerminalSessionDto ToDto(ITerminalSession session)
    {
        return new TerminalSessionDto(
            SessionId: session.SessionId,
            ContainerId: session.ContainerId,
            ContainerName: session.ContainerName,
            Shell: session.Shell,
            Status: "active",
            CreatedAt: session.CreatedAt,
            UserId: session.UserId,
            UserName: session.UserName);
    }

    /// <summary>
    /// 释放服务持有的所有资源
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _dockerClient.Dispose();

        GC.SuppressFinalize(this);
    }
}
