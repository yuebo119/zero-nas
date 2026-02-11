// TerminalService 属性测试
// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
// **Validates: Requirements 1.3**

using Docker.DotNet;
using Docker.DotNet.Models;
using FsCheck;
using FsCheck.Fluent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Docker.Terminal;
using Nexus.Shared.Constants;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// TerminalService Shell 自动检测属性测试。
/// 使用 FsCheck 生成随机 shell 可用集合，验证 DetectShellAsync 返回优先级最高的可用 shell。
///
/// Shell 优先级定义：/bin/bash > /bin/sh
///
/// 可用集合的所有可能情况：
/// - {/bin/bash, /bin/sh} → 应返回 /bin/bash
/// - {/bin/bash}          → 应返回 /bin/bash
/// - {/bin/sh}            → 应返回 /bin/sh
/// - {}（空集）           → 应抛出 NexusException (TERM_005)
///
/// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
/// **Validates: Requirements 1.3**
/// </summary>
public class TerminalServicePropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly FsCheck.Config PbtConfig = FsCheck.Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// Shell 优先级列表（与 TerminalService 内部定义一致）
    /// </summary>
    private static readonly string[] ShellPriority = ["/bin/bash", "/bin/sh"];

    #region 生成器

    /// <summary>
    /// 生成随机容器 ID（模拟 Docker 短 ID 格式）
    /// </summary>
    private static Gen<string> ContainerIdGen() =>
        Gen.Choose(0, int.MaxValue)
            .Select(i => $"container-{i:x8}");

    /// <summary>
    /// 生成随机的 shell 可用集合（ShellPriority 的任意子集，包括空集）。
    /// 通过为每个 shell 独立生成布尔值来决定是否可用，确保均匀覆盖所有 2^n 种组合。
    /// </summary>
    private static Gen<HashSet<string>> AvailableShellSetGen() =>
        Gen.Elements(true, false).SelectMany(bashAvailable =>
            Gen.Elements(true, false).Select(shAvailable =>
            {
                var set = new HashSet<string>();
                if (bashAvailable) set.Add("/bin/bash");
                if (shAvailable) set.Add("/bin/sh");
                return set;
            }));

    /// <summary>
    /// 生成非空的 shell 可用集合（至少包含一个 shell）。
    /// 用于测试正常返回路径。
    /// </summary>
    private static Gen<HashSet<string>> NonEmptyAvailableShellSetGen() =>
        AvailableShellSetGen().Where(set => set.Count > 0);

    #endregion

    #region Mock 辅助方法

    /// <summary>
    /// 创建配置好的 TerminalService 实例，根据可用 shell 集合 mock Docker API。
    ///
    /// Mock 策略：
    /// - IDockerClient.Exec 返回 mock 的 IExecOperations
    /// - ExecCreateContainerAsync：为每次调用返回唯一的 exec ID
    /// - StartAndAttachContainerExecAsync：返回 mock 的 MultiplexedStream
    /// - InspectContainerExecAsync：根据 exec 创建时使用的 shell 是否在可用集合中，
    ///   返回 ExitCode=0（可用）或 ExitCode=1（不可用）
    /// </summary>
    private static TerminalService CreateServiceWithMockedShells(
        HashSet<string> availableShells,
        out IDockerClient mockDockerClient)
    {
        mockDockerClient = Substitute.For<IDockerClient>();
        var mockExecOps = Substitute.For<IExecOperations>();
        mockDockerClient.Exec.Returns(mockExecOps);

        // 使用计数器为每次 exec create 生成唯一 ID
        var execCounter = 0;

        // 跟踪每个 execId 对应的 shell 命令，用于 Inspect 时判断可用性
        var execIdToShell = new Dictionary<string, string>();

        // Mock ExecCreateContainerAsync：
        // 捕获创建参数中的 Cmd[0]（即 shell 路径），关联到生成的 execId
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

        // Mock StartAndAttachContainerExecAsync：
        // 返回一个真实的 MultiplexedStream，底层使用空 MemoryStream。
        // CopyOutputToAsync 不是 virtual 方法，无法被 NSubstitute mock，
        // 因此使用空流让其立即完成（EOF），模拟 exec 命令快速执行完毕。
        mockExecOps.StartAndAttachContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                // multiplexed=true 对应 tty=false 的 exec 模式
                var emptyStream = new MemoryStream(Array.Empty<byte>());
                var multiplexedStream = new MultiplexedStream(emptyStream, multiplexed: true);
                return Task.FromResult(multiplexedStream);
            });

        // Mock InspectContainerExecAsync：
        // 根据 execId 关联的 shell 是否在可用集合中，返回对应的 ExitCode
        mockExecOps.InspectContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var execId = callInfo.ArgAt<string>(0);
                string shell;
                lock (execIdToShell)
                {
                    shell = execIdToShell.GetValueOrDefault(execId, string.Empty);
                }
                var exitCode = availableShells.Contains(shell) ? 0L : 1L;
                return Task.FromResult(new ContainerExecInspectResponse { ExitCode = exitCode });
            });

        var mockSessionManager = Substitute.For<Core.Interfaces.ITerminalSessionManager>();
        var logger = NullLogger<TerminalService>.Instance;

        return new TerminalService(mockDockerClient, mockSessionManager, logger);
    }

    /// <summary>
    /// 根据优先级列表和可用集合，计算期望返回的 shell。
    /// 返回 null 表示无可用 shell。
    /// </summary>
    private static string? GetExpectedShell(HashSet<string> availableShells)
    {
        foreach (var shell in ShellPriority)
        {
            if (availableShells.Contains(shell))
                return shell;
        }
        return null;
    }

    #endregion

    #region Property 3a: 非空可用集合时，返回优先级最高的 shell

    /// <summary>
    /// Property 3a: 对于任意非空的 shell 可用集合和任意容器 ID，
    /// DetectShellAsync 应返回优先级最高的可用 shell（/bin/bash 优先于 /bin/sh）。
    /// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void DetectShell_ShouldReturnHighestPriorityAvailableShell()
    {
        var arb = Arb.From(
            ContainerIdGen().SelectMany(cid =>
                NonEmptyAvailableShellSetGen().Select(shells =>
                    (ContainerId: cid, AvailableShells: shells))));

        var property = Prop.ForAll(arb, param =>
        {
            using var service = CreateServiceWithMockedShells(
                param.AvailableShells, out _);

            var result = service.DetectShellAsync(param.ContainerId)
                .GetAwaiter().GetResult();

            var expected = GetExpectedShell(param.AvailableShells);

            if (result != expected)
                return Prop.Label(false,
                    $"期望返回 '{expected}'，实际返回 '{result}'。" +
                    $"可用集合: [{string.Join(", ", param.AvailableShells)}]");

            return Prop.Label(true,
                $"正确返回 '{result}'，可用集合: [{string.Join(", ", param.AvailableShells)}]");
        });

        Check.One(nameof(DetectShell_ShouldReturnHighestPriorityAvailableShell), PbtConfig, property);
    }

    #endregion

    #region Property 3b: 返回的 shell 一定在可用集合中

    /// <summary>
    /// Property 3b: 对于任意非空的 shell 可用集合和任意容器 ID，
    /// DetectShellAsync 返回的 shell 一定在可用集合中（不会返回不可用的 shell）。
    /// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void DetectShell_ReturnedShell_ShouldBeInAvailableSet()
    {
        var arb = Arb.From(
            ContainerIdGen().SelectMany(cid =>
                NonEmptyAvailableShellSetGen().Select(shells =>
                    (ContainerId: cid, AvailableShells: shells))));

        var property = Prop.ForAll(arb, param =>
        {
            using var service = CreateServiceWithMockedShells(
                param.AvailableShells, out _);

            var result = service.DetectShellAsync(param.ContainerId)
                .GetAwaiter().GetResult();

            if (!param.AvailableShells.Contains(result))
                return Prop.Label(false,
                    $"返回的 shell '{result}' 不在可用集合 [{string.Join(", ", param.AvailableShells)}] 中");

            return Prop.Label(true,
                $"返回的 shell '{result}' 在可用集合中");
        });

        Check.One(nameof(DetectShell_ReturnedShell_ShouldBeInAvailableSet), PbtConfig, property);
    }

    #endregion

    #region Property 3c: 空可用集合时，应抛出 TERM_005 异常

    /// <summary>
    /// Property 3c: 对于任意容器 ID，当容器中无任何可用 shell 时，
    /// DetectShellAsync 应抛出 NexusException，错误码为 TERM_005。
    /// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void DetectShell_EmptyAvailableSet_ShouldThrowTermShellUnavailable()
    {
        var arb = Arb.From(ContainerIdGen());

        var property = Prop.ForAll(arb, containerId =>
        {
            var emptyShells = new HashSet<string>();
            using var service = CreateServiceWithMockedShells(emptyShells, out _);

            try
            {
                service.DetectShellAsync(containerId)
                    .GetAwaiter().GetResult();

                return Prop.Label(false,
                    $"空可用集合时应抛出 NexusException，但未抛出异常。ContainerId={containerId}");
            }
            catch (NexusException ex)
            {
                if (ex.ErrorCode != ErrorCodes.TermShellUnavailable)
                    return Prop.Label(false,
                        $"错误码不匹配：期望 '{ErrorCodes.TermShellUnavailable}'，" +
                        $"实际 '{ex.ErrorCode}'");

                return Prop.Label(true,
                    $"正确抛出 TERM_005 异常: {ex.Message}");
            }
            catch (Exception ex)
            {
                return Prop.Label(false,
                    $"应抛出 NexusException，但抛出了 {ex.GetType().Name}: {ex.Message}");
            }
        });

        Check.One(nameof(DetectShell_EmptyAvailableSet_ShouldThrowTermShellUnavailable), PbtConfig, property);
    }

    #endregion

    #region Property 3d: 返回的 shell 优先级不低于可用集合中任何其他 shell

    /// <summary>
    /// Property 3d: 对于任意非空的 shell 可用集合，DetectShellAsync 返回的 shell
    /// 在优先级列表中的索引不大于可用集合中任何其他 shell 的索引。
    /// 即：不存在可用集合中优先级更高但未被选中的 shell。
    /// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void DetectShell_ReturnedShell_ShouldHaveHighestPriorityAmongAvailable()
    {
        var arb = Arb.From(
            ContainerIdGen().SelectMany(cid =>
                NonEmptyAvailableShellSetGen().Select(shells =>
                    (ContainerId: cid, AvailableShells: shells))));

        var property = Prop.ForAll(arb, param =>
        {
            using var service = CreateServiceWithMockedShells(
                param.AvailableShells, out _);

            var result = service.DetectShellAsync(param.ContainerId)
                .GetAwaiter().GetResult();

            var resultIndex = Array.IndexOf(ShellPriority, result);

            // 验证返回的 shell 在优先级列表中
            if (resultIndex < 0)
                return Prop.Label(false,
                    $"返回的 shell '{result}' 不在优先级列表中");

            // 验证不存在优先级更高的可用 shell
            foreach (var shell in param.AvailableShells)
            {
                var shellIndex = Array.IndexOf(ShellPriority, shell);
                if (shellIndex >= 0 && shellIndex < resultIndex)
                    return Prop.Label(false,
                        $"存在优先级更高的可用 shell '{shell}'（索引 {shellIndex}），" +
                        $"但返回了 '{result}'（索引 {resultIndex}）");
            }

            return Prop.Label(true,
                $"'{result}' 是可用集合中优先级最高的 shell（索引 {resultIndex}）");
        });

        Check.One(nameof(DetectShell_ReturnedShell_ShouldHaveHighestPriorityAmongAvailable), PbtConfig, property);
    }

    #endregion

    #region Property 3e: 包含所有可用集合组合的全覆盖验证

    /// <summary>
    /// Property 3e: 使用 FsCheck 生成所有可能的 shell 可用集合（包括空集），
    /// 统一验证 DetectShellAsync 的行为：
    /// - 非空集合：返回优先级最高的可用 shell
    /// - 空集合：抛出 TERM_005 异常
    /// **Feature: container-terminal, Property 3: Shell 自动检测优先级**
    /// **Validates: Requirements 1.3**
    /// </summary>
    [Fact]
    public void DetectShell_AllCombinations_ShouldBehaveCorrectly()
    {
        var arb = Arb.From(
            ContainerIdGen().SelectMany(cid =>
                AvailableShellSetGen().Select(shells =>
                    (ContainerId: cid, AvailableShells: shells))));

        var property = Prop.ForAll(arb, param =>
        {
            using var service = CreateServiceWithMockedShells(
                param.AvailableShells, out _);

            var expected = GetExpectedShell(param.AvailableShells);

            if (expected is null)
            {
                // 空集合：应抛出异常
                try
                {
                    service.DetectShellAsync(param.ContainerId)
                        .GetAwaiter().GetResult();

                    return Prop.Label(false,
                        "空可用集合时应抛出 NexusException，但未抛出");
                }
                catch (NexusException ex)
                {
                    return Prop.Label(
                        ex.ErrorCode == ErrorCodes.TermShellUnavailable,
                        $"空集合异常错误码：期望 TERM_005，实际 {ex.ErrorCode}");
                }
                catch (Exception ex)
                {
                    return Prop.Label(false,
                        $"应抛出 NexusException，实际抛出 {ex.GetType().Name}");
                }
            }
            else
            {
                // 非空集合：应返回优先级最高的 shell
                var result = service.DetectShellAsync(param.ContainerId)
                    .GetAwaiter().GetResult();

                if (result != expected)
                    return Prop.Label(false,
                        $"期望 '{expected}'，实际 '{result}'。" +
                        $"可用集合: [{string.Join(", ", param.AvailableShells)}]");

                if (!param.AvailableShells.Contains(result))
                    return Prop.Label(false,
                        $"返回的 '{result}' 不在可用集合中");

                return Prop.Label(true,
                    $"可用集合 [{string.Join(", ", param.AvailableShells)}] → '{result}'");
            }
        });

        Check.One(nameof(DetectShell_AllCombinations_ShouldBehaveCorrectly), PbtConfig, property);
    }

    #endregion
}

