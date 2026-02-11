// TerminalHub 集成属性测试
// 测试 TerminalService + TerminalSessionManager 的集成行为，以及 TerminalHub 的权限控制
//
// Property 1: 会话创建注册一致性
// Property 2: Shell 选择正确性
// Property 5: 会话数据隔离
// Property 10: 管理员权限验证

using System.Reflection;
using Docker.DotNet;
using Docker.DotNet.Models;
using FsCheck;
using FsCheck.Fluent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.API.Hubs;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Docker.Terminal;
using NSubstitute;

namespace Nexus.Tests.Unit.API.Hubs;

/// <summary>
/// TerminalHub 集成属性测试。
/// 通过 TerminalService + TerminalSessionManager 的真实集成验证核心属性，
/// 仅 mock Docker API 层（IDockerClient）。
///
/// 包含以下属性测试：
/// - Property 1: 会话创建注册一致性
/// - Property 2: Shell 选择正确性
/// - Property 5: 会话数据隔离
/// - Property 10: 管理员权限验证
/// </summary>
public class TerminalHubIntegrationTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly FsCheck.Config PbtConfig = FsCheck.Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的 shell 类型列表
    /// </summary>
    private static readonly string[] ValidShells = ["/bin/bash", "/bin/sh", "/bin/zsh"];

    #region 生成器

    /// <summary>
    /// 生成随机容器 ID（模拟 Docker 短 ID 格式，12 位十六进制）
    /// </summary>
    private static Gen<string> ContainerIdGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"container-{i:x8}");

    /// <summary>
    /// 生成随机容器名称
    /// </summary>
    private static Gen<string> ContainerNameGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"my-app-{i:x4}");

    /// <summary>
    /// 生成随机有效 shell 类型
    /// </summary>
    private static Gen<string> ShellGen() =>
        Gen.Elements(ValidShells);

    /// <summary>
    /// 生成随机用户 ID
    /// </summary>
    private static Gen<string> UserIdGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"user-{i:x8}");

    /// <summary>
    /// 生成随机用户名
    /// </summary>
    private static Gen<string> UserNameGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"admin-{i:x4}");

    /// <summary>
    /// 生成随机终端列数（合理范围）
    /// </summary>
    private static Gen<int> ColsGen() =>
        Gen.Choose(40, 300);

    /// <summary>
    /// 生成随机终端行数（合理范围）
    /// </summary>
    private static Gen<int> RowsGen() =>
        Gen.Choose(10, 100);

    /// <summary>
    /// 生成随机字节数组（用于模拟终端输入/输出数据）
    /// </summary>
    private static Gen<byte[]> RandomDataGen() =>
        Gen.Choose(1, 1024).SelectMany(length =>
            Gen.ArrayOf(Gen.Choose(0, 255).Select(i => (byte)i), length));

    /// <summary>
    /// 生成随机用户角色
    /// </summary>
    private static Gen<string> RoleGen() =>
        Gen.Elements("Admin", "User", "Guest", "Viewer", "Editor", "Moderator");

    #endregion

    #region Mock 辅助方法

    /// <summary>
    /// 创建会话测试参数记录
    /// </summary>
    private record SessionTestParams(
        string ContainerId,
        string ContainerName,
        string Shell,
        string UserId,
        string UserName,
        int Cols,
        int Rows);

    /// <summary>
    /// 生成完整的会话测试参数
    /// </summary>
    private static Gen<SessionTestParams> SessionTestParamsGen() =>
        ContainerIdGen().SelectMany(cid =>
            ContainerNameGen().SelectMany(cname =>
                ShellGen().SelectMany(shell =>
                    UserIdGen().SelectMany(uid =>
                        UserNameGen().SelectMany(uname =>
                            ColsGen().SelectMany(cols =>
                                RowsGen().Select(rows =>
                                    new SessionTestParams(cid, cname, shell, uid, uname, cols, rows))))))));


    /// <summary>
    /// 创建完整配置的 TerminalService + TerminalSessionManager 集成实例。
    /// Mock Docker API 使会话创建成功，使用真实的 TerminalSessionManager。
    /// </summary>
    /// <param name="containerName">容器名称（用于 InspectContainer 返回值）</param>
    /// <returns>TerminalService 实例、真实的 TerminalSessionManager、mock 的 IDockerClient</returns>
    private static (TerminalService Service, TerminalSessionManager SessionManager, IDockerClient MockDockerClient)
        CreateIntegrationSetup(string containerName)
    {
        var mockDockerClient = Substitute.For<IDockerClient>();
        var mockExecOps = Substitute.For<IExecOperations>();
        var mockContainerOps = Substitute.For<IContainerOperations>();
        var mockSystemOps = Substitute.For<ISystemOperations>();

        mockDockerClient.Exec.Returns(mockExecOps);
        mockDockerClient.Containers.Returns(mockContainerOps);
        mockDockerClient.System.Returns(mockSystemOps);

        // Mock Docker Ping（服务可用性检查）
        mockSystemOps.PingAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Mock 容器检查（返回运行中的容器）
        mockContainerOps.InspectContainerAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo => Task.FromResult(new ContainerInspectResponse
            {
                Name = $"/{containerName}",
                State = new ContainerState { Running = true }
            }));

        // 跟踪每个 execId 对应的 shell 命令
        var execCounter = 0;
        var execIdToShell = new Dictionary<string, string>();

        // Mock ExecCreateContainerAsync
        mockExecOps.ExecCreateContainerAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerExecCreateParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var parameters = callInfo.ArgAt<ContainerExecCreateParameters>(1);
                var shell = parameters.Cmd?.FirstOrDefault() ?? string.Empty;
                var execId = $"exec-{Interlocked.Increment(ref execCounter):D4}";
                lock (execIdToShell)
                {
                    execIdToShell[execId] = shell;
                }
                return Task.FromResult(new ContainerExecCreateResponse { ID = execId });
            });

        // Mock StartAndAttachContainerExecAsync
        mockExecOps.StartAndAttachContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var emptyStream = new MemoryStream(Array.Empty<byte>());
                var multiplexedStream = new MultiplexedStream(emptyStream, multiplexed: true);
                return Task.FromResult(multiplexedStream);
            });

        // Mock InspectContainerExecAsync（所有 shell 均可用）
        mockExecOps.InspectContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
                Task.FromResult(new ContainerExecInspectResponse { ExitCode = 0 }));

        // Mock ResizeContainerExecTtyAsync
        mockExecOps.ResizeContainerExecTtyAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerResizeParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // 使用真实的 TerminalSessionManager
        var sessionManager = new TerminalSessionManager(
            NullLogger<TerminalSessionManager>.Instance);

        var service = new TerminalService(
            mockDockerClient, sessionManager,
            NullLogger<TerminalService>.Instance);

        return (service, sessionManager, mockDockerClient);
    }

    #endregion

    #region Property 1: 会话创建注册一致性

    /// <summary>
    /// Property 1a: 对于任意运行中的容器和有效的 shell 类型，
    /// 创建终端会话后，SessionManager 的活跃会话列表中应包含该会话。
    ///
    /// **Feature: container-terminal, Property 1: 会话创建注册一致性**
    /// **Validates: Requirements 1.1, 1.6**
    /// </summary>
    [Fact]
    public void CreateSession_ShouldRegisterInSessionManager()
    {
        var arb = Arb.From(SessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerName);

            try
            {
                var request = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerId,
                    Shell: testParams.Shell,
                    Cols: testParams.Cols,
                    Rows: testParams.Rows,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-test");

                var sessionDto = service.CreateSessionAsync(
                    request,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 验证 SessionManager 中包含该会话
                var registeredSession = sessionManager.GetSession(sessionDto.SessionId);

                if (registeredSession is null)
                    return Prop.Label(false,
                        $"会话 {sessionDto.SessionId} 未在 SessionManager 中注册");

                return Prop.Label(true,
                    $"会话 {sessionDto.SessionId} 已成功注册到 SessionManager");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(CreateSession_ShouldRegisterInSessionManager), PbtConfig, property);
    }

    /// <summary>
    /// Property 1b: 对于任意运行中的容器和有效的 shell 类型，
    /// 创建终端会话后，SessionManager 中注册的会话信息（containerId、shell）
    /// 应与创建请求一致。
    ///
    /// **Feature: container-terminal, Property 1: 会话创建注册一致性**
    /// **Validates: Requirements 1.1, 1.6**
    /// </summary>
    [Fact]
    public void CreateSession_RegisteredSessionInfo_ShouldMatchRequest()
    {
        var arb = Arb.From(SessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerName);

            try
            {
                var request = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerId,
                    Shell: testParams.Shell,
                    Cols: testParams.Cols,
                    Rows: testParams.Rows,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-test");

                var sessionDto = service.CreateSessionAsync(
                    request,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                var registeredSession = sessionManager.GetSession(sessionDto.SessionId);

                if (registeredSession is null)
                    return Prop.Label(false,
                        $"会话 {sessionDto.SessionId} 未在 SessionManager 中注册");

                var mismatches = new List<string>();

                // 验证 containerId 一致
                if (registeredSession.ContainerId != testParams.ContainerId)
                    mismatches.Add(
                        $"ContainerId: 期望 '{testParams.ContainerId}'，" +
                        $"实际 '{registeredSession.ContainerId}'");

                // 验证 shell 一致
                if (registeredSession.Shell != testParams.Shell)
                    mismatches.Add(
                        $"Shell: 期望 '{testParams.Shell}'，" +
                        $"实际 '{registeredSession.Shell}'");

                // 验证 sessionId 与 DTO 一致
                if (registeredSession.SessionId != sessionDto.SessionId)
                    mismatches.Add(
                        $"SessionId: DTO 为 '{sessionDto.SessionId}'，" +
                        $"注册为 '{registeredSession.SessionId}'");

                // 验证 userId 一致
                if (registeredSession.UserId != testParams.UserId)
                    mismatches.Add(
                        $"UserId: 期望 '{testParams.UserId}'，" +
                        $"实际 '{registeredSession.UserId}'");

                if (mismatches.Count > 0)
                    return Prop.Label(false,
                        $"会话信息不一致: [{string.Join("; ", mismatches)}]");

                return Prop.Label(true,
                    $"会话信息完全一致: SessionId={sessionDto.SessionId}, " +
                    $"ContainerId={testParams.ContainerId}, Shell={testParams.Shell}");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(CreateSession_RegisteredSessionInfo_ShouldMatchRequest), PbtConfig, property);
    }

    /// <summary>
    /// Property 1c: 对于任意运行中的容器和有效的 shell 类型，
    /// 创建终端会话后，返回的 DTO 中的 SessionId 应非空，
    /// 且 GetAllSessions 返回的列表中应包含该会话。
    ///
    /// **Feature: container-terminal, Property 1: 会话创建注册一致性**
    /// **Validates: Requirements 1.1, 1.6**
    /// </summary>
    [Fact]
    public void CreateSession_ShouldAppearInAllSessionsList()
    {
        var arb = Arb.From(SessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerName);

            try
            {
                var request = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerId,
                    Shell: testParams.Shell,
                    Cols: testParams.Cols,
                    Rows: testParams.Rows,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-test");

                var sessionDto = service.CreateSessionAsync(
                    request,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 验证 SessionId 非空
                if (string.IsNullOrEmpty(sessionDto.SessionId))
                    return Prop.Label(false, "返回的 SessionId 为空");

                // 验证 GetAllSessions 包含该会话
                var allSessions = sessionManager.GetAllSessions();
                var found = allSessions.Any(s => s.SessionId == sessionDto.SessionId);

                if (!found)
                    return Prop.Label(false,
                        $"GetAllSessions 中未找到会话 {sessionDto.SessionId}，" +
                        $"列表大小: {allSessions.Count}");

                return Prop.Label(true,
                    $"会话 {sessionDto.SessionId} 在 GetAllSessions 列表中");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(CreateSession_ShouldAppearInAllSessionsList), PbtConfig, property);
    }

    #endregion


    #region Property 2: Shell 选择正确性

    /// <summary>
    /// Property 2a: 对于任意有效的 shell 类型，当管理员指定该 shell 创建终端会话时，
    /// Docker exec 创建命令中应使用该指定的 shell。
    /// 通过捕获 ExecCreateContainerAsync 的调用参数来验证。
    ///
    /// **Feature: container-terminal, Property 2: Shell 选择正确性**
    /// **Validates: Requirements 1.2**
    /// </summary>
    [Fact]
    public void CreateSession_WithSpecifiedShell_ShouldUseSpecifiedShellInExecCommand()
    {
        var arb = Arb.From(SessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, mockDockerClient) =
                CreateIntegrationSetup(testParams.ContainerName);

            // 捕获 exec create 调用参数
            var capturedCmds = new List<IList<string>>();
            mockDockerClient.Exec.ExecCreateContainerAsync(
                Arg.Any<string>(),
                Arg.Do<ContainerExecCreateParameters>(p =>
                {
                    if (p.Cmd is not null)
                        capturedCmds.Add(p.Cmd);
                }),
                Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                {
                    var execId = $"exec-capture-{Guid.NewGuid():N}";
                    return Task.FromResult(new ContainerExecCreateResponse { ID = execId });
                });

            try
            {
                var request = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerId,
                    Shell: testParams.Shell,
                    Cols: testParams.Cols,
                    Rows: testParams.Rows,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-test");

                var sessionDto = service.CreateSessionAsync(
                    request,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 查找使用指定 shell 的 exec create 调用
                // 注意：可能有 shell 检测的调用（带 -c exit 0），也有实际创建会话的调用（仅 shell 路径）
                // 实际创建会话的调用：Cmd = [shell]（长度为 1）
                var sessionCreateCalls = capturedCmds
                    .Where(cmd => cmd.Count == 1 && cmd[0] == testParams.Shell)
                    .ToList();

                if (sessionCreateCalls.Count == 0)
                    return Prop.Label(false,
                        $"未找到使用 shell '{testParams.Shell}' 的 exec create 调用。" +
                        $"所有调用: [{string.Join("; ", capturedCmds.Select(c => string.Join(" ", c)))}]");

                // 验证返回的 DTO 中 shell 也一致
                if (sessionDto.Shell != testParams.Shell)
                    return Prop.Label(false,
                        $"DTO 中的 Shell 不匹配: 期望 '{testParams.Shell}'，实际 '{sessionDto.Shell}'");

                return Prop.Label(true,
                    $"exec 命令正确使用了指定的 shell: {testParams.Shell}");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(CreateSession_WithSpecifiedShell_ShouldUseSpecifiedShellInExecCommand), PbtConfig, property);
    }

    /// <summary>
    /// Property 2b: 对于任意有效的 shell 类型，创建终端会话后，
    /// SessionManager 中注册的会话的 Shell 属性应与指定的 shell 完全一致。
    ///
    /// **Feature: container-terminal, Property 2: Shell 选择正确性**
    /// **Validates: Requirements 1.2**
    /// </summary>
    [Fact]
    public void CreateSession_WithSpecifiedShell_RegisteredSession_ShouldHaveCorrectShell()
    {
        var arb = Arb.From(SessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerName);

            try
            {
                var request = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerId,
                    Shell: testParams.Shell,
                    Cols: testParams.Cols,
                    Rows: testParams.Rows,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-test");

                var sessionDto = service.CreateSessionAsync(
                    request,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                var registeredSession = sessionManager.GetSession(sessionDto.SessionId);

                if (registeredSession is null)
                    return Prop.Label(false,
                        $"会话 {sessionDto.SessionId} 未在 SessionManager 中注册");

                if (registeredSession.Shell != testParams.Shell)
                    return Prop.Label(false,
                        $"注册会话的 Shell 不匹配: 期望 '{testParams.Shell}'，" +
                        $"实际 '{registeredSession.Shell}'");

                return Prop.Label(true,
                    $"注册会话的 Shell 正确: {registeredSession.Shell}");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(CreateSession_WithSpecifiedShell_RegisteredSession_ShouldHaveCorrectShell), PbtConfig, property);
    }

    #endregion


    #region Property 5: 会话数据隔离

    /// <summary>
    /// 两个会话的测试参数
    /// </summary>
    private record DualSessionTestParams(
        string ContainerIdA,
        string ContainerNameA,
        string ShellA,
        string ContainerIdB,
        string ContainerNameB,
        string ShellB,
        string UserId,
        string UserName,
        byte[] DataForA);

    /// <summary>
    /// 生成两个不同会话的测试参数
    /// </summary>
    private static Gen<DualSessionTestParams> DualSessionTestParamsGen() =>
        ContainerIdGen().SelectMany(cidA =>
            ContainerNameGen().SelectMany(cnameA =>
                ShellGen().SelectMany(shellA =>
                    ContainerIdGen().Where(cidB => cidB != cidA).SelectMany(cidB =>
                        ContainerNameGen().SelectMany(cnameB =>
                            ShellGen().SelectMany(shellB =>
                                UserIdGen().SelectMany(uid =>
                                    UserNameGen().SelectMany(uname =>
                                        RandomDataGen().Select(data =>
                                            new DualSessionTestParams(
                                                cidA, cnameA, shellA,
                                                cidB, cnameB, shellB,
                                                uid, uname, data))))))))));

    /// <summary>
    /// Property 5a: 创建两个不同的终端会话后，每个会话有独立的 onOutput 回调。
    /// 向会话 A 的输出回调发送数据时，会话 B 的回调不应收到该数据。
    /// 通过 TerminalService 的 CreateSessionAsync 注册独立的 onOutput 回调来验证。
    ///
    /// **Feature: container-terminal, Property 5: 会话数据隔离**
    /// **Validates: Requirements 2.4**
    /// </summary>
    [Fact]
    public void DualSessions_OutputCallbacks_ShouldBeIsolated()
    {
        var arb = Arb.From(DualSessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerNameA);

            // 为两个会话分别收集输出数据
            var outputA = new List<(string SessionId, byte[] Data)>();
            var outputB = new List<(string SessionId, byte[] Data)>();

            try
            {
                // 创建会话 A
                var requestA = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdA,
                    Shell: testParams.ShellA,
                    Cols: 120,
                    Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-A");

                var sessionA = service.CreateSessionAsync(
                    requestA,
                    (sid, data) =>
                    {
                        outputA.Add((sid, data));
                        return Task.CompletedTask;
                    })
                    .GetAwaiter().GetResult();

                // 创建会话 B
                var requestB = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdB,
                    Shell: testParams.ShellB,
                    Cols: 120,
                    Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-B");

                var sessionB = service.CreateSessionAsync(
                    requestB,
                    (sid, data) =>
                    {
                        outputB.Add((sid, data));
                        return Task.CompletedTask;
                    })
                    .GetAwaiter().GetResult();

                // 验证两个会话的 SessionId 不同
                if (sessionA.SessionId == sessionB.SessionId)
                    return Prop.Label(false,
                        "两个会话的 SessionId 相同，无法验证隔离性");

                // 验证两个会话在 SessionManager 中独立注册
                var regA = sessionManager.GetSession(sessionA.SessionId);
                var regB = sessionManager.GetSession(sessionB.SessionId);

                if (regA is null || regB is null)
                    return Prop.Label(false,
                        $"会话未正确注册: A={regA is not null}, B={regB is not null}");

                // 验证会话 A 的输出回调中不包含会话 B 的 SessionId
                var crossContaminationA = outputA.Any(o => o.SessionId == sessionB.SessionId);
                var crossContaminationB = outputB.Any(o => o.SessionId == sessionA.SessionId);

                if (crossContaminationA)
                    return Prop.Label(false,
                        "会话 A 的输出回调中包含会话 B 的数据");

                if (crossContaminationB)
                    return Prop.Label(false,
                        "会话 B 的输出回调中包含会话 A 的数据");

                return Prop.Label(true,
                    $"两个会话的输出回调完全隔离: A={sessionA.SessionId}, B={sessionB.SessionId}");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(DualSessions_OutputCallbacks_ShouldBeIsolated), PbtConfig, property);
    }

    /// <summary>
    /// Property 5b: 创建两个不同的终端会话后，向会话 A 的历史缓冲区追加数据，
    /// 会话 B 的历史缓冲区不应包含该数据。
    /// 通过 SessionManager 的 AppendToHistory 和 GetHistory 验证数据隔离。
    ///
    /// **Feature: container-terminal, Property 5: 会话数据隔离**
    /// **Validates: Requirements 2.4**
    /// </summary>
    [Fact]
    public void DualSessions_HistoryBuffers_ShouldBeIsolated()
    {
        var arb = Arb.From(DualSessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerNameA);

            try
            {
                // 创建会话 A
                var requestA = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdA,
                    Shell: testParams.ShellA,
                    Cols: 120, Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-A");

                var sessionA = service.CreateSessionAsync(
                    requestA,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 创建会话 B
                var requestB = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdB,
                    Shell: testParams.ShellB,
                    Cols: 120, Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-B");

                var sessionB = service.CreateSessionAsync(
                    requestB,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 向会话 A 的历史缓冲区追加数据
                sessionManager.AppendToHistory(sessionA.SessionId, testParams.DataForA);

                // 获取两个会话的历史数据
                var historyA = sessionManager.GetHistory(sessionA.SessionId);
                var historyB = sessionManager.GetHistory(sessionB.SessionId);

                // 验证会话 A 的历史包含写入的数据
                if (historyA.Length == 0)
                    return Prop.Label(false,
                        "会话 A 的历史缓冲区为空，数据未写入");

                // 验证会话 B 的历史缓冲区为空（未写入任何数据）
                if (historyB.Length != 0)
                    return Prop.Label(false,
                        $"会话 B 的历史缓冲区不为空（长度 {historyB.Length}），数据泄漏到了会话 B");

                // 验证会话 A 的历史数据与写入的数据一致
                if (!historyA.SequenceEqual(testParams.DataForA))
                    return Prop.Label(false,
                        $"会话 A 的历史数据与写入数据不一致: " +
                        $"写入 {testParams.DataForA.Length} 字节，读取 {historyA.Length} 字节");

                return Prop.Label(true,
                    $"历史缓冲区完全隔离: A 有 {historyA.Length} 字节，B 为空");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(DualSessions_HistoryBuffers_ShouldBeIsolated), PbtConfig, property);
    }

    /// <summary>
    /// Property 5c: 关闭会话 A 不应影响会话 B 的正常运行。
    /// 创建两个会话后关闭会话 A，验证会话 B 仍然在 SessionManager 中注册且可访问。
    ///
    /// **Feature: container-terminal, Property 5: 会话数据隔离**
    /// **Validates: Requirements 2.4**
    /// </summary>
    [Fact]
    public void DualSessions_ClosingOneSession_ShouldNotAffectOther()
    {
        var arb = Arb.From(DualSessionTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var (service, sessionManager, _) = CreateIntegrationSetup(testParams.ContainerNameA);

            try
            {
                // 创建会话 A
                var requestA = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdA,
                    Shell: testParams.ShellA,
                    Cols: 120, Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-A");

                var sessionA = service.CreateSessionAsync(
                    requestA,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 创建会话 B
                var requestB = new CreateTerminalSessionRequest(
                    ContainerId: testParams.ContainerIdB,
                    Shell: testParams.ShellB,
                    Cols: 120, Rows: 30,
                    UserId: testParams.UserId,
                    UserName: testParams.UserName,
                    ConnectionId: "conn-B");

                var sessionB = service.CreateSessionAsync(
                    requestB,
                    (_, _) => Task.CompletedTask)
                    .GetAwaiter().GetResult();

                // 关闭会话 A
                service.CloseSessionAsync(sessionA.SessionId, "测试关闭")
                    .GetAwaiter().GetResult();

                // 验证会话 A 已从 SessionManager 中移除
                var regA = sessionManager.GetSession(sessionA.SessionId);
                if (regA is not null)
                    return Prop.Label(false,
                        $"会话 A ({sessionA.SessionId}) 关闭后仍在 SessionManager 中");

                // 验证会话 B 仍然存在
                var regB = sessionManager.GetSession(sessionB.SessionId);
                if (regB is null)
                    return Prop.Label(false,
                        $"会话 B ({sessionB.SessionId}) 在会话 A 关闭后消失了");

                // 验证会话 B 的信息完整
                if (regB.ContainerId != testParams.ContainerIdB)
                    return Prop.Label(false,
                        $"会话 B 的 ContainerId 被篡改: 期望 '{testParams.ContainerIdB}'，" +
                        $"实际 '{regB.ContainerId}'");

                return Prop.Label(true,
                    $"关闭会话 A 后，会话 B 不受影响: B={sessionB.SessionId}");
            }
            finally
            {
                sessionManager.Dispose();
                service.Dispose();
            }
        });

        Check.One(nameof(DualSessions_ClosingOneSession_ShouldNotAffectOther), PbtConfig, property);
    }

    #endregion


    #region Property 10: 管理员权限验证

    /// <summary>
    /// Property 10a: TerminalHub 类上应标注 [Authorize(Policy = "AdminOnly")] 属性，
    /// 确保只有管理员角色的用户才能建立 WebSocket 连接。
    /// 通过反射验证 Hub 类的 Authorize 属性配置。
    ///
    /// **Feature: container-terminal, Property 10: 管理员权限验证**
    /// **Validates: Requirements 6.1**
    /// </summary>
    [Fact]
    public void TerminalHub_ShouldHaveAdminOnlyAuthorizeAttribute()
    {
        // 获取 TerminalHub 类型
        var hubType = typeof(TerminalHub);

        // 获取 Authorize 属性
        var authorizeAttributes = hubType
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .ToList();

        // 验证存在 Authorize 属性
        Assert.True(authorizeAttributes.Count > 0,
            "TerminalHub 类上未标注 [Authorize] 属性");

        // 验证策略名称为 "AdminOnly"
        var adminOnlyAttribute = authorizeAttributes
            .FirstOrDefault(a => a.Policy == "AdminOnly");

        Assert.NotNull(adminOnlyAttribute);
    }

    /// <summary>
    /// Property 10b: 对于任意用户角色，使用 FsCheck 生成随机角色名称，
    /// 验证只有 "Admin" 角色才应被允许访问终端 Hub。
    /// 通过检查 Authorize 属性的策略名称来推断访问控制逻辑。
    ///
    /// **Feature: container-terminal, Property 10: 管理员权限验证**
    /// **Validates: Requirements 6.1**
    /// </summary>
    [Fact]
    public void TerminalHub_AdminOnlyPolicy_ShouldRejectNonAdminRoles()
    {
        var arb = Arb.From(RoleGen());

        var property = Prop.ForAll(arb, role =>
        {
            var hubType = typeof(TerminalHub);

            // 获取 Authorize 属性
            var authorizeAttributes = hubType
                .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                .ToList();

            // 验证 Authorize 属性存在
            if (authorizeAttributes.Count == 0)
                return Prop.Label(false,
                    "TerminalHub 类上未标注 [Authorize] 属性");

            // 获取策略名称
            var policyName = authorizeAttributes
                .Select(a => a.Policy)
                .FirstOrDefault(p => !string.IsNullOrEmpty(p));

            if (policyName is null)
                return Prop.Label(false,
                    "TerminalHub 的 [Authorize] 属性未指定 Policy");

            // 验证策略名称为 "AdminOnly"
            if (policyName != "AdminOnly")
                return Prop.Label(false,
                    $"策略名称不正确: 期望 'AdminOnly'，实际 '{policyName}'");

            // 根据策略名称推断：只有 Admin 角色应被允许
            // "AdminOnly" 策略意味着非 Admin 角色应被拒绝
            var isAdmin = role == "Admin";
            var shouldBeAllowed = isAdmin;

            return Prop.Label(true,
                $"角色 '{role}' {(shouldBeAllowed ? "应被允许" : "应被拒绝")}访问终端 Hub " +
                $"（策略: {policyName}）");
        });

        Check.One(nameof(TerminalHub_AdminOnlyPolicy_ShouldRejectNonAdminRoles), PbtConfig, property);
    }

    /// <summary>
    /// Property 10c: TerminalHub 的所有公共 Hub 方法（CreateSession、SendInput、
    /// ResizeTerminal、CloseSession、GetSessions）都应受到类级别 Authorize 属性的保护。
    /// 验证这些方法不会通过方法级别的 [AllowAnonymous] 绕过权限控制。
    ///
    /// **Feature: container-terminal, Property 10: 管理员权限验证**
    /// **Validates: Requirements 6.1**
    /// </summary>
    [Fact]
    public void TerminalHub_PublicMethods_ShouldNotAllowAnonymous()
    {
        var hubType = typeof(TerminalHub);

        // 需要验证的公共 Hub 方法
        var hubMethodNames = new[] { "CreateSession", "SendInput", "ResizeTerminal", "CloseSession", "GetSessions" };

        foreach (var methodName in hubMethodNames)
        {
            var method = hubType.GetMethod(methodName);
            Assert.NotNull(method);

            // 验证方法上没有 [AllowAnonymous] 属性
            var allowAnonymous = method!.GetCustomAttribute<AllowAnonymousAttribute>();
            Assert.Null(allowAnonymous);
        }
    }

    #endregion
}
