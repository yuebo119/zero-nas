// Nexus.Core/Interfaces/ITerminalSessionManager.cs
// 终端会话管理器接口，负责会话生命周期管理、空闲检测、历史缓存

namespace Nexus.Core.Interfaces;

/// <summary>
/// 终端会话管理器接口。
/// 管理所有活跃终端会话的生命周期，包括注册/注销、活动跟踪、
/// 历史缓冲区管理和资源清理。
/// </summary>
public interface ITerminalSessionManager : IDisposable
{
    /// <summary>
    /// 注册新的终端会话到活跃会话列表
    /// </summary>
    /// <param name="session">要注册的终端会话</param>
    /// <exception cref="ArgumentNullException">session 为 null 时抛出</exception>
    /// <exception cref="InvalidOperationException">会话 ID 已存在时抛出</exception>
    void RegisterSession(ITerminalSession session);

    /// <summary>
    /// 从活跃会话列表中注销指定会话，并释放相关资源
    /// </summary>
    /// <param name="sessionId">要注销的会话 ID</param>
    /// <exception cref="ArgumentException">sessionId 为空时抛出</exception>
    void UnregisterSession(string sessionId);

    /// <summary>
    /// 获取指定 ID 的终端会话
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <returns>找到则返回会话实例，否则返回 null</returns>
    ITerminalSession? GetSession(string sessionId);

    /// <summary>
    /// 获取所有活跃的终端会话
    /// </summary>
    /// <returns>所有活跃会话的只读列表</returns>
    IReadOnlyList<ITerminalSession> GetAllSessions();

    /// <summary>
    /// 获取指定用户的所有终端会话
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>该用户的所有活跃会话的只读列表</returns>
    /// <exception cref="ArgumentException">userId 为空时抛出</exception>
    IReadOnlyList<ITerminalSession> GetUserSessions(string userId);

    /// <summary>
    /// 记录会话活动，重置空闲计时器。
    /// 每次用户输入时应调用此方法，防止会话因空闲被自动关闭。
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    void RecordActivity(string sessionId);

    /// <summary>
    /// 将终端输出数据追加到会话的历史缓冲区（环形缓冲区）。
    /// 缓冲区满时自动覆盖最旧的数据。
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <param name="data">要追加的输出数据</param>
    void AppendToHistory(string sessionId, byte[] data);

    /// <summary>
    /// 获取会话的历史缓冲区数据，用于重连时恢复终端内容
    /// </summary>
    /// <param name="sessionId">会话 ID</param>
    /// <returns>缓冲区中的历史数据，会话不存在时返回空数组</returns>
    byte[] GetHistory(string sessionId);

    /// <summary>
    /// 清理指定用户的所有终端会话，释放相关资源。
    /// 用于用户断开连接超时后的自动清理。
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task CleanupUserSessionsAsync(string userId);

    /// <summary>
    /// 清理所有终端会话，释放所有资源。
    /// 用于应用程序关闭时的全局清理。
    /// </summary>
    Task CleanupAllSessionsAsync();
}
