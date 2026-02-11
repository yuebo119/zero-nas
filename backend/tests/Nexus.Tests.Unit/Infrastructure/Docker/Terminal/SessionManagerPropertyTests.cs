// SessionManager 属性测试
// **Feature: container-terminal, Property 6: 多会话注册与查询一致性**
// **Validates: Requirements 4.1, 4.2**

using FsCheck;
using FsCheck.Fluent;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Infrastructure.Docker.Terminal;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// SessionManager 属性测试
/// 使用 FsCheck 生成随机注册/注销操作序列，验证 GetAllSessions 返回数量和内容正确。
/// **Feature: container-terminal, Property 6: 多会话注册与查询一致性**
/// **Validates: Requirements 4.1, 4.2**
/// </summary>
public class SessionManagerPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 创建一个用于测试的 SessionManager 实例
    /// </summary>
    private static TerminalSessionManager CreateManager() =>
        new(NullLogger<TerminalSessionManager>.Instance);

    #region 操作模型定义

    /// <summary>
    /// 会话操作类型：注册或注销
    /// </summary>
    private abstract record SessionOp;

    /// <summary>
    /// 注册操作：携带会话信息
    /// </summary>
    private record RegisterOp(string SessionId, string ContainerId, string ContainerName, string Shell) : SessionOp;

    /// <summary>
    /// 注销操作：通过索引引用已注册的会话（避免生成无效 sessionId）
    /// </summary>
    private record UnregisterOp(int RegisteredIndex) : SessionOp;

    #endregion

    #region 生成器

    /// <summary>
    /// 生成随机容器 ID（模拟 Docker 短 ID 格式）
    /// </summary>
    private static Gen<string> ContainerIdGen() =>
        Gen.Choose(0, int.MaxValue)
            .Select(i => $"container-{i:x8}");

    /// <summary>
    /// 生成随机容器名称
    /// </summary>
    private static Gen<string> ContainerNameGen() =>
        Gen.Elements("nginx", "redis", "postgres", "mysql", "mongo", "node-app", "api-server", "web-frontend");

    /// <summary>
    /// 生成随机 shell 类型
    /// </summary>
    private static Gen<string> ShellGen() =>
        Gen.Elements("/bin/bash", "/bin/sh", "/bin/zsh");

    /// <summary>
    /// 生成一个注册操作
    /// </summary>
    private static Gen<RegisterOp> RegisterOpGen() =>
        ContainerIdGen().SelectMany(cid =>
            ContainerNameGen().SelectMany(cname =>
                ShellGen().Select(shell =>
                    new RegisterOp(
                        SessionId: Guid.NewGuid().ToString("N"),
                        ContainerId: cid,
                        ContainerName: cname,
                        Shell: shell))));

    /// <summary>
    /// 生成操作序列：先生成若干注册操作，再随机穿插注销操作。
    /// 注销操作通过索引引用已注册的会话，确保操作序列合理。
    /// </summary>
    private static Gen<SessionOp[]> OpSequenceGen() =>
        Gen.Choose(1, 15).SelectMany(registerCount =>
            RegisterOpGen().ArrayOf()
                .Select(arr => arr.Length > registerCount ? arr[..registerCount] : arr)
                .Where(arr => arr.Length > 0)
                .SelectMany(registers =>
                {
                    var actualCount = registers.Length;
                    var unregisterCountGen = Gen.Choose(0, actualCount);

                    return unregisterCountGen.SelectMany(unregisterCount =>
                    {
                        if (unregisterCount == 0)
                            return Gen.Constant(registers.Cast<SessionOp>().ToArray());

                        // 从 [0, actualCount) 中随机选取不重复的索引作为注销目标
                        var allIndices = Enumerable.Range(0, actualCount).ToArray();
                        var indicesGen = Gen.Elements(allIndices)
                            .ArrayOf()
                            .Select(arr => arr.Distinct().Take(unregisterCount).ToArray());

                        return indicesGen.Select(indices =>
                        {
                            var ops = new List<SessionOp>();
                            ops.AddRange(registers);
                            foreach (var idx in indices)
                            {
                                ops.Add(new UnregisterOp(idx));
                            }
                            return ops.ToArray();
                        });
                    });
                }));

    #endregion

    #region 辅助方法：执行操作序列

    /// <summary>
    /// 执行操作序列，返回注册信息和注销集合用于验证
    /// </summary>
    private static (Dictionary<string, RegisterOp> RegisteredInfo, List<string> RegisteredOrder, HashSet<string> UnregisteredIds)
        ExecuteOps(TerminalSessionManager manager, SessionOp[] ops)
    {
        var registeredInfo = new Dictionary<string, RegisterOp>();
        var registeredOrder = new List<string>();
        var unregisteredIds = new HashSet<string>();

        foreach (var op in ops)
        {
            switch (op)
            {
                case RegisterOp reg:
                    var session = new TerminalSession
                    {
                        SessionId = reg.SessionId,
                        ContainerId = reg.ContainerId,
                        ContainerName = reg.ContainerName,
                        Shell = reg.Shell
                    };
                    manager.RegisterSession(session);
                    registeredInfo[reg.SessionId] = reg;
                    registeredOrder.Add(reg.SessionId);
                    break;

                case UnregisterOp unreg:
                    if (unreg.RegisteredIndex < registeredOrder.Count)
                    {
                        var sessionId = registeredOrder[unreg.RegisteredIndex];
                        if (!unregisteredIds.Contains(sessionId))
                        {
                            manager.UnregisterSession(sessionId);
                            unregisteredIds.Add(sessionId);
                        }
                    }
                    break;
            }
        }

        return (registeredInfo, registeredOrder, unregisteredIds);
    }

    #endregion

    #region Property 6a: GetAllSessions 返回数量等于已注册且未注销的会话数量

    /// <summary>
    /// Property 6a: 对于任意注册/注销操作序列，GetAllSessions 返回的会话数量
    /// 应等于已注册且未注销的会话数量。
    /// **Feature: container-terminal, Property 6: 多会话注册与查询一致性**
    /// **Validates: Requirements 4.1, 4.2**
    /// </summary>
    [Fact]
    public void GetAllSessions_Count_ShouldEqualRegisteredMinusUnregistered()
    {
        var arb = Arb.From(OpSequenceGen());

        var property = Prop.ForAll(arb, ops =>
        {
            using var manager = CreateManager();
            var (_, registeredOrder, unregisteredIds) = ExecuteOps(manager, ops);

            var allSessions = manager.GetAllSessions();
            var expectedCount = registeredOrder.Count - unregisteredIds.Count;

            return Prop.Label(
                allSessions.Count == expectedCount,
                $"GetAllSessions 数量不匹配：期望 {expectedCount}，实际 {allSessions.Count}。" +
                $"注册 {registeredOrder.Count} 个，注销 {unregisteredIds.Count} 个");
        });

        Check.One(nameof(GetAllSessions_Count_ShouldEqualRegisteredMinusUnregistered), PbtConfig, property);
    }

    #endregion

    #region Property 6b: GetAllSessions 返回的每个会话包含完整信息

    /// <summary>
    /// Property 6b: 对于任意注册/注销操作序列，GetAllSessions 返回的每个会话
    /// 应包含完整的 sessionId、containerId、containerName、shell 和 createdAt 信息，
    /// 且这些信息与注册时提供的一致。
    /// **Feature: container-terminal, Property 6: 多会话注册与查询一致性**
    /// **Validates: Requirements 4.1, 4.2**
    /// </summary>
    [Fact]
    public void GetAllSessions_EachSession_ShouldContainCompleteAndCorrectInfo()
    {
        var arb = Arb.From(OpSequenceGen());

        var property = Prop.ForAll(arb, ops =>
        {
            using var manager = CreateManager();
            var (registeredInfo, _, unregisteredIds) = ExecuteOps(manager, ops);

            var allSessions = manager.GetAllSessions();

            foreach (var s in allSessions)
            {
                // 1. sessionId 不为空
                if (string.IsNullOrEmpty(s.SessionId))
                    return Prop.Label(false, "会话的 SessionId 为空");

                // 2. 该会话应在注册信息中存在
                if (!registeredInfo.TryGetValue(s.SessionId, out var regOp))
                    return Prop.Label(false, $"返回了未注册的会话: {s.SessionId}");

                // 3. 该会话不应在已注销集合中
                if (unregisteredIds.Contains(s.SessionId))
                    return Prop.Label(false, $"返回了已注销的会话: {s.SessionId}");

                // 4. containerId 与注册时一致
                if (s.ContainerId != regOp.ContainerId)
                    return Prop.Label(false,
                        $"ContainerId 不匹配: 期望 {regOp.ContainerId}，实际 {s.ContainerId}");

                // 5. containerName 与注册时一致
                if (s.ContainerName != regOp.ContainerName)
                    return Prop.Label(false,
                        $"ContainerName 不匹配: 期望 {regOp.ContainerName}，实际 {s.ContainerName}");

                // 6. shell 与注册时一致
                if (s.Shell != regOp.Shell)
                    return Prop.Label(false,
                        $"Shell 不匹配: 期望 {regOp.Shell}，实际 {s.Shell}");

                // 7. createdAt 应为有效时间（非默认值）
                if (s.CreatedAt == default)
                    return Prop.Label(false,
                        $"会话 {s.SessionId} 的 CreatedAt 为默认值");
            }

            return Prop.Label(true, "所有会话信息完整且正确");
        });

        Check.One(nameof(GetAllSessions_EachSession_ShouldContainCompleteAndCorrectInfo), PbtConfig, property);
    }

    #endregion

    #region Property 6c: GetAllSessions 返回的会话 ID 集合与期望一致

    /// <summary>
    /// Property 6c: 对于任意注册/注销操作序列，GetAllSessions 返回的会话 ID 集合
    /// 应恰好等于「已注册 - 已注销」的会话 ID 集合（无多余、无遗漏）。
    /// **Feature: container-terminal, Property 6: 多会话注册与查询一致性**
    /// **Validates: Requirements 4.1, 4.2**
    /// </summary>
    [Fact]
    public void GetAllSessions_SessionIds_ShouldMatchExpectedSet()
    {
        var arb = Arb.From(OpSequenceGen());

        var property = Prop.ForAll(arb, ops =>
        {
            using var manager = CreateManager();
            var (_, registeredOrder, unregisteredIds) = ExecuteOps(manager, ops);

            var allSessions = manager.GetAllSessions();
            var actualIds = allSessions.Select(s => s.SessionId).ToHashSet();
            var expectedIds = registeredOrder.Where(id => !unregisteredIds.Contains(id)).ToHashSet();

            // 检查是否有多余的会话
            var extra = actualIds.Except(expectedIds).ToList();
            if (extra.Count > 0)
                return Prop.Label(false, $"GetAllSessions 返回了多余的会话: [{string.Join(", ", extra)}]");

            // 检查是否有遗漏的会话
            var missing = expectedIds.Except(actualIds).ToList();
            if (missing.Count > 0)
                return Prop.Label(false, $"GetAllSessions 遗漏了会话: [{string.Join(", ", missing)}]");

            return Prop.Label(true,
                $"会话 ID 集合完全匹配，共 {actualIds.Count} 个活跃会话");
        });

        Check.One(nameof(GetAllSessions_SessionIds_ShouldMatchExpectedSet), PbtConfig, property);
    }

    #endregion
}

