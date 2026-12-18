using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Nexus.API.Security;

/// <summary>
/// 生产/单机部署零配置启动的 JWT 签名密钥引导：
/// 未显式配置 <c>Jwt:Secret</c> 时在数据目录生成并持久化随机密钥（<c>jwt-secret.key</c>），
/// 避免因缺少环境变量导致服务无法启动、前端页面全部不可用；
/// 显式配置（外部 appsettings / 环境变量 / 命令行）始终优先。
/// </summary>
internal static class JwtSecretBootstrapper
{
    public const string FileName = "jwt-secret.key";
    public const int MinSecretLength = 32;

    /// <summary>
    /// 确保当前配置有可用的 Jwt:Secret（缺失时生成随机密钥并持久化，重启复用）。
    /// </summary>
    /// <returns>是否由本方法注入了密钥。</returns>
    public static bool Ensure(
        ConfigurationManager configuration,
        string dataDirectory,
        out string? secretPath,
        out bool persisted)
    {
        secretPath = null;
        persisted = false;

        if (!string.IsNullOrWhiteSpace(configuration["Jwt:Secret"]))
        {
            return false;
        }

        var directory = Path.GetFullPath(dataDirectory);
        var path = Path.Combine(directory, FileName);
        string secret;

        try
        {
            if (File.Exists(path))
            {
                var existing = File.ReadAllText(path).Trim();
                if (existing.Length >= MinSecretLength)
                {
                    configuration["Jwt:Secret"] = existing;
                    secretPath = path;
                    persisted = true;
                    return true;
                }
            }

            secret = Generate();
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(path, secret, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                TryRestrictPermissions(path);
                secretPath = path;
            }
            catch (IOException) when (File.Exists(path))
            {
                // 并发首次启动：另一实例已写入，则复用其密钥
                var concurrent = File.ReadAllText(path).Trim();
                if (concurrent.Length < MinSecretLength)
                {
                    throw;
                }
                secret = concurrent;
                secretPath = path;
            }

            persisted = true;
            configuration["Jwt:Secret"] = secret;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 数据目录不可写时退化为进程内临时密钥：服务仍可启动，重启后登录会话失效
            configuration["Jwt:Secret"] = Generate();
            return true;
        }
    }

    private static string Generate()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    private static void TryRestrictPermissions(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (Exception)
        {
            // 受限文件系统忽略权限收紧，密钥内容仍随机生成
        }
    }
}
