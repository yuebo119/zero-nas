using System.Collections.Concurrent;

namespace Nexus.API.Hubs;

/// <summary>
/// 连接与会话的归属映射（Hub 实例按每次调用创建，跨调用状态必须放静态表）。
///
/// 断开清理只关闭该连接自己创建的会话：此前按 userId 清理全部会话，
/// 同一用户开两个标签页时，关掉其中一个会在 60 秒后把另一个正在使用的终端一起关掉。
/// </summary>
internal static class TerminalConnectionSessions
{
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> Map = new();

    /// <summary>登记某个连接创建的会话</summary>
    public static void Register(string connectionId, string sessionId)
    {
        Map.GetOrAdd(connectionId, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal))[sessionId] = 0;
    }

    /// <summary>把会话归属转移到新连接，旧连接断开时不再清理它。</summary>
    public static void Transfer(string sessionId, string newConnectionId)
    {
        foreach (var pair in Map)
        {
            pair.Value.TryRemove(sessionId, out _);
        }
        Register(newConnectionId, sessionId);
    }

    /// <summary>取出并移除该连接登记的会话（断开时调用）</summary>
    public static IReadOnlyList<string> TakeSessions(string connectionId) =>
        Map.TryRemove(connectionId, out var sessions) ? [.. sessions.Keys] : [];

    /// <summary>读取但保留（诊断/测试用）</summary>
    public static IReadOnlyList<string> PeekSessions(string connectionId) =>
        Map.TryGetValue(connectionId, out var sessions) ? [.. sessions.Keys] : [];

    /// <summary>清空全局表（测试隔离用）</summary>
    internal static void Clear() => Map.Clear();
}