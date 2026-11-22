using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc;
using Nexus.API.Extensions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 计划任务管理端点
/// 提供 Hangfire 定时任务的查询、触发、暂停/恢复、修改 cron、执行历史等管理功能。
/// 暂停与 cron 覆盖持久化在系统设置中，重启后保持。
/// </summary>
public static class SchedulerEndpoints
{
    /// <summary>
    /// 执行历史扫描页大小（成功/失败各扫一页，按 RecurringJobId 过滤）
    /// </summary>
    private const int HistoryScanPageSize = 100;

    /// <summary>
    /// 任务元数据（Hangfire 不存储的展示信息与分类）。
    /// 中文文案作为兜底保留；NameKey/DescKey 供前端按语言解析，
    /// 英文界面据此显示英文，而不是整片中文。
    /// </summary>
    private static readonly Dictionary<string, (string DisplayName, string Description, string Category, string NameKey, string DescKey)> JobMeta = new()
    {
        ["audit-cleanup"]         = ("审计日志清理",       "清理过期的审计日志记录，保持数据库体积可控",       "security", "jobs.auditCleanup.name",       "jobs.auditCleanup.desc"),
        ["ai-photo-processing"]   = ("AI 照片处理",       "检查并处理未识别的照片，进行人脸检测与分类",       "ai",       "jobs.aiPhotoProcessing.name",  "jobs.aiPhotoProcessing.desc"),
        ["quota-recalculation"]   = ("配额重新计算",       "重新计算所有用户的存储配额使用量",               "storage",  "jobs.quotaRecalculation.name", "jobs.quotaRecalculation.desc"),
        ["quota-warning"]         = ("配额警告检查",       "检查用户配额使用情况，超过阈值时发送警告通知",     "storage",  "jobs.quotaWarning.name",       "jobs.quotaWarning.desc"),
        ["storage-usage-history"] = ("存储使用历史",       "记录当天的存储使用快照，用于趋势分析",           "storage",  "jobs.storageUsageHistory.name","jobs.storageUsageHistory.desc"),
        ["chunk-cleanup"]         = ("分片孤儿清理",       "清理未完成上传留下的孤立文件分片",               "system",   "jobs.chunkCleanup.name",       "jobs.chunkCleanup.desc"),
        ["database-backup"]       = ("SQLite 数据库备份",  "自动备份 SQLite 数据库文件，防止数据丢失",       "system",   "jobs.databaseBackup.name",     "jobs.databaseBackup.desc"),
        ["refresh-token-cleanup"] = ("RefreshToken 清理", "清理 30 天前过期或已撤销的 Refresh Token",       "security", "jobs.refreshTokenCleanup.name","jobs.refreshTokenCleanup.desc"),
        ["snapshot-retention-cleanup"] = ("过期快照清理",  "清理超过保留期的目录快照，WORM 锁定中的跳过",     "storage",  "jobs.snapshotRetention.name",  "jobs.snapshotRetention.desc"),
        ["fulltext-index-rebuild"] = ("全文索引重建",      "清空并分页重建全文检索索引，上传增量之外的兜底",   "system",   "jobs.fulltextIndexRebuild.name","jobs.fulltextIndexRebuild.desc"),
        ["recycle-bin-retention"]  = ("回收站保留期清理",   "永久删除超过保留期的回收站项，保留天数可配置",     "storage",  "jobs.recycleBinRetention.name","jobs.recycleBinRetention.desc"),
    };

