namespace Nexus.Shared.Helpers;

/// <summary>
/// GUID 辅助工具类
/// </summary>
public static class GuidHelper
{
    /// <summary>
    /// 生成新的 GUID 字符串（无连字符）
    /// </summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// 生成新的 GUID 字符串（标准格式）
    /// </summary>
    public static string NewGuid() => Guid.NewGuid().ToString();

    /// <summary>
    /// 验证字符串是否为有效的 GUID
    /// </summary>
    public static bool IsValidGuid(string? value)
        => !string.IsNullOrWhiteSpace(value) && Guid.TryParse(value, out _);
}
