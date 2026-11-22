using Hangfire;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Jobs;

namespace Nexus.API.Extensions;

/// <summary>
/// 定时作业目录：单一事实源，启动注册、暂停/恢复、改 cron 都从这里取定义
/// </summary>
public static class HangfireJobCatalog
{
    /// <summary>
    /// 作业定义：ID、默认 cron、注册动作（manager/id/cron 均为入参，供覆盖 cron 复用）
    /// </summary>
    public sealed record RecurringJobDefinition(
        string Id,
        string DefaultCron,
        Action<IRecurringJobManager, string, string> Register);

    private static readonly RecurringJobOptions Options = new()
    {
        TimeZone = TimeZoneInfo.Local
    };

    /// <summary>全部内置作业（顺序即启动注册顺序）</summary>
    public static IReadOnlyList<RecurringJobDefinition> Jobs { get; } = new List<RecurringJobDefinition>
    {
        new("audit-cleanup", Cron.Daily(3, 0), (manager, id, cron) =>
            manager.AddOrUpdate<AuditCleanupJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("ai-photo-processing", "*/1 * * * *", (manager, id, cron) =>
            manager.AddOrUpdate<PhotoProcessingJob>(id, job => job.ProcessPendingPhotosAsync(10), cron, Options)),

        new("quota-recalculation", Cron.Hourly(30), (manager, id, cron) =>
            manager.AddOrUpdate<QuotaRecalculationJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("quota-warning", "0 */6 * * *", (manager, id, cron) =>
            manager.AddOrUpdate<QuotaWarningJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("storage-usage-history", Cron.Daily(1, 0), (manager, id, cron) =>
            manager.AddOrUpdate<StorageUsageHistoryJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("chunk-cleanup", Cron.Daily(4, 0), (manager, id, cron) =>
            manager.AddOrUpdate<ChunkCleanupJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("database-backup", Cron.Daily(2, 0), (manager, id, cron) =>
            manager.AddOrUpdate<DatabaseBackupJob>(id, job => job.ExecuteAsync(), cron, Options)),

        new("refresh-token-cleanup", Cron.Daily(3, 0), (manager, id, cron) =>
            manager.AddOrUpdate<IRefreshTokenRepository>(id,
                repo => repo.CleanupExpiredTokensAsync(DateTime.UtcNow.AddDays(-30)), cron, Options)),

        // 过期快照清理 - 每天凌晨 4:30 执行（保留期内与 WORM 锁定中的跳过）
        new("snapshot-retention-cleanup", Cron.Daily(4, 30), (manager, id, cron) =>
            manager.AddOrUpdate<SnapshotRetentionJob>(id, job => job.ExecuteAsync(), cron, Options)),

        // 全文索引重建 - 每天凌晨 2:30 执行（上传增量更新之外的兜底）
        new("fulltext-index-rebuild", Cron.Daily(2, 30), (manager, id, cron) =>
            manager.AddOrUpdate<FullTextIndexJob>(id, job => job.ExecuteAsync(), cron, Options)),

        // 回收站保留期清理 - 每天凌晨 3:30 执行（保留天数可配，0 表示不自动清理）
        new("recycle-bin-retention", Cron.Daily(3, 30), (manager, id, cron) =>
            manager.AddOrUpdate<RecycleBinRetentionJob>(id, job => job.ExecuteAsync(), cron, Options)),
    };

    /// <summary>按 ID 查找作业定义</summary>
    public static RecurringJobDefinition? Find(string jobId) =>
        Jobs.FirstOrDefault(j => j.Id == jobId);

    /// <summary>
    /// 生效的 cron：管理员改过的优先，否则用代码默认
    /// </summary>
    public static string ResolveCron(RecurringJobDefinition definition, IReadOnlyDictionary<string, string> overrides) =>
        overrides.TryGetValue(definition.Id, out var cron) && !string.IsNullOrWhiteSpace(cron)
            ? cron
            : definition.DefaultCron;
}

/// <summary>
/// Hangfire 定时任务注册扩展方法
/// 暂停（禁用）与 cron 覆盖持久化在系统设置中，重启后保持管理员的选择。
///
/// 必须通过 DI 的 <see cref="IRecurringJobManager"/> 注册，不能用静态
/// <c>RecurringJob.AddOrUpdate</c>：静态 API 依赖 <c>JobStorage.Current</c>，
/// 而该静态实例此前只由 Hangfire 仪表盘中间件初始化，导致把
/// <c>Hangfire:Dashboard:Enabled</c> 设为 false 时进程在启动阶段直接崩溃。
/// </summary>
public static class HangfireJobExtensions
{
    /// <summary>
    /// 注册所有 Hangfire 定时任务（跳过被暂停的，应用 cron 覆盖）
    /// </summary>
    public static void RegisterHangfireJobs(
        ISettingsService settingsService, IRecurringJobManager recurringJobManager)
    {
        // 启动路径尚无异步上下文，设置读取为一次性的短查询，阻塞等待可接受
        var disabled = settingsService
            .GetSettingAsync(SystemSettingKeys.SchedulerDisabledJobs, Array.Empty<string>())
            .GetAwaiter().GetResult();
        var overrides = settingsService
            .GetSettingAsync(SystemSettingKeys.SchedulerCronOverrides, new Dictionary<string, string>())
            .GetAwaiter().GetResult();

        foreach (var job in HangfireJobCatalog.Jobs)
        {
            if (disabled.Contains(job.Id))
            {
                continue;
            }

            job.Register(recurringJobManager, job.Id, HangfireJobCatalog.ResolveCron(job, overrides));
        }
    }
}