    public static IEndpointRouteBuilder MapSchedulerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/scheduler")
            .WithTags("计划任务")
            .WithDescription("Hangfire 定时任务管理")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/jobs", GetRecurringJobs)
            .WithName("GetRecurringJobs")
            .WithSummary("获取所有定时任务")
            .WithDescription("获取系统中所有 Hangfire 定时任务的状态、调度时间和执行历史")
            .Produces<ApiResponse<List<RecurringJobResponse>>>()
            .CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(5)));

        group.MapPost("/jobs/{jobId}/trigger", TriggerJob)
            .WithName("TriggerRecurringJob")
            .WithSummary("立即触发定时任务")
            .WithDescription("手动触发指定的定时任务立即执行一次")
            .Produces<ApiResponse<string>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/jobs/{jobId}/remove", RemoveJob)
            .WithName("RemoveRecurringJob")
            .WithSummary("移除定时任务")
            .WithDescription("从 Hangfire 调度器中永久移除指定的定时任务")
            .Produces<ApiResponse<string>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/jobs/{jobId}/pause", PauseJob)
            .WithName("PauseRecurringJob")
            .WithSummary("暂停定时任务")
            .WithDescription("暂停指定任务的自动调度（重启后仍保持暂停，可在本页恢复）")
            .Produces<ApiResponse<string>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/jobs/{jobId}/resume", ResumeJob)
            .WithName("ResumeRecurringJob")
            .WithSummary("恢复定时任务")
            .WithDescription("恢复被暂停的任务，按当前 cron（含修改过的值）重新注册")
            .Produces<ApiResponse<string>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPut("/jobs/{jobId}/cron", UpdateJobCron)
            .WithName("UpdateRecurringJobCron")
            .WithSummary("修改定时任务的 cron")
            .WithDescription("修改任务的调度周期；暂停中的任务只保存覆盖值，恢复后生效")
            .Produces<ApiResponse<string>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapGet("/jobs/{jobId}/history", GetJobHistory)
            .WithName("GetRecurringJobHistory")
            .WithSummary("获取任务执行历史")
            .WithDescription("获取指定任务最近的执行记录（状态、时间、耗时、失败原因）")
            .Produces<ApiResponse<List<JobExecutionResponse>>>()
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetRecurringJobs(ISettingsService settingsService, JobStorage jobStorage)
    {
        using var connection = jobStorage.GetConnection();
        var hangfireJobs = connection.GetRecurringJobs();

        // 异步读取设置：原实现用 GetAwaiter().GetResult() 在请求线程上同步等待
        // 两次数据库往返，客户端断开或存储变慢时会一直占着线程。
        var disabled = await settingsService
            .GetSettingAsync(SystemSettingKeys.SchedulerDisabledJobs, Array.Empty<string>());
        var overrides = await settingsService
            .GetSettingAsync(SystemSettingKeys.SchedulerCronOverrides, new Dictionary<string, string>());

        var result = hangfireJobs.Select(j =>
        {
            var (DisplayName, Description, Category, NameKey, DescKey) = JobMeta.GetValueOrDefault(j.Id);
            var definition = HangfireJobCatalog.Find(j.Id);
            // 生效 cron：Hangfire 里的是当前注册值；暂停任务 Hangfire 已无线索，用覆盖值或默认值
            var effectiveCron = j.Cron;
            if (string.IsNullOrEmpty(effectiveCron) && definition != null)
            {
                effectiveCron = HangfireJobCatalog.ResolveCron(definition, overrides);
            }

            return new RecurringJobResponse
            {
                Id = j.Id,
                DisplayName = DisplayName ?? j.Id,
                DisplayNameKey = NameKey,
                Description = Description ?? "",
                DescriptionKey = DescKey,
                Category = Category ?? "system",
                Cron = effectiveCron,
                CronDescription = CronToHuman(effectiveCron),
                Queue = j.Queue,
                NextExecution = j.NextExecution?.ToLocalTime(),
                LastExecution = j.LastExecution?.ToLocalTime(),
                LastJobState = j.LastJobState,
                CreatedAt = j.CreatedAt?.ToLocalTime(),
                Error = j.Error,
                Removed = j.Removed,
                TimeZoneId = j.TimeZoneId,
                IsPaused = disabled.Contains(j.Id),
            };
        })
        // 暂停中的任务 Hangfire 列表里没有，单独补上，保证管理页能看到并恢复
        .Concat(HangfireJobCatalog.Jobs
            .Where(d => disabled.Contains(d.Id))
            .Where(d => hangfireJobs.All(j => j.Id != d.Id))
            .Select(d =>
            {
                var (DisplayName, Description, Category, NameKey, DescKey) = JobMeta.GetValueOrDefault(d.Id);
                var cron = HangfireJobCatalog.ResolveCron(d, overrides);
                return new RecurringJobResponse
                {
                    Id = d.Id,
                    DisplayName = DisplayName ?? d.Id,
                    DisplayNameKey = NameKey,
                    Description = Description ?? "",
                    DescriptionKey = DescKey,
                    Category = Category ?? "system",
                    Cron = cron,
                    CronDescription = CronToHuman(cron),
                    CreatedAt = null,
                    IsPaused = true,
                };
            }))
        .OrderBy(j => j.Category).ThenBy(j => j.DisplayName).ToList();

        return Results.Ok(ApiResponse<List<RecurringJobResponse>>.Ok(result, "获取定时任务列表成功"));
    }

    private static IResult TriggerJob(string jobId, IRecurringJobManager recurringJobManager)
    {
        try
        {
            recurringJobManager.Trigger(jobId);
            return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已触发", "触发成功"));
        }
        catch (Exception ex)
        {
            return Results.Ok(ApiResponse<string>.Fail("TRIGGER_FAILED", $"触发失败: {ex.Message}"));
        }
    }

    private static IResult RemoveJob(string jobId, IRecurringJobManager recurringJobManager)
    {
        try
        {
            recurringJobManager.RemoveIfExists(jobId);
            return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已移除", "移除成功"));
        }
        catch (Exception ex)
        {
            return Results.Ok(ApiResponse<string>.Fail("REMOVE_FAILED", $"移除失败: {ex.Message}"));
        }
    }

    /// <summary>
    /// 暂停任务：从调度器移除并记入禁用集合（重启时不注册）
    /// </summary>
    private static async Task<IResult> PauseJob(
        string jobId, ISettingsService settingsService, IRecurringJobManager recurringJobManager)
    {
        var definition = HangfireJobCatalog.Find(jobId);
        if (definition == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("JOB_NOT_FOUND", $"任务不存在: {jobId}"));
        }

        recurringJobManager.RemoveIfExists(jobId);

        var disabled = await settingsService.GetSettingAsync(
            SystemSettingKeys.SchedulerDisabledJobs, Array.Empty<string>());
        if (!disabled.Contains(jobId))
        {
            await settingsService.SetSettingAsync(
                SystemSettingKeys.SchedulerDisabledJobs, disabled.Append(jobId).ToArray());
        }

        return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已暂停", "暂停成功"));
    }

    /// <summary>
    /// 恢复任务：移出禁用集合并按当前 cron 重新注册
    /// </summary>
    private static async Task<IResult> ResumeJob(
        string jobId, ISettingsService settingsService, IRecurringJobManager recurringJobManager)
    {
        var definition = HangfireJobCatalog.Find(jobId);
        if (definition == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("JOB_NOT_FOUND", $"任务不存在: {jobId}"));
        }

        var disabled = await settingsService.GetSettingAsync(
            SystemSettingKeys.SchedulerDisabledJobs, Array.Empty<string>());
        if (disabled.Contains(jobId))
        {
            await settingsService.SetSettingAsync(
                SystemSettingKeys.SchedulerDisabledJobs, disabled.Where(id => id != jobId).ToArray());
        }

        var overrides = await settingsService.GetSettingAsync(
            SystemSettingKeys.SchedulerCronOverrides, new Dictionary<string, string>());
        definition.Register(recurringJobManager, jobId, HangfireJobCatalog.ResolveCron(definition, overrides));

        return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已恢复", "恢复成功"));
    }

    /// <summary>
    /// 修改 cron：持久化覆盖值；运行中的任务热更新，暂停中的任务恢复后生效
    /// </summary>
    private static async Task<IResult> UpdateJobCron(
        string jobId, UpdateJobCronRequest request, ISettingsService settingsService,
        IRecurringJobManager recurringJobManager)
    {
        var definition = HangfireJobCatalog.Find(jobId);
        if (definition == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("JOB_NOT_FOUND", $"任务不存在: {jobId}"));
        }

        if (string.IsNullOrWhiteSpace(request.Cron) || !IsValidCron(request.Cron))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_CRON", "cron 表达式无效，应为 5 段（分 时 日 月 周）"));
        }

        var cron = request.Cron.Trim();
        var overrides = await settingsService.GetSettingAsync(
            SystemSettingKeys.SchedulerCronOverrides, new Dictionary<string, string>());
        var previousCron = overrides.TryGetValue(jobId, out var prev) ? prev : definition.DefaultCron;
        overrides[jobId] = cron;
        await settingsService.SetSettingAsync(SystemSettingKeys.SchedulerCronOverrides, overrides);

        // 未暂停才热更新；暂停中的只存覆盖值，恢复时生效
        var disabled = await settingsService.GetSettingAsync(
            SystemSettingKeys.SchedulerDisabledJobs, Array.Empty<string>());
        if (!disabled.Contains(jobId))
        {
            try
            {
                definition.Register(recurringJobManager, jobId, cron);
            }
            catch (Exception ex)
            {
                // 注册失败（如 cron 语义非法）时回滚覆盖值，不留下改不回去的状态
                overrides[jobId] = previousCron ?? definition.DefaultCron;
                await settingsService.SetSettingAsync(SystemSettingKeys.SchedulerCronOverrides, overrides);
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_CRON", $"cron 表达式无效: {ex.Message}"));
            }
        }

        return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 的调度已更新", "更新成功"));
    }

    /// <summary>
    /// 执行历史：扫描最近成功/失败作业，按 RecurringJobId 过滤。
    /// Hangfire 的监控列表不带 RecurringJobId，需逐条取 JobDetails 判定，
    /// 因此扫描页有界（各 50 条），仅管理员按需查看，可接受。
    /// </summary>
    private static IResult GetJobHistory(string jobId, JobStorage jobStorage, [FromQuery] int limit = 10)
    {
        if (HangfireJobCatalog.Find(jobId) == null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("JOB_NOT_FOUND", $"任务不存在: {jobId}"));
        }

        limit = Math.Clamp(limit, 1, 50);

        using var connection = jobStorage.GetConnection();
        var api = jobStorage.GetMonitoringApi();

        var result = new List<JobExecutionResponse>();
        CollectMatches(api, jobId, limit, result, isSucceeded: true);
        CollectMatches(api, jobId, limit, result, isSucceeded: false);

        return Results.Ok(ApiResponse<List<JobExecutionResponse>>.Ok(
            result.OrderByDescending(e => e.StartedAt ?? DateTime.MinValue).Take(limit).ToList(),
            "获取执行历史成功"));
    }

    /// <summary>
    /// 从成功/失败列表收集属于指定周期任务的执行记录（每类最多 limit 条）
    /// </summary>
    private static void CollectMatches(
        Hangfire.Storage.IMonitoringApi api,
        string jobId,
        int limit,
        List<JobExecutionResponse> into,
        bool isSucceeded)
    {
        var found = 0;
        var scanned = 0;

        if (isSucceeded)
        {
            foreach (var item in api.SucceededJobs(0, HistoryScanPageSize))
            {
                if (found >= limit || scanned >= HistoryScanPageSize) break;
                scanned++;
                if (BelongsToRecurringJob(api, item.Key, jobId))
                {
                    found++;
                    into.Add(new JobExecutionResponse
                    {
                        JobId = item.Key,
                        State = "Succeeded",
                        StartedAt = DeriveStart(item.Value.SucceededAt, item.Value.TotalDuration),
                        DurationMs = item.Value.TotalDuration,
                    });
                }
            }
        }
        else
        {
            foreach (var item in api.FailedJobs(0, HistoryScanPageSize))
            {
                if (found >= limit || scanned >= HistoryScanPageSize) break;
                scanned++;
                if (BelongsToRecurringJob(api, item.Key, jobId))
                {
                    found++;
                    into.Add(new JobExecutionResponse
                    {
                        JobId = item.Key,
                        State = "Failed",
                        StartedAt = item.Value.FailedAt,
                        DurationMs = null,
                        Error = Truncate(item.Value.ExceptionMessage, 500),
                    });
                }
            }
        }
    }

    /// <summary>
    /// 判定作业是否属于指定周期任务（JobDetails.Properties 里的 RecurringJobId）。
    /// 注意：SQLite 存储的参数值是 JSON 序列化形态（字符串带引号），比较前需剥离去处。
    /// </summary>
    private static bool BelongsToRecurringJob(
        Hangfire.Storage.IMonitoringApi api, string hangfireJobId, string recurringJobId)
    {
        try
        {
            var details = api.JobDetails(hangfireJobId);
            if (details?.Properties == null)
            {
                return false;
            }

            if (!details.Properties.TryGetValue("RecurringJobId", out var rid) || string.IsNullOrEmpty(rid))
            {
                return false;
            }

            // 兼容 "job-id"（JSON 字符串）与 job-id（裸值）两种存储形态
            return rid.Trim().Trim('"') == recurringJobId;
        }
        catch
        {
            // 作业已过期被清理等情况，按不属于处理
            return false;
        }
    }

    /// <summary>
    /// 由完成时间与总耗时（毫秒）推导开始时间（Hangfire 成功态不直接给 StartedAt）
    /// </summary>
    private static DateTime? DeriveStart(DateTime? finishedAt, long? durationMs)
    {
        if (finishedAt == null) return null;
        var start = durationMs.HasValue ? finishedAt.Value - TimeSpan.FromMilliseconds(durationMs.Value) : finishedAt.Value;
        return start.ToLocalTime();
    }

    private static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= max ? text : string.Concat(text.AsSpan(0, max), "…");
    }

    /// <summary>
    /// cron 结构校验：5 段（分 时 日 月 周），每段仅含数字与 * , - / 字符。
    /// Hangfire 未开放解析器入口，这里做格式校验，语义错误由注册时 try/catch 兜底。
    /// </summary>
    private static bool IsValidCron(string cron)
    {
        var parts = cron.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5) return false;
        return parts.All(p => p.All(c => char.IsAsciiDigit(c) || c is '*' or ',' or '-' or '/'));
    }

    /// <summary>
    /// 将 Cron 表达式转换为可读中文描述
    /// </summary>
    private static string CronToHuman(string cron)
    {
        if (string.IsNullOrEmpty(cron)) return "";
        var parts = cron.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5) return cron;

        // 常见模式匹配
        var (min, hour, dom, mon, dow) = (parts[0], parts[1], parts[2], parts[3], parts[4]);

        if (min == "*" && hour == "*") return "每分钟";
        if (min.StartsWith("*/"))
        {
            var interval = min[2..];
            return hour == "*" ? $"每 {interval} 分钟" : cron;
        }
        if (hour.StartsWith("*/"))
        {
            var interval = hour[2..];
            return $"每 {interval} 小时 (第 {min} 分钟)";
        }
        if (dom == "*" && mon == "*" && dow == "*")
        {
            if (hour == "*") return $"每小时第 {min} 分钟";
            return $"每天 {hour}:{min.PadLeft(2, '0')}";
        }

        return cron;
    }
}

