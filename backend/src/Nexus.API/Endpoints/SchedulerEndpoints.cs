using Hangfire;
using Hangfire.Storage;
using Nexus.Core.DTOs;

namespace Nexus.API.Endpoints;

/// <summary>
/// 计划任务管理端点
/// 提供 Hangfire 定时任务的查询、触发、暂停/恢复等管理功能
/// </summary>
public static class SchedulerEndpoints
{
    /// <summary>
    /// 任务元数据（补充 Hangfire 不存储的中文描述和分类）
    /// </summary>
    private static readonly Dictionary<string, (string DisplayName, string Description, string Category)> JobMeta = new()
    {
        ["audit-cleanup"]         = ("审计日志清理",       "清理过期的审计日志记录，保持数据库体积可控",       "security"),
        ["ai-photo-processing"]   = ("AI 照片处理",       "检查并处理未识别的照片，进行人脸检测与分类",       "ai"),
        ["quota-recalculation"]   = ("配额重新计算",       "重新计算所有用户的存储配额使用量",               "storage"),
        ["quota-warning"]         = ("配额警告检查",       "检查用户配额使用情况，超过阈值时发送警告通知",     "storage"),
        ["storage-usage-history"] = ("存储使用历史",       "记录当天的存储使用快照，用于趋势分析",           "storage"),
        ["chunk-cleanup"]         = ("分片孤儿清理",       "清理未完成上传留下的孤立文件分片",               "system"),
        ["database-backup"]       = ("SQLite 数据库备份",  "自动备份 SQLite 数据库文件，防止数据丢失",       "system"),
        ["refresh-token-cleanup"] = ("RefreshToken 清理", "清理 30 天前过期或已撤销的 Refresh Token",       "security"),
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

        return app;
    }

    private static IResult GetRecurringJobs()
    {
        using var connection = JobStorage.Current.GetConnection();
        var hangfireJobs = connection.GetRecurringJobs();

        var result = hangfireJobs.Select(j =>
        {
            var (DisplayName, Description, Category) = JobMeta.GetValueOrDefault(j.Id);
            return new RecurringJobResponse
            {
                Id = j.Id,
                DisplayName = DisplayName ?? j.Id,
                Description = Description ?? "",
                Category = Category ?? "system",
                Cron = j.Cron,
                CronDescription = CronToHuman(j.Cron),
                Queue = j.Queue,
                NextExecution = j.NextExecution?.ToLocalTime(),
                LastExecution = j.LastExecution?.ToLocalTime(),
                LastJobState = j.LastJobState,
                CreatedAt = j.CreatedAt?.ToLocalTime(),
                Error = j.Error,
                Removed = j.Removed,
                TimeZoneId = j.TimeZoneId,
            };
        }).OrderBy(j => j.Category).ThenBy(j => j.DisplayName).ToList();

        return Results.Ok(ApiResponse<List<RecurringJobResponse>>.Ok(result, "获取定时任务列表成功"));
    }

    private static IResult TriggerJob(string jobId)
    {
        try
        {
            RecurringJob.TriggerJob(jobId);
            return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已触发", "触发成功"));
        }
        catch (Exception ex)
        {
            return Results.Ok(ApiResponse<string>.Fail("TRIGGER_FAILED", $"触发失败: {ex.Message}"));
        }
    }

    private static IResult RemoveJob(string jobId)
    {
        try
        {
            RecurringJob.RemoveIfExists(jobId);
            return Results.Ok(ApiResponse<string>.Ok($"任务 {jobId} 已移除", "移除成功"));
        }
        catch (Exception ex)
        {
            return Results.Ok(ApiResponse<string>.Fail("REMOVE_FAILED", $"移除失败: {ex.Message}"));
        }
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
    public string Description { get; set; } = "";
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
}
