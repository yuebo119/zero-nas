namespace Nexus.Shared.Extensions;

/// <summary>
/// 字符串扩展方法
/// </summary>
public static class StringExtensions
{
    /// <summary>
    /// 判断字符串是否为空或仅包含空白字符
    /// </summary>
    public static bool IsNullOrWhiteSpace(this string? value)
        => string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// 判断字符串是否不为空且不仅包含空白字符
    /// </summary>
    public static bool IsNotNullOrWhiteSpace(this string? value)
        => !string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// 截断字符串到指定长度
    /// </summary>
    public static string Truncate(this string value, int maxLength, string suffix = "...")
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;

        return value[..(maxLength - suffix.Length)] + suffix;
    }

    /// <summary>
    /// 将字符串转换为安全的文件名
    /// </summary>
    public static string ToSafeFileName(this string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        return string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
    }
}
