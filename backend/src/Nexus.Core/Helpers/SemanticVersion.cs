namespace Nexus.Core.Helpers;

/// <summary>
/// SemVer 2.0.0 版本号解析与比较。
/// <para>
/// 支持可选的 <c>v</c>/<c>V</c> 前缀（GitHub tag 常见形态）并忽略构建元数据（<c>+build</c>）；
/// 预发布标识按 SemVer 规则比较（数字标识按数值、数字小于字母、相同前缀时标识少者更小）。
/// </para>
/// </summary>
public readonly record struct SemanticVersion(int Major, int Minor, int Patch, string? Prerelease)
    : IComparable<SemanticVersion>
{
    public static bool TryParse(string? input, out SemanticVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var text = input.Trim();
        if (text.Length > 1 && (text[0] == 'v' || text[0] == 'V'))
        {
            text = text[1..];
        }

        // 构建元数据不参与优先级比较，直接丢弃
        var plusIndex = text.IndexOf('+');
        if (plusIndex >= 0)
        {
            text = text[..plusIndex];
        }

        string? prerelease = null;
        var dashIndex = text.IndexOf('-');
        if (dashIndex >= 0)
        {
            prerelease = text[(dashIndex + 1)..];
            text = text[..dashIndex];
            if (!IsValidPrerelease(prerelease))
            {
                return false;
            }
        }

        var parts = text.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        if (!TryParseCorePart(parts[0], out var major)
            || !TryParseCorePart(parts[1], out var minor)
            || !TryParseCorePart(parts[2], out var patch))
        {
            return false;
        }

        version = new SemanticVersion(major, minor, patch, prerelease);
        return true;
    }

    public int CompareTo(SemanticVersion other)
    {
        var result = Major.CompareTo(other.Major);
        if (result != 0) return result;
        result = Minor.CompareTo(other.Minor);
        if (result != 0) return result;
        result = Patch.CompareTo(other.Patch);
        if (result != 0) return result;

        if (Prerelease is null && other.Prerelease is null) return 0;
        if (Prerelease is null) return 1; // 正式版高于预发布
        if (other.Prerelease is null) return -1;

        var left = Prerelease.Split('.');
        var right = other.Prerelease.Split('.');
        var shared = Math.Min(left.Length, right.Length);
        for (var i = 0; i < shared; i++)
        {
            var leftNumeric = IsNumericIdentifier(left[i]);
            var rightNumeric = IsNumericIdentifier(right[i]);
            if (leftNumeric && rightNumeric)
            {
                result = CompareNumeric(left[i], right[i]);
                if (result != 0) return result;
            }
            else if (leftNumeric)
            {
                return -1; // 数字标识优先级低于字母数字标识
            }
            else if (rightNumeric)
            {
                return 1;
            }
            else
            {
                result = string.CompareOrdinal(left[i], right[i]);
                if (result != 0) return result;
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    public override string ToString()
        => Prerelease is null ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{Prerelease}";

    private static bool TryParseCorePart(string part, out int value)
    {
        value = 0;
        if (part.Length == 0 || !IsNumericIdentifier(part))
        {
            return false;
        }
        if (part.Length > 1 && part[0] == '0')
        {
            return false; // SemVer 不允许前导零
        }
        return int.TryParse(part, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static bool IsValidPrerelease(string prerelease)
    {
        if (prerelease.Length == 0) return false;
        foreach (var identifier in prerelease.Split('.'))
        {
            if (identifier.Length == 0) return false;
            foreach (var c in identifier)
            {
                if (!char.IsAsciiLetterOrDigit(c) && c != '-') return false;
            }
            if (IsNumericIdentifier(identifier) && identifier.Length > 1 && identifier[0] == '0')
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsNumericIdentifier(string identifier)
    {
        if (identifier.Length == 0) return false;
        foreach (var c in identifier)
        {
            if (!char.IsAsciiDigit(c)) return false;
        }
        return true;
    }

    private static int CompareNumeric(string left, string right)
    {
        // 数字标识可能超过 long 范围，按去前导零后的长度与字典序比较
        var leftTrimmed = left.TrimStart('0');
        var rightTrimmed = right.TrimStart('0');
        if (leftTrimmed.Length == 0) leftTrimmed = "0";
        if (rightTrimmed.Length == 0) rightTrimmed = "0";
        var lengthResult = leftTrimmed.Length.CompareTo(rightTrimmed.Length);
        return lengthResult != 0 ? lengthResult : string.CompareOrdinal(leftTrimmed, rightTrimmed);
    }
}
