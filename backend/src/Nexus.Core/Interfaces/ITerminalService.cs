// Nexus.Core/Interfaces/ITerminalService.cs
// 容器终端服务接口，负责与 Docker Engine 交互，管理 exec 实例的生命周期

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 容器终端服务接口。
/// 封装 Docker exec 操作，提供终端会话的创建、输入输出、调整大小和关闭等功能。
/// 通过 IDisposable 确保在服务销毁时释放所有活跃的 exec 资源。
/// </summary>
public interface ITerminalService : IDisposable
{
    /// <summary>
    /// 创建终端会话。
    /// 验证容器运行状态 → 检测/使用指定 shell → 创建 Docker exec 实例 →
    /// attach 双向数据流 → 注册会话到 SessionManager → 记录审计日志。
    /// </summary>
    /// <param name="request">创建终端会话请求，包含容器 ID、shell 类型、终端尺寸</param>
    /// <param name="onOutput">
    /// 终端输出回调，当 exec 实例产生 stdout/stderr 输出时调用。
    /// 参数为 (sessionId, outputData)，用于将数据转发至 SignalR 客户端。
    /// </param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>创建成功的终端会话信息</returns>
    /// <exception cref="InvalidOperationException">容器未运行（TERM_001）或 Docker 不可用（TERM_002）时抛出</exception>
    Task<TerminalSessionDto> CreateSessionAsync(
        CreateTerminalSessionRequest request,
        Func<string, byte[], Task> onOutput,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 向终端会话写入输入数据。
    /// 将用户输入写入 exec 实例的标准输入流，并记录会话活动以重置空闲计时器。
    /// </summary>
    /// <param name="sessionId">目标会话 ID</param>
    /// <param name="data">要写入的输入数据（原始字节）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <exception cref="KeyNotFoundException">会话不存在（TERM_003）时抛出</exception>
    /// <exception cref="InvalidOperationException">会话已关闭（TERM_004）时抛出</exception>
    Task WriteInputAsync(string sessionId, byte[] data, CancellationToken cancellationToken = default);

    /// <summary>
    /// 调整终端窗口大小。
    /// 调用 Docker Engine API 的 exec resize 接口更新终端尺寸，并同步更新会话的行列数。
    /// </summary>
    /// <param name="sessionId">目标会话 ID</param>
    /// <param name="cols">新的列数</param>
    /// <param name="rows">新的行数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <exception cref="KeyNotFoundException">会话不存在（TERM_003）时抛出</exception>
    Task ResizeAsync(string sessionId, int cols, int rows, CancellationToken cancellationToken = default);

    /// <summary>
    /// 关闭终端会话。
    /// 取消 CancellationToken → 关闭 exec 数据流 → 从 SessionManager 注销会话 → 记录审计日志。
    /// </summary>
    /// <param name="sessionId">要关闭的会话 ID</param>
    /// <param name="reason">关闭原因，默认为"用户关闭"</param>
    Task CloseSessionAsync(string sessionId, string reason = "用户关闭");

    /// <summary>
    /// 获取所有活跃的终端会话列表。
    /// 返回当前所有已注册且未关闭的会话信息。
    /// </summary>
    /// <returns>活跃会话的只读列表</returns>
    Task<IReadOnlyList<TerminalSessionDto>> GetActiveSessionsAsync();

    /// <summary>
    /// 获取指定会话的详细信息
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <returns>找到则返回会话信息，否则返回 null</returns>
    Task<TerminalSessionDto?> GetSessionAsync(string sessionId);

    /// <summary>
    /// 检查 exec 实例是否仍然存活。
    /// 用于重连时判断原有会话是否可以恢复。
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <returns>exec 实例存活返回 true，否则返回 false</returns>
    Task<bool> IsSessionAliveAsync(string sessionId);

    /// <summary>
    /// 获取会话的历史输出缓存。
    /// 从 SessionManager 的环形缓冲区中读取最近的终端输出数据，
    /// 用于重连时恢复终端内容。
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <returns>缓冲区中的历史数据，会话不存在时返回空数组</returns>
    byte[] GetSessionHistory(string sessionId);

    /// <summary>
    /// 重连后将会话输出回调绑定到新的 SignalR 连接。
    /// </summary>
    void RebindOutputCallback(string sessionId, string connectionId, Func<string, byte[], Task> onOutput);

    /// <summary>
    /// 检测容器中可用的 shell。
    /// 按照 /bin/bash → /bin/sh 的优先级顺序依次尝试，返回第一个可用的 shell。
    /// </summary>
    /// <param name="containerId">目标容器 ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>检测到的可用 shell 路径</returns>
    /// <exception cref="InvalidOperationException">容器中无可用 shell（TERM_005）时抛出</exception>
    Task<string> DetectShellAsync(string containerId, CancellationToken cancellationToken = default);
}