/// <summary>
/// SessionManager 会话关闭清理属性测试
/// 使用 FsCheck 生成随机会话参数和历史数据，验证注销后活跃列表和历史缓冲区均被清理。
/// **Feature: container-terminal, Property 7: 会话关闭完整清理**
/// **Validates: Requirements 4.4, 4.5, 7.3**
/// </summary>
public class SessionManagerCloseCleanupPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 创建一个用于测试的 SessionManager 实例
    /// </summary>
    private static TerminalSessionManager CreateManager() =>
        new(NullLogger<TerminalSessionManager>.Instance);

    #region 生成器

    /// <summary>
    /// 生成随机容器 ID（模拟 Docker 短 ID 格式）
    /// </summary>
    private static Gen<string> ContainerIdGen() =>
        Gen.Choose(0, int.MaxValue)
            .Select(i => $"container-{i:x8}");

    /// <summary>
    /// 生成随机容器名称
    /// </summary>
    private static Gen<string> ContainerNameGen() =>
        Gen.Elements("nginx", "redis", "postgres", "mysql", "mongo", "node-app", "api-server", "web-frontend");

    /// <summary>
    /// 生成随机 shell 类型
    /// </summary>
    private static Gen<string> ShellGen() =>
        Gen.Elements("/bin/bash", "/bin/sh", "/bin/zsh");

    /// <summary>
    /// 生成随机历史数据（1 ~ 2048 字节的随机字节数组）
    /// </summary>
    private static Gen<byte[]> HistoryDataGen() =>
        Gen.Choose(1, 2048).SelectMany(size =>
            Gen.Choose(0, 255)
                .ArrayOf()
                .Select(arr => arr.Length > size ? arr[..size] : arr)
                .Where(arr => arr.Length > 0)
                .Select(arr => arr.Select(i => (byte)i).ToArray()));

    /// <summary>
    /// 生成随机会话参数（containerId、containerName、shell）
    /// </summary>
    private static Gen<(string ContainerId, string ContainerName, string Shell)> SessionParamsGen() =>
        ContainerIdGen().SelectMany(cid =>
            ContainerNameGen().SelectMany(cname =>
                ShellGen().Select(shell => (cid, cname, shell))));

    #endregion

    #region Property 7a: 注销后 GetSession 返回 null

    /// <summary>
    /// Property 7a: 对于任意活跃的终端会话，注销后 GetSession 应返回 null。
    /// **Feature: container-terminal, Property 7: 会话关闭完整清理**
    /// **Validates: Requirements 4.4, 4.5, 7.3**
    /// </summary>
    [Fact]
    public void UnregisterSession_GetSession_ShouldReturnNull()
    {
        var arb = Arb.From(SessionParamsGen().Select(p =>
            (p.ContainerId, p.ContainerName, p.Shell, SessionId: Guid.NewGuid().ToString("N"))));

        var property = Prop.ForAll(arb, param =>
        {
            using var manager = CreateManager();

            // 创建并注册会话
            var session = new TerminalSession
            {
                SessionId = param.SessionId,
                ContainerId = param.ContainerId,
                ContainerName = param.ContainerName,
                Shell = param.Shell
            };
            manager.RegisterSession(session);

            // 确认注册成功
            var beforeClose = manager.GetSession(param.SessionId);
            if (beforeClose is null)
                return Prop.Label(false, "注册后 GetSession 返回 null，注册失败");

            // 注销会话
            manager.UnregisterSession(param.SessionId);

            // 验证 GetSession 返回 null
            var afterClose = manager.GetSession(param.SessionId);
            return Prop.Label(
                afterClose is null,
                $"注销后 GetSession 应返回 null，实际返回了非 null 值: SessionId={param.SessionId}");
        });

        Check.One(nameof(UnregisterSession_GetSession_ShouldReturnNull), PbtConfig, property);
    }

    #endregion

    #region Property 7b: 注销后 GetAllSessions 不包含该会话

    /// <summary>
    /// Property 7b: 对于任意活跃的终端会话，注销后 GetAllSessions 不应包含该会话。
    /// **Feature: container-terminal, Property 7: 会话关闭完整清理**
    /// **Validates: Requirements 4.4, 4.5, 7.3**
    /// </summary>
    [Fact]
    public void UnregisterSession_GetAllSessions_ShouldNotContainSession()
    {
        var arb = Arb.From(SessionParamsGen().Select(p =>
            (p.ContainerId, p.ContainerName, p.Shell, SessionId: Guid.NewGuid().ToString("N"))));

        var property = Prop.ForAll(arb, param =>
        {
            using var manager = CreateManager();

            // 创建并注册会话
            var session = new TerminalSession
            {
                SessionId = param.SessionId,
                ContainerId = param.ContainerId,
                ContainerName = param.ContainerName,
                Shell = param.Shell
            };
            manager.RegisterSession(session);

            // 确认活跃列表包含该会话
            var beforeSessions = manager.GetAllSessions();
            if (!beforeSessions.Any(s => s.SessionId == param.SessionId))
                return Prop.Label(false, "注册后 GetAllSessions 不包含该会话");

            // 注销会话
            manager.UnregisterSession(param.SessionId);

            // 验证活跃列表不包含该会话
            var afterSessions = manager.GetAllSessions();
            var stillContains = afterSessions.Any(s => s.SessionId == param.SessionId);
            return Prop.Label(
                !stillContains,
                $"注销后 GetAllSessions 仍包含该会话: SessionId={param.SessionId}");
        });

        Check.One(nameof(UnregisterSession_GetAllSessions_ShouldNotContainSession), PbtConfig, property);
    }

    #endregion

    #region Property 7c: 注销后 GetHistory 返回空数组

    /// <summary>
    /// Property 7c: 对于任意活跃的终端会话，写入历史数据后注销，GetHistory 应返回空数组。
    /// **Feature: container-terminal, Property 7: 会话关闭完整清理**
    /// **Validates: Requirements 4.4, 4.5, 7.3**
    /// </summary>
    [Fact]
    public void UnregisterSession_GetHistory_ShouldReturnEmptyArray()
    {
        var arb = Arb.From(
            SessionParamsGen().SelectMany(p =>
                HistoryDataGen().Select(data =>
                    (p.ContainerId, p.ContainerName, p.Shell,
                     SessionId: Guid.NewGuid().ToString("N"),
                     HistoryData: data))));

        var property = Prop.ForAll(arb, param =>
        {
            using var manager = CreateManager();

            // 创建并注册会话
            var session = new TerminalSession
            {
                SessionId = param.SessionId,
                ContainerId = param.ContainerId,
                ContainerName = param.ContainerName,
                Shell = param.Shell
            };
            manager.RegisterSession(session);

            // 写入历史数据
            manager.AppendToHistory(param.SessionId, param.HistoryData);

            // 确认历史数据已写入
            var beforeHistory = manager.GetHistory(param.SessionId);
            if (beforeHistory.Length == 0)
                return Prop.Label(false, "写入历史数据后 GetHistory 返回空数组，写入失败");

            // 注销会话
            manager.UnregisterSession(param.SessionId);

            // 验证 GetHistory 返回空数组（会话已不存在，GetHistory 对不存在的会话返回空数组）
            var afterHistory = manager.GetHistory(param.SessionId);
            return Prop.Label(
                afterHistory.Length == 0,
                $"注销后 GetHistory 应返回空数组，实际返回 {afterHistory.Length} 字节: SessionId={param.SessionId}");
        });

        Check.One(nameof(UnregisterSession_GetHistory_ShouldReturnEmptyArray), PbtConfig, property);
    }

    #endregion
}

