using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Search;
using Nexus.Infrastructure.Storage;

namespace Nexus.API.Extensions;

/// <summary>
/// Repository 和基础设施服务的 DI 注册扩展方法
/// </summary>
public static class RepositoryServiceExtensions
{
    /// <summary>
    /// 注册所有 Repository 和基础存储服务
    /// </summary>
    public static IServiceCollection AddNexusRepositories(this IServiceCollection services)
    {
        // 数据仓储
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IFileRepository, FileRepository>();
        services.AddScoped<IShareRepository, ShareRepository>();
        services.AddScoped<IMediaRepository, MediaRepository>();
        services.AddScoped<ISearchRepository, SearchRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IBackupRepository, BackupRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IQuotaRepository, QuotaRepository>();
        services.AddScoped<IFolderPermissionRepository, FolderPermissionRepository>();
        services.AddScoped<IAIRepository, AIRepository>();
        services.AddScoped<IDownloadRepository, DownloadRepository>();
        services.AddScoped<IComposeRepository, ComposeRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ISnapshotRepository, SnapshotRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IWebAuthnRepository, WebAuthnRepository>();
        services.AddScoped<ISecurityRepository, SecurityRepository>();
        services.AddScoped<IUserDataCleaner, UserDataCleaner>();

        // 全文检索（Lucene.NET，单例：FSDirectory 与 IndexWriter 非多实例安全）
        var fullTextIndexPath = Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "fulltext-index");
        services.AddSingleton<IFullTextSearchService>(sp =>
            new LuceneFullTextSearchService(
                sp.GetRequiredService<ILogger<LuceneFullTextSearchService>>(),
                fullTextIndexPath));

        // 存储提供者
        services.AddScoped<IStorageProvider, LocalStorageProvider>();

        // 回收站服务（根据操作系统自动选择实现）
        services.AddRecycleBin();

        return services;
    }
}