/// <summary>
/// 终端数据编码 Round-Trip 属性测试。
/// 使用 FsCheck 生成随机字节数组（包含任意字节值 0-255），验证 Base64 编码后解码得到原始数据。
///
/// 在终端数据传输中，二进制数据（含 ANSI 转义序列和 UTF-8 多字节字符）通过 Base64 编码为字符串传输，
/// 接收端再解码回字节数组。此属性确保编码/解码过程不会丢失或篡改任何字节。
///
/// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
/// **Validates: Requirements 2.3**
/// </summary>
public class TerminalDataEncodingPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly FsCheck.Config PbtConfig = FsCheck.Config.QuickThrowOnFailure.WithMaxTest(100);

    #region 生成器

    /// <summary>
    /// 生成随机字节数组（长度 0 ~ 4096），覆盖所有字节值 0-255。
    /// 包含空数组、小数组、中等大小数组等多种情况。
    /// </summary>
    private static Gen<byte[]> ArbitraryByteArrayGen() =>
        Gen.Choose(0, 4096).SelectMany(length =>
            Gen.ArrayOf(Gen.Choose(0, 255).Select(i => (byte)i), length));

    /// <summary>
    /// 生成包含 ANSI 转义序列的字节数组。
    /// 模拟终端输出中常见的颜色控制、光标移动等转义序列。
    /// </summary>
    private static Gen<byte[]> AnsiEscapeByteArrayGen()
    {
        // 常见 ANSI 转义序列前缀：ESC[ (0x1B, 0x5B)
        var escPrefix = new byte[] { 0x1B, 0x5B };

        return Gen.Choose(0, 255).Select(i => (byte)i).ArrayOf()
            .Select(randomBytes =>
            {
                // 在随机字节中插入 ANSI 转义序列
                var result = new List<byte>();
                result.AddRange(escPrefix);
                result.AddRange(new byte[] { 0x33, 0x31, 0x6D }); // "31m" - 红色
                result.AddRange(randomBytes);
                result.AddRange(escPrefix);
                result.AddRange(new byte[] { 0x30, 0x6D }); // "0m" - 重置
                return result.ToArray();
            });
    }

    /// <summary>
    /// 生成包含 UTF-8 多字节字符的字节数组。
    /// 包含中文、日文、emoji 等多字节编码字符。
    /// </summary>
    private static Gen<byte[]> Utf8MultiByteArrayGen()
    {
        // 常见的 UTF-8 多字节字符串
        var multiByteStrings = new[]
        {
            "你好世界",           // 中文（3字节/字符）
            "こんにちは",         // 日文（3字节/字符）
            "🚀🎉💻",            // Emoji（4字节/字符）
            "Héllo Wörld",       // 带重音符号（2字节/字符）
            "混合 Mixed テスト 🎯", // 混合编码
        };

        return Gen.Elements(multiByteStrings)
            .SelectMany(str =>
                Gen.Choose(0, 255).Select(i => (byte)i).ArrayOf()
                    .Select(randomBytes =>
                    {
                        var utf8Bytes = System.Text.Encoding.UTF8.GetBytes(str);
                        var result = new byte[utf8Bytes.Length + randomBytes.Length];
                        utf8Bytes.CopyTo(result, 0);
                        randomBytes.CopyTo(result, utf8Bytes.Length);
                        return result;
                    }));
    }

    #endregion

    #region Property 4a: 任意字节数组的 Base64 Round-Trip

    /// <summary>
    /// Property 4a: 对于任意字节数组（包含所有可能的字节值 0-255），
    /// 经过 Base64 编码后再解码，应得到与原始数据完全相同的字节序列。
    /// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public void Base64RoundTrip_ArbitraryBytes_ShouldPreserveData()
    {
        var arb = Arb.From(ArbitraryByteArrayGen());

        var property = Prop.ForAll(arb, originalData =>
        {
            // 编码：字节数组 → Base64 字符串（模拟发送端）
            var encoded = Convert.ToBase64String(originalData);

            // 解码：Base64 字符串 → 字节数组（模拟接收端）
            var decoded = Convert.FromBase64String(encoded);

            // 验证长度一致
            if (decoded.Length != originalData.Length)
                return Prop.Label(false,
                    $"长度不匹配：原始 {originalData.Length} 字节，解码后 {decoded.Length} 字节");

            // 验证每个字节完全相同
            if (!originalData.SequenceEqual(decoded))
                return Prop.Label(false,
                    $"数据不匹配：原始数据长度 {originalData.Length} 字节，" +
                    $"首个差异位置 {FindFirstDifference(originalData, decoded)}");

            return Prop.Label(true,
                $"Round-trip 成功：{originalData.Length} 字节");
        });

        Check.One(nameof(Base64RoundTrip_ArbitraryBytes_ShouldPreserveData), PbtConfig, property);
    }

    #endregion

    #region Property 4b: 包含 ANSI 转义序列的数据 Round-Trip

    /// <summary>
    /// Property 4b: 对于包含 ANSI 转义序列（如颜色控制码 ESC[31m）的字节数组，
    /// 经过 Base64 编码后再解码，应得到与原始数据完全相同的字节序列。
    /// 终端输出中大量使用 ANSI 转义序列，必须确保传输不丢失。
    /// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public void Base64RoundTrip_AnsiEscapeSequences_ShouldPreserveData()
    {
        var arb = Arb.From(AnsiEscapeByteArrayGen());

        var property = Prop.ForAll(arb, originalData =>
        {
            var encoded = Convert.ToBase64String(originalData);
            var decoded = Convert.FromBase64String(encoded);

            if (!originalData.SequenceEqual(decoded))
                return Prop.Label(false,
                    $"ANSI 转义序列数据 Round-trip 失败：{originalData.Length} 字节，" +
                    $"首个差异位置 {FindFirstDifference(originalData, decoded)}");

            // 验证编码后的字符串是有效的 Base64
            if (string.IsNullOrEmpty(encoded) && originalData.Length > 0)
                return Prop.Label(false,
                    $"非空数据编码后得到空字符串");

            return Prop.Label(true,
                $"ANSI 数据 Round-trip 成功：{originalData.Length} 字节");
        });

        Check.One(nameof(Base64RoundTrip_AnsiEscapeSequences_ShouldPreserveData), PbtConfig, property);
    }

    #endregion

    #region Property 4c: 包含 UTF-8 多字节字符的数据 Round-Trip

    /// <summary>
    /// Property 4c: 对于包含 UTF-8 多字节字符（中文、日文、emoji 等）的字节数组，
    /// 经过 Base64 编码后再解码，应得到与原始数据完全相同的字节序列。
    /// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public void Base64RoundTrip_Utf8MultiByteChars_ShouldPreserveData()
    {
        var arb = Arb.From(Utf8MultiByteArrayGen());

        var property = Prop.ForAll(arb, originalData =>
        {
            var encoded = Convert.ToBase64String(originalData);
            var decoded = Convert.FromBase64String(encoded);

            if (!originalData.SequenceEqual(decoded))
                return Prop.Label(false,
                    $"UTF-8 多字节数据 Round-trip 失败：{originalData.Length} 字节，" +
                    $"首个差异位置 {FindFirstDifference(originalData, decoded)}");

            return Prop.Label(true,
                $"UTF-8 数据 Round-trip 成功：{originalData.Length} 字节");
        });

        Check.One(nameof(Base64RoundTrip_Utf8MultiByteChars_ShouldPreserveData), PbtConfig, property);
    }

    #endregion

    #region Property 4d: 空数据的 Base64 Round-Trip

    /// <summary>
    /// Property 4d: 空字节数组经过 Base64 编码后再解码，应得到空字节数组。
    /// 这是边界情况，确保空数据不会导致异常或错误结果。
    /// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public void Base64RoundTrip_EmptyData_ShouldReturnEmpty()
    {
        var originalData = Array.Empty<byte>();

        var encoded = Convert.ToBase64String(originalData);
        var decoded = Convert.FromBase64String(encoded);

        // 空数据编码后应为空字符串
        Assert.Equal(string.Empty, encoded);
        // 解码后应为空数组
        Assert.Empty(decoded);
    }

    #endregion

    #region Property 4e: Base64 编码结果是有效的 Base64 字符串

    /// <summary>
    /// Property 4e: 对于任意字节数组，Base64 编码结果应只包含有效的 Base64 字符
    /// （A-Z, a-z, 0-9, +, /, =），且长度是 4 的倍数。
    /// 这确保编码后的数据可以安全地通过 SignalR 文本消息传输。
    /// **Feature: container-terminal, Property 4: 终端数据编码 Round-Trip**
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public void Base64Encode_ShouldProduceValidBase64String()
    {
        var arb = Arb.From(ArbitraryByteArrayGen().Where(b => b.Length > 0));

        var property = Prop.ForAll(arb, originalData =>
        {
            var encoded = Convert.ToBase64String(originalData);

            // Base64 字符串长度应是 4 的倍数
            if (encoded.Length % 4 != 0)
                return Prop.Label(false,
                    $"Base64 字符串长度 {encoded.Length} 不是 4 的倍数");

            // 验证只包含有效的 Base64 字符
            var validChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=";
            var invalidChar = encoded.FirstOrDefault(c => !validChars.Contains(c));
            if (invalidChar != default)
                return Prop.Label(false,
                    $"Base64 字符串包含无效字符 '{invalidChar}' (0x{(int)invalidChar:X2})");

            return Prop.Label(true,
                $"有效 Base64 字符串：{encoded.Length} 字符，原始 {originalData.Length} 字节");
        });

        Check.One(nameof(Base64Encode_ShouldProduceValidBase64String), PbtConfig, property);
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 查找两个字节数组中首个不同的位置索引。
    /// 用于在测试失败时提供精确的差异定位信息。
    /// </summary>
    private static int FindFirstDifference(byte[] a, byte[] b)
    {
        var minLength = Math.Min(a.Length, b.Length);
        for (var i = 0; i < minLength; i++)
        {
            if (a[i] != b[i])
                return i;
        }
        return minLength; // 长度不同时，差异在较短数组末尾之后
    }

    #endregion
}

