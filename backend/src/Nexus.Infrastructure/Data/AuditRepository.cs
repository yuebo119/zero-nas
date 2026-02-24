using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 审计日志仓储实现
/// 提供审计日志的数据访问功能
/// </summary>
public class AuditRepository : IAuditRepository
{
    private readonly ISqlSugarClient _db;

    public AuditRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 添加审计日志
    /// </summary>
    public async Task<string> AddAsync(AuditLog auditLog, CancellationToken ct = default)
    {
        await _db.Insertable(auditLog).ExecuteCommandAsync();
        return auditLog.Id;
    }

    /// <summary>
    /// 根据 ID 获取审计日志
    /// </summary>
    public async Task<AuditLog?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        return await _db.Queryable<AuditLog>()
            .Mapper(a => a.User, a => a.UserId, a => a.User.Id)
            .FirstAsync(a => a.Id == id);
    }

    /// <summary>
    /// 查询审计日志
    /// </summary>
    public async Task<(IEnumerable<AuditLog> Items, long TotalCount)> QueryAsync(GetAuditLogsRequest request)
    {
        var query = _db.Queryable<AuditLog>();

        // 应用筛选条件
        query = ApplyFilters(query, request.UserId, request.TargetUserId, request.Action,
            request.ActionCategory, request.EntityType, request.StartTime, request.EndTime,
            request.Search, request.Result);

        // 获取总数
        var totalCount = await query.CountAsync();

        // 分页和排序
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        // 加载用户信息
        await LoadUsersForLogs(items);

        return (items, totalCount);
    }

    /// <summary>
    /// 获取所有日志（用于导出）
    /// </summary>
    public async Task<IEnumerable<AuditLog>> GetAllForExportAsync(ExportAuditLogsRequest request, CancellationToken ct = default)
    {
        var query = _db.Queryable<AuditLog>();

        // 应用筛选条件
        query = ApplyFilters(query, request.UserId, null, request.Action, null,
            request.EntityType, request.StartTime, request.EndTime, null, null);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        await LoadUsersForLogs(items);

        return items;
    }

    /// <summary>
    /// 获取总日志数
    /// </summary>
    public async Task<long> GetTotalCountAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<AuditLog>().CountAsync();
    }

    /// <summary>
    /// 获取指定时间范围内的日志数
    /// </summary>
    public async Task<long> GetCountByTimeRangeAsync(DateTime startTime, DateTime endTime, CancellationToken ct = default)
    {
        return await _db.Queryable<AuditLog>()
            .Where(a => a.CreatedAt >= startTime && a.CreatedAt < endTime)
            .CountAsync();
    }

    /// <summary>
    /// 按操作类型统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetCountByActionAsync()
    {
        var list = await _db.Queryable<AuditLog>()
            .GroupBy(a => a.Action)
            .Select(a => new { Action = a.Action, Count = SqlFunc.AggregateCount(a.Id) })
            .ToListAsync();

        return list.ToDictionary(x => x.Action, x => (long)x.Count);
    }

    /// <summary>
    /// 按实体类型统计
    /// </summary>
    public async Task<Dictionary<string, long>> GetCountByEntityTypeAsync()
    {
        var list = await _db.Queryable<AuditLog>()
            .GroupBy(a => a.EntityType)
            .Select(a => new { EntityType = a.EntityType, Count = SqlFunc.AggregateCount(a.Id) })
            .ToListAsync();

        return list.ToDictionary(x => x.EntityType, x => (long)x.Count);
    }

    /// <summary>
    /// 获取所有不同的操作类型
    /// </summary>
    public async Task<IEnumerable<string>> GetDistinctActionsAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<AuditLog>()
            .Select(a => a.Action)
            .Distinct()
            .ToListAsync();
    }

    /// <summary>
    /// 获取所有不同的实体类型
    /// </summary>
    public async Task<IEnumerable<string>> GetDistinctEntityTypesAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<AuditLog>()
            .Select(a => a.EntityType)
            .Distinct()
            .ToListAsync();
    }

    /// <summary>
    /// 删除指定日期之前的日志
    /// </summary>
    public async Task<long> DeleteBeforeDateAsync(DateTime beforeDate, CancellationToken ct = default)
    {
        return await _db.Deleteable<AuditLog>()
            .Where(a => a.CreatedAt < beforeDate)
            .ExecuteCommandAsync();
    }

    /// <summary>
    /// 批量加载日志的用户信息
    /// </summary>
    private async Task LoadUsersForLogs(List<AuditLog> logs)
    {
        var userIds = logs.Where(l => l.UserId != null).Select(l => l.UserId!).Distinct().ToList();
        if (userIds.Count == 0) return;

        var users = await _db.Queryable<User>()
            .Where(u => userIds.Contains(u.Id))
            .ToListAsync();

        var userDict = users.ToDictionary(u => u.Id);
        foreach (var log in logs)
        {
            if (log.UserId != null && userDict.TryGetValue(log.UserId, out var user))
                log.User = user;
        }
    }

    /// <summary>
    /// 应用筛选条件
    /// </summary>
    private static ISugarQueryable<AuditLog> ApplyFilters(
        ISugarQueryable<AuditLog> query,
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
        // 操作者用户筛选
        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(a => a.UserId == userId);
        }

        // 目标用户筛选（在详情中搜索 targetUserId）
        if (!string.IsNullOrEmpty(targetUserId))
        {
            query = query.Where(a =>
                a.EntityId == targetUserId ||
                (a.Details != null && a.Details.Contains($"\"targetUserId\":\"{targetUserId}\"")));
        }

        // 操作类型筛选
        if (!string.IsNullOrEmpty(action))
        {
            query = query.Where(a => a.Action == action);
        }

        // 操作类型分类筛选
        if (!string.IsNullOrEmpty(actionCategory))
        {
            var categoryActions = GetActionsByCategory(actionCategory);
            if (categoryActions.Length > 0)
            {
                query = query.Where(a => categoryActions.Contains(a.Action));
            }
        }

        // 实体类型筛选
        if (!string.IsNullOrEmpty(entityType))
        {
            query = query.Where(a => a.EntityType == entityType);
        }

        // 时间范围筛选
        if (startTime.HasValue)
        {
            query = query.Where(a => a.CreatedAt >= startTime.Value);
        }

        if (endTime.HasValue)
        {
            query = query.Where(a => a.CreatedAt < endTime.Value);
        }

        // 搜索（在详情中搜索）
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(a =>
                (a.Details != null && a.Details.Contains(search)));
        }

        // 操作结果筛选
        if (!string.IsNullOrEmpty(result))
        {
            if (result == "failure")
            {
                query = query.Where(a =>
                    a.Action.Contains("_FAILED") ||
                    (a.Details != null && a.Details.Contains("\"_result\":\"failure\"")));
            }
            else if (result == "success")
            {
                query = query.Where(a =>
                    !a.Action.Contains("_FAILED") &&
                    (a.Details == null || !a.Details.Contains("\"_result\":\"failure\"")));
            }
            else if (result == "partial")
            {
                query = query.Where(a =>
                    a.Details != null && a.Details.Contains("\"_result\":\"partial\""));
            }
        }

        return query;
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
