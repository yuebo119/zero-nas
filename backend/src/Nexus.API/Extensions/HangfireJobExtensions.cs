using Hangfire;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Jobs;

namespace Nexus.API.Extensions;

/// <summary>
/// Hangfire 定时任务注册扩展方法
/// </summary>
public static class HangfireJobExtensions
{
    /// <summary>
    /// 注册所有 Hangfire 定时任务
    /// </summary>
    public static void RegisterHangfireJobs()
    {
        // 审计日志清理 - 每天凌晨 3 点执行
        RecurringJob.AddOrUpdate<AuditCleanupJob>(
            "audit-cleanup",
            job => job.ExecuteAsync(),
            Cron.Daily(3, 0),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // AI 照片处理 - 每分钟检查并处理未处理的照片
        RecurringJob.AddOrUpdate<PhotoProcessingJob>(
            "ai-photo-processing",
            job => job.ProcessPendingPhotosAsync(10),
            "*/1 * * * *",
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 配额重新计算 - 每小时的第 30 分钟执行
        RecurringJob.AddOrUpdate<QuotaRecalculationJob>(
            "quota-recalculation",
            job => job.ExecuteAsync(),
            Cron.Hourly(30),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 配额警告检查 - 每 6 小时执行一次
        RecurringJob.AddOrUpdate<QuotaWarningJob>(
            "quota-warning",
            job => job.ExecuteAsync(),
            "0 */6 * * *",
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 存储使用历史记录 - 每天凌晨 1 点执行
        RecurringJob.AddOrUpdate<StorageUsageHistoryJob>(
            "storage-usage-history",
            job => job.ExecuteAsync(),
            Cron.Daily(1, 0),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 分片孤儿清理 - 每天凌晨 4 点执行
        RecurringJob.AddOrUpdate<ChunkCleanupJob>(
            "chunk-cleanup",
            job => job.ExecuteAsync(),
            Cron.Daily(4, 0),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // SQLite 数据库自动备份 - 每天凌晨 2 点执行
        RecurringJob.AddOrUpdate<DatabaseBackupJob>(
            "database-backup",
            job => job.ExecuteAsync(),
            Cron.Daily(2, 0),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // RefreshToken 过期清理 - 每天凌晨 3 点清理 30 天前过期/撤销的 Token
        RecurringJob.AddOrUpdate<IRefreshTokenRepository>(
            "refresh-token-cleanup",
            repo => repo.CleanupExpiredTokensAsync(DateTime.UtcNow.AddDays(-30)),
            Cron.Daily(3, 0),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 过期快照清理 - 每天凌晨 4:30 执行（保留期内与 WORM 锁定中的跳过）
        RecurringJob.AddOrUpdate<SnapshotRetentionJob>(
            "snapshot-retention-cleanup",
            job => job.ExecuteAsync(),
            Cron.Daily(4, 30),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );

        // 全文索引重建 - 每天凌晨 2:30 执行（上传增量更新之外的兜底）
        RecurringJob.AddOrUpdate<FullTextIndexJob>(
            "fulltext-index-rebuild",
            job => job.ExecuteAsync(),
            Cron.Daily(2, 30),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Local }
        );
    }
}
