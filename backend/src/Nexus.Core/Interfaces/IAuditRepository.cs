using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 审计日志仓储接口
/// 提供审计日志的数据访问功能
/// </summary>
public interface IAuditRepository
{
    /// <summary>
    /// 添加审计日志
    /// </summary>
    /// <param name="auditLog">审计日志实体</param>
    /// <returns>创建的日志 ID</returns>
    Task<string> AddAsync(AuditLog auditLog, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取审计日志
    /// </summary>
    /// <param name="id">日志 ID</param>
    /// <returns>审计日志实体</returns>
    Task<AuditLog?> GetByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 查询审计日志
    /// </summary>
    /// <param name="request">查询请求</param>
    /// <returns>日志列表和总数</returns>
    Task<(IEnumerable<AuditLog> Items, long TotalCount)> QueryAsync(GetAuditLogsRequest request);

    /// <summary>
    /// 获取所有日志（用于导出）
    /// </summary>
    /// <param name="request">导出请求</param>
    /// <returns>日志列表</returns>
    Task<IEnumerable<AuditLog>> GetAllForExportAsync(ExportAuditLogsRequest request, CancellationToken ct = default);
    /// <summary>
    /// 获取总日志数
    /// </summary>
    /// <returns>总数</returns>
    Task<long> GetTotalCountAsync(CancellationToken ct = default);
    /// <summary>
    /// 获取指定时间范围内的日志数
    /// </summary>
    /// <param name="startTime">开始时间</param>
    /// <param name="endTime">结束时间</param>
    /// <returns>日志数</returns>
    Task<long> GetCountByTimeRangeAsync(DateTime startTime, DateTime endTime, CancellationToken ct = default);
    /// <summary>
    /// 按操作类型统计
    /// </summary>
    /// <returns>统计结果</returns>
    Task<Dictionary<string, long>> GetCountByActionAsync();

    /// <summary>
    /// 按实体类型统计
    /// </summary>
    /// <returns>统计结果</returns>
    Task<Dictionary<string, long>> GetCountByEntityTypeAsync();

    /// <summary>
    /// 获取所有不同的操作类型
    /// </summary>
    /// <returns>操作类型列表</returns>
    Task<IEnumerable<string>> GetDistinctActionsAsync(CancellationToken ct = default);
    /// <summary>
    /// 获取所有不同的实体类型
    /// </summary>
    /// <returns>实体类型列表</returns>
    Task<IEnumerable<string>> GetDistinctEntityTypesAsync(CancellationToken ct = default);
    /// <summary>
    /// 删除指定日期之前的日志
    /// </summary>
    /// <param name="beforeDate">截止日期</param>
    /// <returns>删除的日志数量</returns>
    Task<long> DeleteBeforeDateAsync(DateTime beforeDate, CancellationToken ct = default);
}