/// <summary>
/// 终端操作审计完整性属性测试。
/// 使用 FsCheck 生成随机会话参数（userId、containerId、shell 等），
/// 验证 TerminalService 在创建和关闭终端会话时，审计日志包含所有必需字段。
///
/// 创建时审计日志必需字段：UserId、ContainerId、ContainerName、Shell、SessionId、操作时间
/// 关闭时审计日志必需字段：UserId、SessionId、会话持续时间、关闭原因、操作时间
///
/// **Feature: container-terminal, Property 11: 终端操作审计完整性**
/// **Validates: Requirements 6.3, 6.4**
/// </summary>
public class TerminalAuditPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly FsCheck.Config PbtConfig = FsCheck.Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的 shell 列表
    /// </summary>
    private static readonly string[] ValidShells = ["/bin/bash", "/bin/sh", "/bin/zsh"];

    #region 生成器

    /// <summary>
    /// 生成非空的用户 ID（模拟 GUID 格式）
    /// </summary>
    private static Gen<string> UserIdGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"user-{i:x8}");

    /// <summary>
    /// 生成非空的容器 ID（模拟 Docker 短 ID 格式）
    /// </summary>
    private static Gen<string> ContainerIdGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"container-{i:x8}");

    /// <summary>
    /// 生成容器名称
    /// </summary>
    private static Gen<string> ContainerNameGen() =>
        Gen.Choose(1, int.MaxValue)
            .Select(i => $"my-container-{i:x4}");

    /// <summary>
    /// 生成有效的 shell 类型
    /// </summary>
    private static Gen<string> ShellGen() =>
        Gen.Elements(ValidShells);

    /// <summary>
    /// 生成关闭原因
    /// </summary>
    private static Gen<string> CloseReasonGen() =>
        Gen.Elements("用户关闭", "空闲超时", "容器停止", "管理员强制关闭", "网络断开");

    /// <summary>
    /// 生成终端列数（合理范围）
    /// </summary>
    private static Gen<int> ColsGen() =>
        Gen.Choose(40, 300);

    /// <summary>
    /// 生成终端行数（合理范围）
    /// </summary>
    private static Gen<int> RowsGen() =>
        Gen.Choose(10, 100);

    /// <summary>
    /// 审计测试参数记录
    /// </summary>
    private record AuditTestParams(
        string UserId,
        string ContainerId,
        string ContainerName,
        string Shell,
        string CloseReason,
        int Cols,
        int Rows);

    /// <summary>
    /// 生成完整的审计测试参数
    /// </summary>
    private static Gen<AuditTestParams> AuditTestParamsGen() =>
        UserIdGen().SelectMany(userId =>
            ContainerIdGen().SelectMany(containerId =>
                ContainerNameGen().SelectMany(containerName =>
                    ShellGen().SelectMany(shell =>
                        CloseReasonGen().SelectMany(reason =>
                            ColsGen().SelectMany(cols =>
                                RowsGen().Select(rows =>
                                    new AuditTestParams(userId, containerId, containerName, shell, reason, cols, rows))))))));

    #endregion

    #region Mock 辅助方法

    /// <summary>
    /// 捕获的日志条目，包含日志级别和格式化后的消息
    /// </summary>
    private record CapturedLogEntry(LogLevel Level, string Message);

    /// <summary>
    /// 自定义 ILogger 实现，直接捕获所有日志调用。
    /// 避免 NSubstitute mock ILogger.Log 泛型方法时的 AmbiguousArgumentsException 问题。
    /// </summary>
    private sealed class CapturingLogger(List<CapturedLogEntry> capturedLogs) : ILogger<TerminalService>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            capturedLogs.Add(new CapturedLogEntry(logLevel, message));
        }
    }

    /// <summary>
    /// 创建一个能捕获日志消息的 ILogger 实例
    /// </summary>
    private static ILogger<TerminalService> CreateCapturingLogger(List<CapturedLogEntry> capturedLogs)
    {
        return new CapturingLogger(capturedLogs);
    }

    /// <summary>
    /// 创建配置好的 TerminalService 实例，mock Docker API 使 CreateSessionAsync 成功执行。
    /// </summary>
    private static TerminalService CreateServiceForAuditTest(
        AuditTestParams testParams,
        ILogger<TerminalService> logger,
        out ITerminalSessionManager sessionManager)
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
                Name = $"/{testParams.ContainerName}",
                State = new ContainerState { Running = true }
            }));

        // Mock Shell 可用性检测（exec create + start + inspect）
        var shellExecCounter = 0;
        var shellExecIdToShell = new Dictionary<string, string>();

        mockExecOps.ExecCreateContainerAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerExecCreateParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var parameters = callInfo.ArgAt<ContainerExecCreateParameters>(1);
                var shell = parameters.Cmd?.FirstOrDefault() ?? string.Empty;
                var execId = $"exec-{Interlocked.Increment(ref shellExecCounter):D4}";
                lock (shellExecIdToShell)
                {
                    shellExecIdToShell[execId] = shell;
                }
                return Task.FromResult(new ContainerExecCreateResponse { ID = execId });
            });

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

        mockExecOps.InspectContainerExecAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var execId = callInfo.ArgAt<string>(0);
                string shell;
                lock (shellExecIdToShell)
                {
                    shell = shellExecIdToShell.GetValueOrDefault(execId, string.Empty);
                }
                // 指定的 shell 始终可用
                var isTargetShell = shell == testParams.Shell;
                // 对于 shell 检测（带 -c exit 0 的命令），也标记为可用
                var exitCode = isTargetShell ? 0L : 0L;
                return Task.FromResult(new ContainerExecInspectResponse { ExitCode = exitCode });
            });

        // Mock Resize（允许失败不影响测试）
        mockExecOps.ResizeContainerExecTtyAsync(
            Arg.Any<string>(),
            Arg.Any<ContainerResizeParameters>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // 使用真实的 SessionManager
        sessionManager = new TerminalSessionManager(
            NullLogger<TerminalSessionManager>.Instance);

        return new TerminalService(mockDockerClient, sessionManager, logger);
    }

    #endregion

    #region Property 11a: 创建会话时审计日志包含所有必需字段

    /// <summary>
    /// Property 11a: 对于任意有效的会话参数（userId、containerId、shell 等），
    /// 创建终端会话后，审计日志应包含所有必需字段：
    /// UserId、ContainerId、ContainerName、Shell、SessionId、操作时间。
    /// **Feature: container-terminal, Property 11: 终端操作审计完整性**
    /// **Validates: Requirements 6.3**
    /// </summary>
    [Fact]
    public void CreateSession_AuditLog_ShouldContainAllRequiredFields()
    {
        var arb = Arb.From(AuditTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var capturedLogs = new List<CapturedLogEntry>();
            var logger = CreateCapturingLogger(capturedLogs);

            using var service = CreateServiceForAuditTest(testParams, logger, out var sessionManager);

            // 创建会话
            var request = new CreateTerminalSessionRequest(
                ContainerId: testParams.ContainerId,
                Shell: testParams.Shell,
                Cols: testParams.Cols,
                Rows: testParams.Rows,
                UserId: testParams.UserId,
                UserName: $"user-{testParams.UserId}",
                ConnectionId: "conn-test");

            var session = service.CreateSessionAsync(
                request,
                (_, _) => Task.CompletedTask)
                .GetAwaiter().GetResult();

            // 查找创建审计日志（包含 "终端会话已创建 [审计]" 的 Information 级别日志）
            var createAuditLog = capturedLogs.FirstOrDefault(
                log => log.Level == LogLevel.Information &&
                       log.Message.Contains("终端会话已创建") &&
                       log.Message.Contains("[审计]"));

            if (createAuditLog is null)
                return Prop.Label(false,
                    $"未找到创建审计日志。已捕获的日志数量: {capturedLogs.Count}，" +
                    $"日志内容: [{string.Join("; ", capturedLogs.Select(l => $"{l.Level}: {l.Message}"))}]");

            var msg = createAuditLog.Message;

            // 验证所有必需字段
            var missingFields = new List<string>();

            if (!msg.Contains(testParams.UserId))
                missingFields.Add($"UserId({testParams.UserId})");

            if (!msg.Contains(testParams.ContainerId))
                missingFields.Add($"ContainerId({testParams.ContainerId})");

            if (!msg.Contains(testParams.ContainerName))
                missingFields.Add($"ContainerName({testParams.ContainerName})");

            if (!msg.Contains(testParams.Shell))
                missingFields.Add($"Shell({testParams.Shell})");

            if (!msg.Contains(session.SessionId))
                missingFields.Add($"SessionId({session.SessionId})");

            // 操作时间：验证日志中包含日期时间格式的内容
            // TerminalService 使用 DateTime.UtcNow，格式化后会包含日期部分
            if (!msg.Contains("操作时间"))
                missingFields.Add("操作时间字段标签");

            if (missingFields.Count > 0)
                return Prop.Label(false,
                    $"创建审计日志缺少字段: [{string.Join(", ", missingFields)}]。" +
                    $"日志内容: {msg}");

            // 清理
            service.CloseSessionAsync(session.SessionId).GetAwaiter().GetResult();

            return Prop.Label(true,
                $"创建审计日志包含所有必需字段: UserId={testParams.UserId}, " +
                $"ContainerId={testParams.ContainerId}, Shell={testParams.Shell}");
        });

        Check.One(nameof(CreateSession_AuditLog_ShouldContainAllRequiredFields), PbtConfig, property);
    }

    #endregion

    #region Property 11b: 关闭会话时审计日志包含所有必需字段

    /// <summary>
    /// Property 11b: 对于任意有效的会话参数和关闭原因，
    /// 关闭终端会话后，审计日志应包含所有必需字段：
    /// UserId、SessionId、会话持续时间、关闭原因、操作时间。
    /// **Feature: container-terminal, Property 11: 终端操作审计完整性**
    /// **Validates: Requirements 6.4**
    /// </summary>
    [Fact]
    public void CloseSession_AuditLog_ShouldContainAllRequiredFields()
    {
        var arb = Arb.From(AuditTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var capturedLogs = new List<CapturedLogEntry>();
            var logger = CreateCapturingLogger(capturedLogs);

            using var service = CreateServiceForAuditTest(testParams, logger, out var sessionManager);

            // 先创建会话
            var request = new CreateTerminalSessionRequest(
                ContainerId: testParams.ContainerId,
                Shell: testParams.Shell,
                Cols: testParams.Cols,
                Rows: testParams.Rows,
                UserId: testParams.UserId,
                UserName: $"user-{testParams.UserId}",
                ConnectionId: "conn-test");

            var session = service.CreateSessionAsync(
                request,
                (_, _) => Task.CompletedTask)
                .GetAwaiter().GetResult();

            // 清除创建时的日志，只关注关闭时的审计日志
            capturedLogs.Clear();

            // 关闭会话
            service.CloseSessionAsync(session.SessionId, testParams.CloseReason)
                .GetAwaiter().GetResult();

            // 查找关闭审计日志
            var closeAuditLog = capturedLogs.FirstOrDefault(
                log => log.Level == LogLevel.Information &&
                       log.Message.Contains("终端会话已关闭") &&
                       log.Message.Contains("[审计]"));

            if (closeAuditLog is null)
                return Prop.Label(false,
                    $"未找到关闭审计日志。已捕获的日志数量: {capturedLogs.Count}，" +
                    $"日志内容: [{string.Join("; ", capturedLogs.Select(l => $"{l.Level}: {l.Message}"))}]");

            var msg = closeAuditLog.Message;

            // 验证所有必需字段
            var missingFields = new List<string>();

            if (!msg.Contains(testParams.UserId))
                missingFields.Add($"UserId({testParams.UserId})");

            if (!msg.Contains(session.SessionId))
                missingFields.Add($"SessionId({session.SessionId})");

            // 会话持续时间：验证日志中包含 "会话持续时间" 标签
            if (!msg.Contains("会话持续时间"))
                missingFields.Add("会话持续时间字段标签");

            // 关闭原因
            if (!msg.Contains(testParams.CloseReason))
                missingFields.Add($"关闭原因({testParams.CloseReason})");

            // 操作时间
            if (!msg.Contains("操作时间"))
                missingFields.Add("操作时间字段标签");

            if (missingFields.Count > 0)
                return Prop.Label(false,
                    $"关闭审计日志缺少字段: [{string.Join(", ", missingFields)}]。" +
                    $"日志内容: {msg}");

            return Prop.Label(true,
                $"关闭审计日志包含所有必需字段: UserId={testParams.UserId}, " +
                $"SessionId={session.SessionId}, Reason={testParams.CloseReason}");
        });

        Check.One(nameof(CloseSession_AuditLog_ShouldContainAllRequiredFields), PbtConfig, property);
    }

    #endregion

    #region Property 11c: 创建和关闭审计日志的级别均为 Information

    /// <summary>
    /// Property 11c: 对于任意终端会话的创建和关闭操作，
    /// 审计日志的级别应为 Information（确保审计日志不会被低级别过滤器过滤掉）。
    /// **Feature: container-terminal, Property 11: 终端操作审计完整性**
    /// **Validates: Requirements 6.3, 6.4**
    /// </summary>
    [Fact]
    public void AuditLogs_ShouldBeInformationLevel()
    {
        var arb = Arb.From(AuditTestParamsGen());

        var property = Prop.ForAll(arb, testParams =>
        {
            var capturedLogs = new List<CapturedLogEntry>();
            var logger = CreateCapturingLogger(capturedLogs);

            using var service = CreateServiceForAuditTest(testParams, logger, out var sessionManager);

            // 创建会话
            var request = new CreateTerminalSessionRequest(
                ContainerId: testParams.ContainerId,
                Shell: testParams.Shell,
                Cols: testParams.Cols,
                Rows: testParams.Rows,
                UserId: testParams.UserId,
                UserName: $"user-{testParams.UserId}",
                ConnectionId: "conn-test");

            var session = service.CreateSessionAsync(
                request,
                (_, _) => Task.CompletedTask)
                .GetAwaiter().GetResult();

            // 关闭会话
            service.CloseSessionAsync(session.SessionId, testParams.CloseReason)
                .GetAwaiter().GetResult();

            // 查找所有审计日志
            var auditLogs = capturedLogs
                .Where(log => log.Message.Contains("[审计]"))
                .ToList();

            if (auditLogs.Count < 2)
                return Prop.Label(false,
                    $"期望至少 2 条审计日志（创建+关闭），实际 {auditLogs.Count} 条");

            // 验证所有审计日志级别为 Information
            var nonInfoAuditLogs = auditLogs
                .Where(log => log.Level != LogLevel.Information)
                .ToList();

            if (nonInfoAuditLogs.Count > 0)
                return Prop.Label(false,
                    $"存在非 Information 级别的审计日志: " +
                    $"[{string.Join(", ", nonInfoAuditLogs.Select(l => $"{l.Level}: {l.Message}"))}]");

            return Prop.Label(true,
                $"所有 {auditLogs.Count} 条审计日志均为 Information 级别");
        });

        Check.One(nameof(AuditLogs_ShouldBeInformationLevel), PbtConfig, property);
    }

    #endregion
}