/// <summary>
/// 定时任务响应 DTO
/// </summary>
public class RecurringJobResponse
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 任务名的翻译 key（如 composeList.xxx 风格，见前端 scheduler.json jobs 组）。
    /// 前端按当前语言解析；key 缺失或解析失败时回退到 DisplayName。
    /// </summary>
    public string? DisplayNameKey { get; set; }
    public string Description { get; set; } = "";
    /// <summary>任务描述的翻译 key，语义同 DisplayNameKey。</summary>
    public string? DescriptionKey { get; set; }
    public string Category { get; set; } = "";
    public string Cron { get; set; } = "";
    public string CronDescription { get; set; } = "";
    public string? Queue { get; set; }
    public DateTime? NextExecution { get; set; }
    public DateTime? LastExecution { get; set; }
    public string? LastJobState { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? Error { get; set; }
    public bool Removed { get; set; }
    public string? TimeZoneId { get; set; }
    /// <summary>是否已被管理员暂停（重启后仍保持）</summary>
    public bool IsPaused { get; set; }
}

/// <summary>
/// 任务执行记录 DTO
/// </summary>
public class JobExecutionResponse
{
    /// <summary>Hangfire 作业 ID</summary>
    public string JobId { get; set; } = "";
    /// <summary>状态（Succeeded / Failed）</summary>
    public string State { get; set; } = "";
    /// <summary>开始时间（本地时间，成功态由完成时间减耗时推导）</summary>
    public DateTime? StartedAt { get; set; }
    /// <summary>耗时（毫秒，失败态暂无）</summary>
    public long? DurationMs { get; set; }
    /// <summary>失败原因（截断到 500 字符）</summary>
    public string? Error { get; set; }
}

/// <summary>
/// 修改任务 cron 请求
/// </summary>
public class UpdateJobCronRequest
{
    /// <summary>新的 cron 表达式（5 段）</summary>
    public string Cron { get; set; } = "";
}
