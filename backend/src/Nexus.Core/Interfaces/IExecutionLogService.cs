using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 执行日志服务接口
/// 用于记录和查询备份/恢复操作的详细执行日志
/// 需求: 4.1
/// </summary>
public interface IExecutionLogService
{
    /// <summary>
    /// 获取指定任务的执行日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="level">日志级别筛选（可选，null 表示获取所有级别）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>执行日志列表，按时间戳升序排列</returns>
    Task<List<ExecutionLogEntryDto>> GetLogsAsync(
        string taskId, 
        string? level = null, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 分页获取指定任务的执行日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="level">日志级别筛选（可选，null 表示获取所有级别）</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>分页执行日志，按时间戳升序排列</returns>
    Task<PagedResult<ExecutionLogEntryDto>> GetLogsPagedAsync(
        string taskId,
        string? level = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 添加执行日志条目
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="taskType">任务类型（backup/restore）</param>
    /// <param name="level">日志级别（info/warning/error）</param>
    /// <param name="message">日志消息</param>
    /// <param name="details">详细信息（可选，用于错误堆栈等）</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task AddLogAsync(
        string taskId, 
        string taskType,
        string level, 
        string message, 
        string? details = null, 
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 添加信息级别日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="taskType">任务类型（backup/restore）</param>
    /// <param name="message">日志消息</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task AddInfoAsync(
        string taskId, 
        string taskType,
        string message, 
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 添加警告级别日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="taskType">任务类型（backup/restore）</param>
    /// <param name="message">日志消息</param>
    /// <param name="details">详细信息（可选）</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task AddWarningAsync(
        string taskId, 
        string taskType,
        string message, 
        string? details = null,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 添加错误级别日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="taskType">任务类型（backup/restore）</param>
    /// <param name="message">日志消息</param>
    /// <param name="details">详细信息（错误堆栈等）</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task AddErrorAsync(
        string taskId, 
        string taskType,
        string message, 
        string? details = null,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 导出执行日志为文本格式
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>UTF-8 编码的日志文本内容</returns>
    Task<string> ExportLogsAsync(
        string taskId, 
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 删除指定任务的所有日志
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task DeleteLogsAsync(
        string taskId, 
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 获取指定任务的日志统计信息
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>各级别日志数量统计</returns>
    Task<ExecutionLogStatsDto> GetLogStatsAsync(
        string taskId, 
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 执行日志统计 DTO
/// </summary>
public record ExecutionLogStatsDto
{
    /// <summary>
    /// 信息级别日志数量
    /// </summary>
    public int InfoCount { get; init; }
    
    /// <summary>
    /// 警告级别日志数量
    /// </summary>
    public int WarningCount { get; init; }
    
    /// <summary>
    /// 错误级别日志数量
    /// </summary>
    public int ErrorCount { get; init; }
    
    /// <summary>
    /// 总日志数量
    /// </summary>
    public int TotalCount => InfoCount + WarningCount + ErrorCount;
}
