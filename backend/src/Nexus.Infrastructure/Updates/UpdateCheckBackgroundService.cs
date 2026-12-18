using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Updates;

/// <summary>
/// 升级检查后台任务：启动后延迟一段时间自动检查一次（可配置），随后按配置间隔周期检查。
/// 检查失败只记日志，不影响服务运行；测试环境不注册本服务。
/// </summary>
public sealed class UpdateCheckBackgroundService : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(15);

    private readonly IUpdateService _updateService;
    private readonly UpdateCheckOptions _options;
    private readonly ILogger<UpdateCheckBackgroundService> _logger;

    public UpdateCheckBackgroundService(
        IUpdateService updateService,
        IOptions<UpdateCheckOptions> options,
        ILogger<UpdateCheckBackgroundService> logger)
    {
        _updateService = updateService;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        try
        {
            if (_options.AutoCheckOnStartup)
            {
                await Task.Delay(StartupDelay, stoppingToken).ConfigureAwait(false);
                await TryCheckAsync(stoppingToken).ConfigureAwait(false);
            }

            var interval = TimeSpan.FromMinutes(Math.Max(1, _options.CheckIntervalMinutes));
            using var timer = new PeriodicTimer(interval);
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await TryCheckAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常停止
        }
    }

    private async Task TryCheckAsync(CancellationToken ct)
    {
        try
        {
            await _updateService.CheckNowAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "后台检查更新失败");
        }
    }
}
