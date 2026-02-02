using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// 回收站工厂
/// 根据操作系统创建对应的回收站实现
/// </summary>
public static class RecycleBinFactory
{
    /// <summary>
    /// 创建适合当前操作系统的回收站实例
    /// </summary>
    public static IRecycleBin Create(IServiceProvider serviceProvider)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var logger = serviceProvider.GetRequiredService<ILogger<WindowsRecycleBin>>();
            return new WindowsRecycleBin(logger);
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ||
                 RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            var logger = serviceProvider.GetRequiredService<ILogger<LinuxRecycleBin>>();
            return new LinuxRecycleBin(logger);
        }
        else
        {
            throw new PlatformNotSupportedException($"不支持的操作系统: {RuntimeInformation.OSDescription}");
        }
    }

    /// <summary>
    /// 注册回收站服务到依赖注入容器
    /// </summary>
    public static IServiceCollection AddRecycleBin(this IServiceCollection services)
    {
        services.AddSingleton<IRecycleBin>(sp => Create(sp));
        return services;
    }
}
