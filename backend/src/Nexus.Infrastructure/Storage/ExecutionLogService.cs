using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;
using System.Runtime.CompilerServices;

namespace Nexus.Infrastructure.Storage;

/// <summary>
/// 执行日志服务实现
/// 使用 SQLite 数据库存储备份/恢复操作的详细执行日志
/// 需求: 4.1
/// </summary>
public class ExecutionLogService : IExecutionLogService
{
    private readonly ILogger<ExecutionLogService> _logger;
    private readonly DataSessionPool<SqliteProvider> _pool;
    
    /// <summary>
    /// 有效的日志级别
    /// </summary>
    private static readonly HashSet<string> ValidLevels =
    [
with(StringComparer.OrdinalIgnoreCase),         "info", "warning", "error"
    ];
    
    /// <summary>
    /// 有效的任务类型
    /// </summary>
    private static readonly HashSet<string> ValidTaskTypes =
    [
with(StringComparer.OrdinalIgnoreCase),         "backup", "restore"
    ];

    public ExecutionLogService(
        ILogger<ExecutionLogService> logger,
        DataSessionPool<SqliteProvider> pool)
    {
        _logger = logger;
        _pool = pool;
        
        // 确保数据库表存在（与原实现一致，构造时同步执行）
        EnsureTableExists();
    }

    /// <inheritdoc />
    public async Task<List<ExecutionLogEntryDto>> GetLogsAsync(
        string taskId, 
        string? level = null, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("获取日志时任务 ID 为空");
            return [];
        }
        
        // 验证日志级别
        if (!string.IsNullOrEmpty(level) && !ValidLevels.Contains(level))
        {
            _logger.LogWarning("无效的日志级别: {Level}", level);
            return [];
        }
        
        List<ExecutionLogEntryDto> logs;
        
        if (string.IsNullOrEmpty(level))
        {
            await using var db = await _pool.RentAsync(cancellationToken);
            logs = await db.QueryAsync<ExecutionLogEntryDto>(
                $"SELECT Id, TaskId, Timestamp, Level, Message, Details FROM ExecutionLogs WHERE TaskId = {taskId} ORDER BY Timestamp ASC");
        }
        else
        {
            await using var db = await _pool.RentAsync(cancellationToken);
            logs = await db.QueryAsync<ExecutionLogEntryDto>(
                $"SELECT Id, TaskId, Timestamp, Level, Message, Details FROM ExecutionLogs WHERE TaskId = {taskId} AND Level = {level.ToLowerInvariant()} ORDER BY Timestamp ASC");
        }
        
