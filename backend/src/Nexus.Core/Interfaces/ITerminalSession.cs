// Nexus.Core/Interfaces/ITerminalSession.cs
// 终端会话抽象接口，遵循依赖倒置原则（DIP）
// Core 层定义抽象，Infrastructure 层提供具体实现

namespace Nexus.Core.Interfaces;

/// <summary>
/// 终端会话抽象接口。
/// 定义终端会话的只读属性契约，供 Core 层的会话管理器接口引用。
/// 具体实现（包含 Stream、CancellationTokenSource 等基础设施细节）位于 Infrastructure 层。
/// </summary>
public interface ITerminalSession : IDisposable
{
    /// <summary>
    /// 会话唯一标识符
    /// </summary>
    string SessionId { get; }

    /// <summary>
    /// 目标容器 ID
    /// </summary>
    string ContainerId { get; }

    /// <summary>
    /// 目标容器名称（用于前端显示）
    /// </summary>
    string ContainerName { get; }

    /// <summary>
    /// Docker exec 实例 ID
    /// </summary>
    string ExecId { get; set; }

    /// <summary>
    /// 使用的 shell 类型（如 /bin/bash、/bin/sh、/bin/zsh）
    /// </summary>
    string Shell { get; }

    /// <summary>
    /// 创建会话的用户 ID
    /// </summary>
    string UserId { get; }

    /// <summary>
    /// 创建会话的用户名
    /// </summary>
    string UserName { get; }

    /// <summary>
    /// SignalR 连接 ID，用于定向推送消息
    /// </summary>
    string ConnectionId { get; set; }

    /// <summary>
    /// 当前终端输出回调，重连时可替换。
    /// </summary>
    Func<string, byte[], Task>? OutputCallback { get; set; }

    /// <summary>
    /// 会话创建时间（UTC）
    /// </summary>
    DateTime CreatedAt { get; }

    /// <summary>
    /// 最后活动时间（UTC），用于空闲检测
    /// </summary>
    DateTime LastActivityAt { get; set; }

    /// <summary>
    /// 终端列数
    /// </summary>
    int Cols { get; set; }

    /// <summary>
    /// 终端行数
    /// </summary>
    int Rows { get; set; }
}
