using Microsoft.Extensions.Options;
using Nexus.API.Hubs;
using Nexus.Core.Configuration;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Docker;
using Nexus.Infrastructure.Docker.Terminal;
using Nexus.Infrastructure.Jobs;
using Nexus.Infrastructure.Storage;

namespace Nexus.API.Extensions;

/// <summary>
/// 基础设施服务（Docker、备份、AI、下载等）的 DI 注册扩展方法
/// </summary>
public static class InfraServiceExtensions
{
    /// <summary>
    /// 注册所有基础设施服务
    /// </summary>
    public static IServiceCollection AddNexusInfraServices(this IServiceCollection services)
    {
        // Docker 管理服务
        services.AddSingleton<IDockerService, DockerService>();

        // 容器运行时探测与一键安装（Docker Desktop / Docker Engine / WSL+wslc）
        services.AddHttpClient("ContainerRuntimeInstaller", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NexusNAS/1.0");
        });
        services.AddSingleton<IContainerRuntimeService, ContainerRuntimeService>();

        // 容器终端服务
        services.AddSingleton<ITerminalSessionManager, TerminalSessionManager>();
        services.AddSingleton<ITerminalService, TerminalService>();

        // 下载服务
        services.AddHttpClient("DownloadClient", client =>
        {
            client.Timeout = TimeSpan.FromHours(24); // 长时间下载
        })
        // 关闭自动重定向：下载中心必须对每一跳目标重新做 SSRF 校验，
        // 否则攻击者用 302 把请求导向内网/云元数据端点即可绕过入口检查。
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });
        services.AddSingleton<IDownloadService, DownloadService>();

        // 备份服务
        services.AddScoped<IBackupService, BackupService>();
        // 备份路径策略：源/目标/恢复目标限定在存储根与备份目录内
        services.AddScoped<Nexus.Core.Services.IBackupPathPolicy, Nexus.Core.Services.BackupPathPolicy>();
        services.AddSingleton<IBackupProgressService, BackupProgressService>();
        services.AddScoped<IBackupNotificationService, BackupNotificationService>();

        // Compose 通知服务
        services.AddScoped<IComposeNotificationService, ComposeNotificationService>();

        // Docker Compose 服务
        services.AddScoped<IComposeFileValidator, ComposeFileValidator>();
        services.AddScoped<IEnvironmentManager, EnvironmentManager>();
        services.AddScoped<IComposeExecutor, ComposeExecutor>();
        services.AddScoped<IComposeService, ComposeService>();
        services.AddScoped<ITemplateService, TemplateService>();

        // 执行日志服务
        services.AddScoped<IExecutionLogService, ExecutionLogService>();

        // 备份健康检查服务
        services.AddScoped<IBackupHealthService, BackupHealthService>();

        // AI 服务
        services.AddSingleton<OnnxModelManager>();
        services.AddScoped<IAIService, AIService>();
        // OCR（PP-OCRv6 纯托管推理）：单例，模型从嵌入资源加载一次后复用
        services.AddSingleton<IOcrService, OcrService>();
        // AI 知识库问答：OpenAI Chat Completions 兼容客户端 + 检索增强服务
        services.AddHttpClient<ILlmClient, OpenAiCompatibleLlmClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddScoped<IAiAssistantService, AiAssistantService>();

        // ffmpeg 一键安装：下载超时按分钟计（约 120MB 官方构建），进度在内存快照中维护
        services.AddHttpClient("FfmpegDownloader", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NexusNAS/1.0");
        });
        services.AddSingleton<IFfmpegService>(sp => new Nexus.Infrastructure.Tools.FfmpegService(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<ILogger<Nexus.Infrastructure.Tools.FfmpegService>>()));

        // 升级检测与升级包下载（GitHub Releases API）。
        // Timeout 设为无限：检查请求由 UpdateService 内部 15s 超时控制，下载为长时间流式传输。
        services.AddHttpClient("UpdateCheck", client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"NexusNAS/{Nexus.Core.Helpers.AppVersion.Current}");
        });
        services.AddSingleton<IUpdateService>(sp => new Nexus.Infrastructure.Updates.UpdateService(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptions<UpdateCheckOptions>>(),
            sp.GetRequiredService<ILogger<Nexus.Infrastructure.Updates.UpdateService>>()));

        // 后台任务
        services.AddScoped<PhotoProcessingJob>();
        services.AddScoped<AuditCleanupJob>();
        services.AddScoped<QuotaRecalculationJob>();
        services.AddScoped<QuotaWarningJob>();
        services.AddScoped<StorageUsageHistoryJob>();
        services.AddScoped<ChunkCleanupJob>();
        services.AddScoped<DatabaseBackupJob>();

        return services;
    }
}
