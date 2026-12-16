using System.Text.RegularExpressions;
using Nexus.Core.Exceptions;

namespace Nexus.Core.Helpers;

/// <summary>
/// 密码强度校验与 BCrypt 哈希（认证与用户服务共用）。
/// </summary>
internal static class PasswordHelper
{
    // 密码强度正则：至少8字符，包含大小写字母和数字
    private static readonly Regex PasswordRegex = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        RegexOptions.Compiled);

    public static void ValidateStrength(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || !PasswordRegex.IsMatch(password))
        {
            throw new WeakPasswordException();
        }
    }

    public static string Hash(string password) =>
        BCryptNet.BCrypt.HashPassword(password, 12);

    public static bool Verify(string password, string passwordHash) =>
        BCryptNet.BCrypt.Verify(password, passwordHash);
}
