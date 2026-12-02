// Nexus.Infrastructure/Docker/Terminal/TerminalSession.cs
// 终端会话内部模型，维护单个终端连接的完整状态

using Docker.DotNet;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Docker.Terminal;

/// <summary>
/// 终端会话内部模型。
/// 封装一个完整的终端连接实例，包含 Docker exec 信息、用户信息、
/// 数据流引用、生命周期控制和历史缓冲区。
/// 实现 <see cref="ITerminalSession"/> 接口，供 Core 层的会话管理器使用。
/// </summary>
public class TerminalSession : ITerminalSession
{
    /// <summary>
    /// 会话唯一标识符（32 位无连字符 GUID）
    /// </summary>
    public string SessionId { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// 目标容器 ID
    /// </summary>
    public string ContainerId { get; init; } = string.Empty;

    /// <summary>
    /// 目标容器名称（用于前端显示）
    /// </summary>
    public string ContainerName { get; init; } = string.Empty;

    /// <summary>
    /// Docker exec 实例 ID，创建 exec 后赋值
    /// </summary>
    public string ExecId { get; set; } = string.Empty;

    /// <summary>
    /// 使用的 shell 类型（如 /bin/bash、/bin/sh、/bin/zsh）
    /// </summary>
    public string Shell { get; init; } = "/bin/sh";

    /// <summary>
    /// 创建会话的用户 ID
    /// </summary>
    public string UserId { get; init; } = string.Empty;

    /// <summary>
    /// 创建会话的用户名
    /// </summary>
    public string UserName { get; init; } = string.Empty;

    /// <summary>
    /// SignalR 连接 ID，用于定向推送消息
    /// </summary>
    public string ConnectionId { get; set; } = string.Empty;

    /// <summary>
    /// 会话创建时间（UTC）
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// 最后活动时间（UTC），用于空闲检测
    /// </summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 终端列数
    /// </summary>
    public int Cols { get; set; } = 120;

    /// <summary>
    /// 终端行数
    /// </summary>
    public int Rows { get; set; } = 30;

    /// <summary>
    /// Docker exec 多路复用数据流（同时承载 stdin/stdout/stderr）。
    /// 在 TTY 模式下，MultiplexedStream 提供统一的读写接口。
    /// </summary>
    public MultiplexedStream? MultiplexedStream { get; set; }

    /// <summary>
    /// 会话取消令牌源，用于终止输出读取循环和清理资源
    /// </summary>
    public CancellationTokenSource CancellationSource { get; } = new();

    /// <summary>
    /// 环形缓冲区，缓存最近 50KB 终端输出用于重连时恢复历史
    /// </summary>
    public RingBuffer HistoryBuffer { get; } = new(50 * 1024);

    /// <summary>
    /// 当前输出回调；重连时替换，避免继续写入旧 SignalR 连接。
    /// </summary>
    public Func<string, byte[], Task>? OutputCallback { get; set; }

    private bool _disposed;

    /// <summary>
    /// 释放会话持有的所有资源：取消令牌、关闭数据流
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        // 取消所有进行中的操作
        if (!CancellationSource.IsCancellationRequested)
        {
            try
            {
                CancellationSource.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 忽略已释放的情况
            }
        }

        CancellationSource.Dispose();

        // 关闭多路复用数据流
        MultiplexedStream?.Dispose();

        // 清空历史缓冲区，避免残留敏感数据
        HistoryBuffer.Clear();

        GC.SuppressFinalize(this);
    }
}
