using System.Runtime.CompilerServices;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 审计日志仓储实现（PalORM）
/// 提供审计日志的数据访问功能。
/// 动态筛选条件一律 {N} 占位符 + args（FormattableStringFactory 包装），
/// GroupBy 统计走 [Projection] DTO + 原生 SQL（QueryBuilder 无法做聚合投影）。
/// </summary>
public class AuditRepository : IAuditRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool;

    public AuditRepository(DataSessionPool<SqliteProvider> pool)
    {
        _pool = pool;
    }

    /// <summary>
    /// 添加审计日志
    /// </summary>
    public async Task<string> AddAsync(AuditLog auditLog, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(auditLog, ct);
        return auditLog.Id;
    }

    /// <summary>
    /// 根据 ID 获取审计日志
    /// </summary>
    public async Task<AuditLog?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<AuditLog>()
            .Where($"Id = {id}")
            .ToListAsync(ct);
        var log = rows.FirstOrDefault();
        if (log != null) await LoadUsersForLogs(db, new List<AuditLog> { log });
        return log;
    }

    /// <summary>
    /// 查询审计日志
    /// </summary>
    public async Task<(IEnumerable<AuditLog> Items, long TotalCount)> QueryAsync(GetAuditLogsRequest request)
    {
        await using var db = await _pool.RentAsync();
        var (where, args) = BuildFilters(
            request.UserId, request.TargetUserId, request.Action,
            request.ActionCategory, request.EntityType, request.StartTime, request.EndTime,
            request.Search, request.Result);

        var totalCount = await db.CountAsync<AuditLog>(
            FormattableStringFactory.Create(where, args));

        var items = await db.From<AuditLog>()
            .Where(FormattableStringFactory.Create(where, args))
            .OrderByDescending(a => a.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        // 加载用户信息
        await LoadUsersForLogs(db, items);

        return (items, totalCount);
    }

    /// <summary>
    /// 获取所有日志（用于导出）
    /// </summary>
    public async Task<IEnumerable<AuditLog>> GetAllForExportAsync(ExportAuditLogsRequest request, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var (where, args) = BuildFilters(
            request.UserId, null, request.Action, null,
            request.EntityType, request.StartTime, request.EndTime, null, null);

        var items = await db.From<AuditLog>()
            .Where(FormattableStringFactory.Create(where, args))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

        await LoadUsersForLogs(db, items);
        return items;
    }

    /// <summary>
    /// 获取总日志数
    /// </summary>
    public async Task<long> GetTotalCountAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.CountAsync<AuditLog>($"1 = 1", ct);
    }

    /// <summary>
    /// 获取指定时间范围内的日志数
    /// </summary>
    public async Task<long> GetCountByTimeRangeAsync(DateTime startTime, DateTime endTime, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.CountAsync<AuditLog>(
            $"CreatedAt >= {startTime} AND CreatedAt < {endTime}", ct);
    }

    /// <summary>
    /// 按操作类型统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetCountByActionAsync()
    {
        await using var db = await _pool.RentAsync();
        var rows = await db.QueryAsync<ActionCountProjection>(
            FormattableStringFactory.Create("SELECT Action, COUNT(*) AS Count FROM AuditLogs GROUP BY Action"));
        return rows.ToDictionary(x => x.Action, x => x.Count);
    }

    /// <summary>
    /// 按实体类型统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetCountByEntityTypeAsync()
    {
        await using var db = await _pool.RentAsync();
        var rows = await db.QueryAsync<EntityTypeCountProjection>(
            FormattableStringFactory.Create("SELECT EntityType, COUNT(*) AS Count FROM AuditLogs GROUP BY EntityType"));
        return rows.ToDictionary(x => x.EntityType, x => x.Count);
    }

    /// <summary>
    /// 获取所有不同的操作类型
    /// </summary>
    public async Task<IEnumerable<string>> GetDistinctActionsAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.QueryAsync<NameProjection>(
            FormattableStringFactory.Create("SELECT DISTINCT Action AS Name FROM AuditLogs"));
        return rows.Select(r => r.Name);
    }

    /// <summary>
    /// 获取所有不同的实体类型
    /// </summary>
    public async Task<IEnumerable<string>> GetDistinctEntityTypesAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.QueryAsync<NameProjection>(
            FormattableStringFactory.Create("SELECT DISTINCT EntityType AS Name FROM AuditLogs"));
        return rows.Select(r => r.Name);
    }

    /// <summary>
    /// 删除指定日期之前的日志
    /// </summary>
    public async Task<long> DeleteBeforeDateAsync(DateTime beforeDate, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync(
            $"DELETE FROM AuditLogs WHERE CreatedAt < {beforeDate}", ct);
    }

    /// <summary>
    /// 批量加载日志的用户信息（与原实现一致的单次批量加载）
    /// </summary>
    private static async Task LoadUsersForLogs(DataSession<SqliteProvider> db, List<AuditLog> logs)
    {
        var userIds = logs.Where(l => l.UserId != null).Select(l => l.UserId!).Distinct().ToList();
        if (userIds.Count == 0) return;

        var users = await db.From<User>()
            .WhereIn(u => u.Id, userIds)
            .ToListAsync();

        var userDict = users.ToDictionary(u => u.Id);
        foreach (var log in logs)
        {
            if (log.UserId != null && userDict.TryGetValue(log.UserId, out var user))
                log.User = user;
        }
    }

    /// <summary>
    /// 构造筛选条件（{N} 占位符 + args，经 FormattableStringFactory 包装后全参数化）
    /// </summary>
    private static (string Where, object?[] Args) BuildFilters(
        string? userId,
        string? targetUserId,
        string? action,
        string? actionCategory,
        string? entityType,
        DateTime? startTime,
        DateTime? endTime,
        string? search,
        string? result)
    {
        var conditions = new List<string>();
        var args = new List<object?>();

        // 操作者用户筛选
        if (!string.IsNullOrEmpty(userId))
        {
            conditions.Add($"UserId = {{{args.Count}}}");
            args.Add(userId);
        }

        // 目标用户筛选（在详情中搜索 targetUserId）
        if (!string.IsNullOrEmpty(targetUserId))
        {
            conditions.Add($"(EntityId = {{{args.Count}}} OR (Details IS NOT NULL AND Details LIKE {{{args.Count + 1}}}))");
            args.Add(targetUserId);
            args.Add($"%\"targetUserId\":\"{targetUserId}\"%");
        }

        // 操作类型筛选
        if (!string.IsNullOrEmpty(action))
        {
            conditions.Add($"Action = {{{args.Count}}}");
            args.Add(action);
        }

        // 操作类型分类筛选（IN 列表逐项占位）
        if (!string.IsNullOrEmpty(actionCategory))
        {
            var categoryActions = GetActionsByCategory(actionCategory);
            if (categoryActions.Length > 0)
            {
                var placeholders = new List<string>();
                foreach (var categoryAction in categoryActions)
                {
                    placeholders.Add($"{{{args.Count}}}");
                    args.Add(categoryAction);
                }
                conditions.Add($"Action IN ({string.Join(",", placeholders)})");
            }
        }

        // 实体类型筛选
        if (!string.IsNullOrEmpty(entityType))
        {
            conditions.Add($"EntityType = {{{args.Count}}}");
            args.Add(entityType);
        }

        // 时间范围筛选
        if (startTime.HasValue)
        {
            conditions.Add($"CreatedAt >= {{{args.Count}}}");
            args.Add(startTime.Value);
        }
        if (endTime.HasValue)
        {
            conditions.Add($"CreatedAt < {{{args.Count}}}");
            args.Add(endTime.Value);
        }

        // 搜索（在详情中搜索）
        if (!string.IsNullOrEmpty(search))
        {
            conditions.Add($"(Details IS NOT NULL AND Details LIKE {{{args.Count}}})");
            args.Add($"%{search}%");
        }

        // 操作结果筛选
        if (!string.IsNullOrEmpty(result))
        {
            if (result == "failure")
            {
                conditions.Add($"(Action LIKE {{{args.Count}}} OR (Details IS NOT NULL AND Details LIKE {{{args.Count + 1}}}))");
                args.Add("%_FAILED%");
                args.Add("%\"_result\":\"failure\"%");
            }
            else if (result == "success")
            {
                conditions.Add($"(Action NOT LIKE {{{args.Count}}} AND (Details IS NULL OR Details NOT LIKE {{{args.Count + 1}}}))");
                args.Add("%_FAILED%");
                args.Add("%\"_result\":\"failure\"%");
            }
            else if (result == "partial")
            {
                conditions.Add($"(Details IS NOT NULL AND Details LIKE {{{args.Count}}})");
                args.Add("%\"_result\":\"partial\"%");
            }
        }

        return (conditions.Count == 0 ? "1 = 1" : string.Join(" AND ", conditions), args.ToArray());
    }

    /// <summary>
    /// 根据分类获取操作类型列表
    /// </summary>
    private static string[] GetActionsByCategory(string category)
    {
        return category.ToLower() switch
        {
            "权限管理" or "permission" => new[]
            {
                "ROLE_CHANGE", "PERMISSION_DENIED", "FOLDER_PERMISSION_GRANT",
                "FOLDER_PERMISSION_REVOKE", "FOLDER_PERMISSION_UPDATE", "FOLDER_PERMISSION_BATCH"
            },
            "配额管理" or "quota" => new[]
            {
                "QUOTA_UPDATE", "QUOTA_EXCEEDED", "QUOTA_WARNING",
                "QUOTA_RECALCULATE", "USER_QUOTA_UPDATE"
            },
            "认证" or "auth" => new[]
            {
                "USER_LOGIN", "USER_LOGIN_FAILED", "USER_LOGOUT",
                "USER_REGISTER", "TOKEN_REFRESH"
            },
            "文件" or "file" => new[]
            {
                "FILE_UPLOAD", "FILE_DOWNLOAD", "FILE_DELETE", "FILE_RENAME",
                "FILE_MOVE", "FILE_COPY", "FILE_RESTORE", "FILE_PERMANENT_DELETE", "FOLDER_CREATE"
            },
            "分享" or "share" => new[] { "SHARE_CREATE", "SHARE_ACCESS", "SHARE_DELETE" },
            "用户管理" or "user" => new[]
            {
                "USER_CREATE", "USER_UPDATE", "USER_DELETE",
                "USER_DISABLE", "USER_ENABLE", "USER_QUOTA_UPDATE"
            },
            "设置" or "setting" => new[]
            {
                "SETTING_UPDATE", "SYSTEM_SETTING_UPDATE", "USER_PREFERENCE_UPDATE"
            },
            "系统" or "system" => new[]
            {
                "AUDIT_CLEANUP", "AUDIT_EXPORT", "MAINTENANCE_MODE_ON", "MAINTENANCE_MODE_OFF"
            },
            _ => Array.Empty<string>()
        };
    }
}

/// <summary>
/// 按操作类型统计投影
/// </summary>
[Projection]
public partial class ActionCountProjection
{
    public string Action { get; set; } = "";

    public long Count { get; set; }
}

/// <summary>
/// 按实体类型统计投影
/// </summary>
[Projection]
public partial class EntityTypeCountProjection
{
    public string EntityType { get; set; } = "";

    public long Count { get; set; }
}