        return logs;
    }

    /// <inheritdoc />
    public async Task<PagedResult<ExecutionLogEntryDto>> GetLogsPagedAsync(
        string taskId,
        string? level = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("获取日志时任务 ID 为空");
            return new PagedResult<ExecutionLogEntryDto>([], PaginationDto.Create(page, pageSize, 0));
        }

        // 验证日志级别
        if (!string.IsNullOrEmpty(level) && !ValidLevels.Contains(level))
        {
            _logger.LogWarning("无效的日志级别: {Level}", level);
            return new PagedResult<ExecutionLogEntryDto>([], PaginationDto.Create(page, pageSize, 0));
        }

        await using var db = await _pool.RentAsync(cancellationToken);
        var skip = (page - 1) * pageSize;

        List<ExecutionLogEntryDto> logs;
        int total;
        if (string.IsNullOrEmpty(level))
        {
            total = (int)await db.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM ExecutionLogs WHERE TaskId = {taskId}", false, cancellationToken);
            logs = await db.QueryAsync<ExecutionLogEntryDto>(
                $"SELECT Id, TaskId, Timestamp, Level, Message, Details FROM ExecutionLogs WHERE TaskId = {taskId} ORDER BY Timestamp ASC LIMIT {skip}, {pageSize}");
        }
        else
        {
            var normalizedLevel = level.ToLowerInvariant();
            total = (int)await db.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM ExecutionLogs WHERE TaskId = {taskId} AND Level = {normalizedLevel}", false, cancellationToken);
            logs = await db.QueryAsync<ExecutionLogEntryDto>(
                $"SELECT Id, TaskId, Timestamp, Level, Message, Details FROM ExecutionLogs WHERE TaskId = {taskId} AND Level = {normalizedLevel} ORDER BY Timestamp ASC LIMIT {skip}, {pageSize}");
        }

        return new PagedResult<ExecutionLogEntryDto>(logs, PaginationDto.Create(page, pageSize, total));
    }

    /// <inheritdoc />
    public async Task AddLogAsync(
        string taskId,
        string taskType,
        string level,
        string message,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        // 参数验证
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("添加日志时任务 ID 为空");
            return;
        }
        
        if (string.IsNullOrEmpty(taskType) || !ValidTaskTypes.Contains(taskType))
        {
            _logger.LogWarning("无效的任务类型: {TaskType}", taskType);
            return;
        }
        
        if (string.IsNullOrEmpty(level) || !ValidLevels.Contains(level))
        {
            _logger.LogWarning("无效的日志级别: {Level}", level);
            return;
        }
        
        if (string.IsNullOrEmpty(message))
        {
            _logger.LogWarning("日志消息为空");
            return;
        }
        
        var logEntry = new
        {
            Id = Guid.NewGuid().ToString(),
            TaskId = taskId,
            TaskType = taskType.ToLowerInvariant(),
            Timestamp = DateTime.UtcNow.ToString("O"), // ISO 8601 格式
            Level = level.ToLowerInvariant(),
            Message = message,
            Details = details,
            CreatedAt = DateTime.UtcNow.ToString("O")
        };
        
        await using var db = await _pool.RentAsync(cancellationToken);
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "INSERT INTO ExecutionLogs (Id, TaskId, TaskType, Timestamp, Level, Message, Details, CreatedAt) " +
                "VALUES ({0},{1},{2},{3},{4},{5},{6},{7})",
                logEntry.Id, logEntry.TaskId, logEntry.TaskType, logEntry.Timestamp,
                logEntry.Level, logEntry.Message, logEntry.Details, logEntry.CreatedAt),
            cancellationToken);
        
        _logger.LogDebug(
            "添加执行日志: TaskId={TaskId}, Level={Level}, Message={Message}",
            taskId, level, message);
    }

    /// <inheritdoc />
    public Task AddInfoAsync(
        string taskId, 
        string taskType,
        string message, 
        CancellationToken cancellationToken = default)
    {
        return AddLogAsync(taskId, taskType, "info", message, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task AddWarningAsync(
        string taskId, 
        string taskType,
        string message, 
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        return AddLogAsync(taskId, taskType, "warning", message, details, cancellationToken);
    }

    /// <inheritdoc />
    public Task AddErrorAsync(
        string taskId, 
        string taskType,
        string message, 
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        return AddLogAsync(taskId, taskType, "error", message, details, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> ExportLogsAsync(
        string taskId, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("导出日志时任务 ID 为空");
            return string.Empty;
        }
        
        var logs = await GetLogsAsync(taskId, null, cancellationToken);
        
        if (logs.Count == 0)
        {
            return $"任务 {taskId} 没有执行日志记录。";
        }
        
        var sb = new StringBuilder();
        
        // 添加标题
        sb.AppendLine("========================================");
        sb.AppendLine($"执行日志导出 - 任务 ID: {taskId}");
        sb.AppendLine($"导出时间: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"日志条目数: {logs.Count}");
        sb.AppendLine("========================================");
        sb.AppendLine();
        
        // 添加日志条目
        foreach (var log in logs)
        {
            var levelTag = log.Level.ToUpperInvariant() switch
            {
                "INFO" => "[信息]",
                "WARNING" => "[警告]",
                "ERROR" => "[错误]",
                _ => $"[{log.Level}]"
            };
            
            // 格式化时间戳
            var timestamp = log.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff");
            
            sb.AppendLine($"{timestamp} {levelTag} {log.Message}");
            
            // 如果有详细信息，添加缩进显示
            if (!string.IsNullOrEmpty(log.Details))
            {
                sb.AppendLine("    详细信息:");
                foreach (var line in log.Details.Split('\n'))
                {
                    sb.AppendLine($"    {line.TrimEnd('\r')}");
                }
            }
        }
        
        sb.AppendLine();
        sb.AppendLine("========================================");
        sb.AppendLine("日志导出结束");
        sb.AppendLine("========================================");
        
        return sb.ToString();
    }

    /// <inheritdoc />
    public async Task DeleteLogsAsync(
        string taskId, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            _logger.LogWarning("删除日志时任务 ID 为空");
            return;
        }
        
        await using var db = await _pool.RentAsync(cancellationToken);
        var deletedCount = await db.ExecuteAsync(
            $"DELETE FROM ExecutionLogs WHERE TaskId = {taskId}", cancellationToken);
        
        _logger.LogInformation("删除任务 {TaskId} 的 {Count} 条执行日志", taskId, deletedCount);
    }

    /// <inheritdoc />
    public async Task<ExecutionLogStatsDto> GetLogStatsAsync(
        string taskId, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(taskId))
        {
            return new ExecutionLogStatsDto();
        }
        
        await using var db = await _pool.RentAsync(cancellationToken);
        var results = await db.QueryAsync<LevelCountProjection>(
            $"SELECT Level, COUNT(*) AS Count FROM ExecutionLogs WHERE TaskId = {taskId} GROUP BY Level");
        
        var stats = new ExecutionLogStatsDto
        {
            InfoCount = results.FirstOrDefault(r => r.Level == "info")?.Count ?? 0,
            WarningCount = results.FirstOrDefault(r => r.Level == "warning")?.Count ?? 0,
            ErrorCount = results.FirstOrDefault(r => r.Level == "error")?.Count ?? 0
        };
        
        return stats;
    }

    /// <summary>
    /// 确保数据库表存在
    /// </summary>
    private void EnsureTableExists()
    {
        try
        {
            // DDL 标识符不能走插值参数化，Factory 包装后执行（一次性启动成本）
            var db = _pool.RentAsync().GetAwaiter().GetResult();
            try
            {
            db.ExecuteAsync(FormattableStringFactory.Create(@"
                CREATE TABLE IF NOT EXISTS ExecutionLogs (
                    Id TEXT PRIMARY KEY,
                    TaskId TEXT NOT NULL,
                    TaskType TEXT NOT NULL CHECK (TaskType IN ('backup', 'restore')),
                    Timestamp TEXT NOT NULL,
                    Level TEXT NOT NULL CHECK (Level IN ('info', 'warning', 'error')),
                    Message TEXT NOT NULL,
                    Details TEXT,
                    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
                );
                CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_TaskId ON ExecutionLogs(TaskId);
                CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_TaskId_Level ON ExecutionLogs(TaskId, Level);
                CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_Timestamp ON ExecutionLogs(Timestamp DESC);", [])).GetAwaiter().GetResult();
            }
            finally
            {
                db.DisposeAsync().GetAwaiter().GetResult();
            }
            
            _logger.LogDebug("执行日志表已确保存在");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建执行日志表时发生错误");
            throw;
        }
    }
}

/// <summary>
/// 执行日志按级别统计投影
/// </summary>
[Projection]
public partial class LevelCountProjection
{
    public string Level { get; set; } = "";

    public int Count { get; set; }
}
