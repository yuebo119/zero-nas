using FluentValidation;
using Nexus.API.Hubs;
using Nexus.API.Services;
using Nexus.Core.Interfaces;
using CurrentUserService = Nexus.API.Services.CurrentUserService;
using Nexus.Core.Services;
using Nexus.Core.Validators;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Storage;
using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.API.Extensions;

/// <summary>
/// 核心业务服务的 DI 注册扩展方法
/// </summary>
public static class CoreServiceExtensions
{
    /// <summary>
    /// 注册所有核心业务服务
    /// </summary>
    public static IServiceCollection AddNexusCoreServices(this IServiceCollection services)
    {
        // 当前用户服务（从 HttpContext Claims 提取用户信息）
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // 认证服务
        services.AddScoped<IAuthService, AuthService>();

        // 文件服务与统一资源 ACL
        services.AddScoped<FileAccessPolicy>();
        services.AddScoped<IFileService, FileService>();

        // 分享服务
        services.AddScoped<IShareService, ShareService>();

        // 媒体服务
        services.AddScoped<MediaMetadataExtractor>();
        services.AddScoped<IMediaService, MediaService>();

        // 系统资源后台采样（单例：Timer 每 5 秒采一次，请求只读快照）
        services.AddSingleton<ISystemMetricsSampler, SystemMetricsSampler>();

        // 系统服务（需要特殊工厂方法）
        services.AddScoped<ISystemService>(sp =>
        {
            var fileRepository = sp.GetRequiredService<IFileRepository>();
            var userRepository = sp.GetRequiredService<IUserRepository>();
            var logger = sp.GetRequiredService<ILogger<SystemService>>();
            var pool = sp.GetRequiredService<PalSessionPool>();
            var modelManager = sp.GetRequiredService<OnnxModelManager>();
            var metricsSampler = sp.GetRequiredService<ISystemMetricsSampler>();

            async Task<bool> checkDatabaseConnection()
            {
                try
                {
                    await using var db = await pool.RentAsync();
                    var r = await db.ScalarAsync<long>(FormattableStringFactory.Create("SELECT 1", []), false);
                    return r == 1;
                }
                catch { return false; }
            }
            bool checkAiServiceStatus() => modelManager.IsInitialized;

            return new SystemService(
                fileRepository, userRepository, logger, metricsSampler,
                checkDatabaseConnection, checkAiServiceStatus);
        });

        // 搜索服务
        services.AddScoped<ISearchService, SearchService>();

        // 用户服务
        services.AddScoped<IUserService, UserService>();

        // 设置服务
        services.AddScoped<ISettingsService, SettingsService>();

        // 权限配额服务
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IQuotaService, QuotaService>();

        // 文件同步服务
        services.AddScoped<IFileSyncService, FileSyncService>();

        // 内存缓存
        services.AddMemoryCache();

        // 通知服务
        services.AddScoped<INotificationService, NotificationService>();

        // AI 处理通知服务
        services.AddScoped<IAIProcessingNotificationService, AIProcessingNotificationService>();
        services.AddScoped<IAIProcessingNotifier, AIProcessingNotifier>();

        // 存储分析服务
        services.AddScoped<IStorageAnalyzerService, StorageAnalyzerService>();

        // 审计日志服务
        services.AddScoped<IAuditService, AuditService>();

        // 安全服务
        services.AddScoped<ISecurityService, SecurityService>();

        // 目录快照服务
        services.AddScoped<ISnapshotService, SnapshotService>();

        // 存储布局迁移（历史物理路径 → users/{ownerId}）
        services.AddScoped<IStorageLayoutMigrator, Nexus.Infrastructure.Data.StorageLayoutMigrator>();

        // WebAuthn/Passkey 服务
        services.AddScoped<IWebAuthnService, Nexus.Infrastructure.Security.WebAuthnService>();

        // 影视刮削服务（TMDB）
        services.AddScoped<ITmdbService, Nexus.Infrastructure.Media.TmdbService>();

        // 外网访问服务（frpc）
        services.AddScoped<IRemoteAccessService, Nexus.Infrastructure.RemoteAccess.RemoteAccessService>();

        // BT/PT 下载服务（MonoTorrent 引擎单例）
        services.AddSingleton<ITorrentService, Nexus.Infrastructure.Download.TorrentService>();

        // FluentValidation 验证器（从 Nexus.Core.Validators 程序集自动注册）
        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();

        return services;
    }
}