/// <summary>
/// SessionManager 空闲超时管理属性测试
/// 使用 FsCheck 生成随机时间间隔，验证空闲检测和超时关闭逻辑。
/// **Feature: container-terminal, Property 12: 空闲超时管理**
/// **Validates: Requirements 9.1, 9.3**
/// </summary>
public class SessionManagerIdleTimeoutPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    #region 生成器

    /// <summary>
    /// 生成 0 ~ 29 分钟的空闲时间（未达到空闲阈值）
    /// </summary>
    private static Gen<TimeSpan> ActiveIdleDurationGen() =>
        Gen.Choose(0, 29 * 60 - 1)
            .Select(seconds => TimeSpan.FromSeconds(seconds));

    /// <summary>
    /// 生成 30 ~ 34 分钟的空闲时间（达到空闲阈值但未达到超时阈值，应触发空闲警告）
    /// </summary>
    private static Gen<TimeSpan> IdleWarningDurationGen() =>
        Gen.Choose(30 * 60, 35 * 60 - 1)
            .Select(seconds => TimeSpan.FromSeconds(seconds));

    /// <summary>
    /// 生成 35 ~ 120 分钟的空闲时间（超过超时阈值，应自动关闭）
    /// </summary>
    private static Gen<TimeSpan> TimeoutDurationGen() =>
        Gen.Choose(35 * 60, 120 * 60)
            .Select(seconds => TimeSpan.FromSeconds(seconds));

    /// <summary>
    /// 创建一个测试用的 TerminalSession
    /// </summary>
    private static TerminalSession CreateTestSession(DateTime lastActivityAt) =>
        new()
        {
            SessionId = Guid.NewGuid().ToString("N"),
            ContainerId = $"container-{Guid.NewGuid():N}"[..20],
            ContainerName = "test-container",
            Shell = "/bin/sh",
            UserId = "test-user",
            LastActivityAt = lastActivityAt
        };

    #endregion

    #region Property 12a: 空闲时间未达 30 分钟的会话不应被标记为空闲或关闭

    /// <summary>
    /// Property 12a: 对于任意终端会话，如果最后活动时间距当前时间不超过 30 分钟，
    /// 该会话不应被标记为空闲（不触发空闲警告），也不应被关闭。
    /// **Feature: container-terminal, Property 12: 空闲超时管理**
    /// **Validates: Requirements 9.1, 9.3**
    /// </summary>
    [Fact]
    public void CheckIdleSessions_ActiveSession_ShouldNotTriggerWarningOrTimeout()
    {
        var arb = Arb.From(ActiveIdleDurationGen());

        var property = Prop.ForAll(arb, idleDuration =>
        {
            // 基准时间
            var baseTime = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            var currentTime = baseTime + idleDuration;

            // 注入时间提供器，返回 "当前时间" = baseTime + idleDuration
            // 会话的 LastActivityAt = baseTime，所以空闲时长 = idleDuration
            using var manager = new TerminalSessionManager(
                NullLogger<TerminalSessionManager>.Instance,
                () => currentTime);

            var session = CreateTestSession(lastActivityAt: baseTime);
            manager.RegisterSession(session);

            // 记录回调是否被触发
            var idleWarningTriggered = false;
            var timeoutTriggered = false;
            manager.OnIdleWarning = (_, _) => idleWarningTriggered = true;
            manager.OnSessionTimeout = (_, _) => timeoutTriggered = true;

            // 触发空闲检测
            manager.TriggerIdleCheck();

            // 验证：会话仍在活跃列表中
            var allSessions = manager.GetAllSessions();
            var sessionStillActive = allSessions.Any(s => s.SessionId == session.SessionId);

            if (!sessionStillActive)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话不应被关闭，但已从活跃列表中移除");

            if (idleWarningTriggered)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话不应触发空闲警告");

            if (timeoutTriggered)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话不应触发超时回调");

            return Prop.Label(true,
                $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话保持活跃，符合预期");
        });

        Check.One(nameof(CheckIdleSessions_ActiveSession_ShouldNotTriggerWarningOrTimeout), PbtConfig, property);
    }

    #endregion

    #region Property 12b: 空闲 30~35 分钟的会话应触发空闲警告但不被关闭

    /// <summary>
    /// Property 12b: 对于任意终端会话，如果最后活动时间距当前时间在 30~35 分钟之间，
    /// 该会话应触发空闲警告（OnIdleWarning 回调），但不应被自动关闭。
    /// 警告中的剩余秒数应等于 (35分钟 - 实际空闲时长) 的秒数。
    /// **Feature: container-terminal, Property 12: 空闲超时管理**
    /// **Validates: Requirements 9.1, 9.3**
    /// </summary>
    [Fact]
    public void CheckIdleSessions_IdleSession_ShouldTriggerWarningButNotClose()
    {
        var arb = Arb.From(IdleWarningDurationGen());

        var property = Prop.ForAll(arb, idleDuration =>
        {
            var baseTime = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            var currentTime = baseTime + idleDuration;

            using var manager = new TerminalSessionManager(
                NullLogger<TerminalSessionManager>.Instance,
                () => currentTime);

            var session = CreateTestSession(lastActivityAt: baseTime);
            manager.RegisterSession(session);

            // 记录回调
            string? warningSessionId = null;
            int? warningRemainingSeconds = null;
            var timeoutTriggered = false;

            manager.OnIdleWarning = (sid, remaining) =>
            {
                warningSessionId = sid;
                warningRemainingSeconds = remaining;
            };
            manager.OnSessionTimeout = (_, _) => timeoutTriggered = true;

            // 触发空闲检测
            manager.TriggerIdleCheck();

            // 验证：会话仍在活跃列表中（未被关闭）
            var allSessions = manager.GetAllSessions();
            var sessionStillActive = allSessions.Any(s => s.SessionId == session.SessionId);

            if (!sessionStillActive)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话不应被关闭（阈值 35 分钟），但已从活跃列表中移除");

            if (timeoutTriggered)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话不应触发超时回调");

            // 验证：空闲警告已触发
            if (warningSessionId is null)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话应触发空闲警告，但 OnIdleWarning 未被调用");

            if (warningSessionId != session.SessionId)
                return Prop.Label(false,
                    $"空闲警告的 sessionId 不匹配：期望 {session.SessionId}，实际 {warningSessionId}");

            // 验证：剩余秒数正确（35 分钟 - 实际空闲时长）
            var expectedRemaining = (int)(TerminalSessionManager.TimeoutThreshold - idleDuration).TotalSeconds;
            if (warningRemainingSeconds != expectedRemaining)
                return Prop.Label(false,
                    $"空闲警告的剩余秒数不匹配：期望 {expectedRemaining}，实际 {warningRemainingSeconds}。" +
                    $"空闲时长 {idleDuration.TotalMinutes:F1} 分钟");

            return Prop.Label(true,
                $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话正确触发警告，剩余 {warningRemainingSeconds} 秒");
        });

        Check.One(nameof(CheckIdleSessions_IdleSession_ShouldTriggerWarningButNotClose), PbtConfig, property);
    }

    #endregion

    #region Property 12c: 空闲超过 35 分钟的会话应被自动关闭

    /// <summary>
    /// Property 12c: 对于任意终端会话，如果最后活动时间距当前时间超过 35 分钟，
    /// 该会话应被自动关闭（从活跃列表中移除），并触发 OnSessionTimeout 回调。
    /// **Feature: container-terminal, Property 12: 空闲超时管理**
    /// **Validates: Requirements 9.1, 9.3**
    /// </summary>
    [Fact]
    public void CheckIdleSessions_TimedOutSession_ShouldBeAutoClosed()
    {
        var arb = Arb.From(TimeoutDurationGen());

        var property = Prop.ForAll(arb, idleDuration =>
        {
            var baseTime = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            var currentTime = baseTime + idleDuration;

            using var manager = new TerminalSessionManager(
                NullLogger<TerminalSessionManager>.Instance,
                () => currentTime);

            var session = CreateTestSession(lastActivityAt: baseTime);
            manager.RegisterSession(session);

            // 记录回调
            string? timeoutSessionId = null;
            string? timeoutReason = null;

            manager.OnSessionTimeout = (sid, reason) =>
            {
                timeoutSessionId = sid;
                timeoutReason = reason;
            };

            // 触发空闲检测
            manager.TriggerIdleCheck();

            // 验证：会话已从活跃列表中移除
            var allSessions = manager.GetAllSessions();
            var sessionStillActive = allSessions.Any(s => s.SessionId == session.SessionId);

            if (sessionStillActive)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话应被自动关闭（阈值 35 分钟），但仍在活跃列表中");

            // 验证：超时回调已触发
            if (timeoutSessionId is null)
                return Prop.Label(false,
                    $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话应触发超时回调，但 OnSessionTimeout 未被调用");

            if (timeoutSessionId != session.SessionId)
                return Prop.Label(false,
                    $"超时回调的 sessionId 不匹配：期望 {session.SessionId}，实际 {timeoutSessionId}");

            if (string.IsNullOrEmpty(timeoutReason))
                return Prop.Label(false,
                    "超时回调的关闭原因不应为空");

            // 验证：GetSession 返回 null
            var closedSession = manager.GetSession(session.SessionId);
            if (closedSession is not null)
                return Prop.Label(false,
                    $"超时关闭后 GetSession 应返回 null，但返回了非 null 值");

            return Prop.Label(true,
                $"空闲 {idleDuration.TotalMinutes:F1} 分钟的会话已被正确自动关闭");
        });

        Check.One(nameof(CheckIdleSessions_TimedOutSession_ShouldBeAutoClosed), PbtConfig, property);
    }

    #endregion

    #region Property 12d: RecordActivity 重置空闲计时器后，会话不应被标记为空闲

    /// <summary>
    /// Property 12d: 对于任意终端会话，即使已空闲超过 30 分钟，
    /// 如果在空闲检测前调用了 RecordActivity（模拟用户输入），
    /// 该会话不应被标记为空闲或关闭。
    /// **Feature: container-terminal, Property 12: 空闲超时管理**
    /// **Validates: Requirements 9.1, 9.3**
    /// </summary>
    [Fact]
    public void CheckIdleSessions_AfterRecordActivity_ShouldResetIdleTimer()
    {
        // 生成一个原本会触发超时的空闲时长（35~120 分钟）
        var arb = Arb.From(TimeoutDurationGen());

        var property = Prop.ForAll(arb, originalIdleDuration =>
        {
            var baseTime = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            // 当前时间 = 基准时间 + 原始空闲时长
            var currentTime = baseTime + originalIdleDuration;

            using var manager = new TerminalSessionManager(
                NullLogger<TerminalSessionManager>.Instance,
                () => currentTime);

            var session = CreateTestSession(lastActivityAt: baseTime);
            manager.RegisterSession(session);

            // 在空闲检测前调用 RecordActivity，将 LastActivityAt 重置为当前时间
            manager.RecordActivity(session.SessionId);

            var idleWarningTriggered = false;
            var timeoutTriggered = false;
            manager.OnIdleWarning = (_, _) => idleWarningTriggered = true;
            manager.OnSessionTimeout = (_, _) => timeoutTriggered = true;

            // 触发空闲检测
            manager.TriggerIdleCheck();

            // 验证：会话仍在活跃列表中
            var allSessions = manager.GetAllSessions();
            var sessionStillActive = allSessions.Any(s => s.SessionId == session.SessionId);

            if (!sessionStillActive)
                return Prop.Label(false,
                    "RecordActivity 后会话不应被关闭，但已从活跃列表中移除");

            if (idleWarningTriggered)
                return Prop.Label(false,
                    "RecordActivity 后会话不应触发空闲警告");

            if (timeoutTriggered)
                return Prop.Label(false,
                    "RecordActivity 后会话不应触发超时回调");

            return Prop.Label(true,
                "RecordActivity 正确重置了空闲计时器，会话保持活跃");
        });

        Check.One(nameof(CheckIdleSessions_AfterRecordActivity_ShouldResetIdleTimer), PbtConfig, property);
    }

    #endregion
}
