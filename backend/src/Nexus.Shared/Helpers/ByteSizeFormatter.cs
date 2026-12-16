namespace Nexus.Shared.Helpers;

/// <summary>
/// 字节数格式化工具：统一输出 "1.5 GB" 这类可读大小。
/// </summary>
public static class ByteSizeFormatter
{
    private static readonly string[] Sizes = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>格式化字节数（有符号）。</summary>
    public static string FormatBytes(long bytes) => Format(bytes);

    /// <summary>格式化字节数（无符号，用于 Docker 统计字段）。</summary>
    public static string FormatBytes(ulong bytes) => Format(bytes);

    private static string Format(double bytes)
    {
        var order = 0;
        while (bytes >= 1024 && order < Sizes.Length - 1)
        {
            order++;
            bytes /= 1024;
        }
        return $"{bytes:0.##} {Sizes[order]}";
    }
}
