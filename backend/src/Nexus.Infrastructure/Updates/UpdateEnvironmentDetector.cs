using System.Runtime.InteropServices;
using Nexus.Core.DTOs;

namespace Nexus.Infrastructure.Updates;

/// <summary>
/// 运行环境探测：容器/原生部署模式、操作系统、架构与升级目录。
/// 可通过环境变量 <c>NEXUS_DEPLOYMENT_MODE</c>（docker/native）显式覆盖自动探测结果。
/// </summary>
internal static class UpdateEnvironmentDetector
{
    public static UpdateEnvironmentDto Detect(
        string dataDirectory,
        string? configuredUpdateDirectory,
        string? deploymentModeOverride = null,
        string? operatingSystemOverride = null,
        string? architectureOverride = null)
    {
        var updateDirectory = ResolveUpdateDirectory(dataDirectory, configuredUpdateDirectory);
        return new UpdateEnvironmentDto(
            deploymentModeOverride ?? DetectDeploymentMode(),
            operatingSystemOverride ?? DetectOperatingSystem(),
            architectureOverride ?? RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(),
            Path.GetFullPath(dataDirectory),
            Path.GetFullPath(updateDirectory));
    }

    private static string ResolveUpdateDirectory(string dataDirectory, string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return Path.Combine(dataDirectory, "updates");
        }

        var trimmed = configured.Trim();
        return Path.IsPathRooted(trimmed) ? trimmed : Path.Combine(dataDirectory, trimmed);
    }

    internal static string DetectDeploymentMode()
    {
        var configured = Environment.GetEnvironmentVariable("NEXUS_DEPLOYMENT_MODE")?.Trim().ToLowerInvariant();
        if (configured is "docker" or "native")
        {
            return configured;
        }

        if (string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true",
                StringComparison.OrdinalIgnoreCase))
        {
            return "docker";
        }

        try
        {
            if (OperatingSystem.IsLinux() && File.Exists("/.dockerenv"))
            {
                return "docker";
            }
        }
        catch (Exception)
        {
            // 探测失败按原生部署处理
        }

        return "native";
    }

    internal static string DetectOperatingSystem()
    {
        if (OperatingSystem.IsWindows()) return "windows";
        if (OperatingSystem.IsLinux()) return "linux";
        if (OperatingSystem.IsMacOS()) return "macos";
        return "unknown";
    }
}
