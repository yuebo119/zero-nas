using System.Reflection;
using System.Text.RegularExpressions;
using Nexus.Shared.Constants;

namespace Nexus.Tests.Unit.Architecture;

/// <summary>
/// 错误码注册表契约：
/// 1) ErrorCodes 是唯一注册表，值唯一且为 SCREAMING_SNAKE；
/// 2) 端点里新出现的裸错误码字符串必须登记，存量基线只减不增。
/// 原先这条规则只写在 docs/08 与 steering 里，文档与代码已经漂移过大。
/// </summary>
public partial class ErrorCodeRegistryTests
{
    private static readonly string BaselinePath =
        Path.Combine(RepoPaths.Root, "backend", "tests", "Nexus.Tests.Unit", "Architecture", "LegacyErrorCodes.txt");

    [Fact]
    public void ErrorCodes_值唯一且格式统一()
    {
        var values = RegisteredCodes();

        values.Should().OnlyHaveUniqueItems("错误码是前后端契约，不能重复");
        values.Should().OnlyContain(v => ErrorCodeFormatRegex().IsMatch(v),
            "错误码格式为 SCREAMING_SNAKE（TERM_001 这类带序号的也允许）");
        values.Should().NotBeEmpty();
    }

    [Fact]
    public void 新增裸错误码必须注册到ErrorCodes()
    {
        var registered = RegisteredCodes().ToHashSet(StringComparer.Ordinal);
        var baseline = ReadBaseline();
        var unregistered = UsedLiterals()
            .Where(code => !registered.Contains(code))
            .ToHashSet(StringComparer.Ordinal);

        var added = unregistered.Except(baseline).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var removed = baseline.Except(unregistered).OrderBy(x => x, StringComparer.Ordinal).ToList();

        added.Should().BeEmpty(
            "新增错误码必须写成 ErrorCodes 常量；若确认是过渡代码，先加常量或更新基线并说明：" +
            string.Join(", ", added));

        removed.Should().BeEmpty(
            "这些裸错误码已从源码消失，请同步删除 LegacyErrorCodes.txt 中的行（基线只减不增）：" +
            string.Join(", ", removed));
    }

    private static HashSet<string> RegisteredCodes()
    {
        return typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> ReadBaseline()
    {
        return File.ReadAllLines(BaselinePath)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> UsedLiterals()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var bin = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        var obj = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";

        foreach (var file in Directory.EnumerateFiles(RepoPaths.BackendSrc, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(bin, StringComparison.Ordinal) || file.Contains(obj, StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            foreach (Match m in FailLiteralRegex().Matches(text))
            {
                result.Add(m.Groups[1].Value);
            }

            foreach (Match m in ObjectCodeLiteralRegex().Matches(text))
            {
                result.Add(m.Groups[1].Value);
            }
        }

        return result;
    }

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*$")]
    private static partial Regex ErrorCodeFormatRegex();

    [GeneratedRegex(@"\.Fail\(\s*""([A-Z0-9_]+)""")]
    private static partial Regex FailLiteralRegex();

    [GeneratedRegex(@"\bCode\s*=\s*""([A-Z0-9_]+)""")]
    private static partial Regex ObjectCodeLiteralRegex();
}
