using System.Text.RegularExpressions;

namespace Nexus.Tests.Unit.Architecture;

/// <summary>
/// 源码约定测试：把原先只写在 steering/开发规范里的禁令钉成可执行断言。
/// 规则依据见 docs/10-开发规范.md 与 AGENTS.md；新增例外必须先改这里并说明原因。
/// </summary>
public partial class SourceConventionTests
{
    private static readonly string RepoRoot = RepoPaths.Root;
    private static readonly string BackendSrcRoot = RepoPaths.BackendSrc;

    private static IEnumerable<(string File, string Text)> BackendSources()
    {
        var bin = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        var obj = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";

        return Directory
            .EnumerateFiles(BackendSrcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(bin, StringComparison.Ordinal) && !p.Contains(obj, StringComparison.Ordinal))
            .Select(p => (File: Path.GetRelativePath(RepoRoot, p), Text: System.IO.File.ReadAllText(p)));
    }

    private static IEnumerable<(string File, int Line, string Code)> CodeLines()
    {
        foreach (var (file, text) in BackendSources())
        {
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var code = lines[i].Trim();
                if (code.StartsWith("//", StringComparison.Ordinal) ||
                    code.StartsWith("*", StringComparison.Ordinal) ||
                    code.StartsWith("/*", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return (file, i + 1, lines[i]);
            }
        }
    }

    [Fact]
    public void 后端源码不得使用async_void()
    {
        var offenders = CodeLines()
            .Where(l => AsyncVoidRegex().IsMatch(l.Code))
            .Select(l => $"{l.File}:{l.Line} {l.Code.Trim()}")
            .ToList();

        offenders.Should().BeEmpty("async void 的异常无法被调用方观察，改用 async Task");
    }

    [Fact]
    public void 后端源码不得同步阻塞等待Task()
    {
        var offenders = CodeLines()
            .Where(l => BlockingResultRegex().IsMatch(l.Code) || BlockingWaitRegex().IsMatch(l.Code))
            .Select(l => $"{l.File}:{l.Line} {l.Code.Trim()}")
            .ToList();

        offenders.Should().BeEmpty(".Result/.Wait() 会阻塞线程并可能死锁，统一用 await");
    }

    [Fact]
    public void 后端日志必须使用结构化参数()
    {
        var offenders = CodeLines()
            .Where(l => InterpolatedLogRegex().IsMatch(l.Code))
            .Select(l => $"{l.File}:{l.Line} {l.Code.Trim()}")
            .ToList();

        offenders.Should().BeEmpty("日志消息模板必须用 {Placeholder}，禁止字符串插值");
    }

    [Fact]
    public void 进程启动参数必须通过ArgumentList传递()
    {
        var offenders = CodeLines()
            .Where(l => ProcessArgumentsRegex().IsMatch(l.Code))
            .Select(l => $"{l.File}:{l.Line} {l.Code.Trim()}")
            .ToList();

        offenders.Should().BeEmpty("ProcessStartInfo.Arguments 会被运行时按空格重新切分，必须用 ArgumentList");
    }

    [Fact]
    public void MapGroup路由必须使用_api_v1_前缀()
    {
        var allowedNonVersioned = new HashSet<string>(StringComparer.Ordinal)
        {
            "/api/test/errors" // 仅 Development 注册的异常处理测试端点
        };

        var offenders = new List<string>();
        foreach (var (file, text) in BackendSources())
        {
            foreach (Match match in MapGroupRegex().Matches(text))
            {
                var route = match.Groups[1].Value;
                if (!route.StartsWith("/api/v1", StringComparison.Ordinal) && !allowedNonVersioned.Contains(route))
                {
                    offenders.Add($"{file}: MapGroup(\"{route}\")");
                }
            }
        }

        offenders.Should().BeEmpty("业务路由统一挂 /api/v1，避免客户端版本策略分裂");
    }

    [GeneratedRegex(@"\basync\s+void\s+\w+\s*\(")]
    private static partial Regex AsyncVoidRegex();

    [GeneratedRegex(@"\)\s*\.Result\b")]
    private static partial Regex BlockingResultRegex();

    [GeneratedRegex(@"\.Wait\(\)")]
    private static partial Regex BlockingWaitRegex();

    [GeneratedRegex(@"Log(?:Trace|Debug|Information|Warning|Error|Critical)\s*\(\s*\$""")]
    private static partial Regex InterpolatedLogRegex();

    [GeneratedRegex(@"\bArguments\s*=")]
    private static partial Regex ProcessArgumentsRegex();

    [GeneratedRegex(@"MapGroup\s*\(\s*""([^""]+)""")]
    private static partial Regex MapGroupRegex();
}
