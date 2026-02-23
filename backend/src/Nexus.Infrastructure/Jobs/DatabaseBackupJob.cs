using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// SQLite 数据库自动备份后台任务
/// 每天对 nexus.db 执行 VACUUM INTO 备份，保留最近 7 天的备份文件
/// </summary>
public class DatabaseBackupJob
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseBackupJob> _logger;

    /// <summary>
    /// 保留备份文件的天数
    /// </summary>
    private const int RetentionDays = 7;

    public DatabaseBackupJob(
        IConfiguration configuration,
        ILogger<DatabaseBackupJob> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// 执行数据库备份
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("开始执行 SQLite 数据库备份任务");

        try
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection")
                ?? "Data Source=nexus.db";

            // 从连接字符串提取数据库文件路径
            var dbPath = ExtractDbPath(connectionString);
            if (!File.Exists(dbPath))
            {
                _logger.LogWarning("数据库文件不存在: {Path}，跳过备份", dbPath);
                return;
            }

            // 创建备份目录
            var backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? ".", "backups");
            Directory.CreateDirectory(backupDir);

            // 备份文件名：nexus-2026-02-23.db
            var backupFileName = $"nexus-{DateTime.UtcNow:yyyy-MM-dd}.db";
            var backupPath = Path.Combine(backupDir, backupFileName);

            // 如果今天已经备份过，跳过
            if (File.Exists(backupPath))
            {
                _logger.LogInformation("今天的备份已存在: {Path}，跳过", backupPath);
                return;
            }

            // 使用 VACUUM INTO 进行热备份（不阻塞读写）
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(connectionString);
            await connection.OpenAsync();

            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"VACUUM INTO '{backupPath.Replace("'", "''")}'";
            await cmd.ExecuteNonQueryAsync();

            var backupSize = new FileInfo(backupPath).Length;
            _logger.LogInformation(
                "数据库备份成功: {Path}, 大小: {Size} bytes",
                backupPath, backupSize);

            // 清理过期备份
            await CleanupOldBackupsAsync(backupDir);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SQLite 数据库备份任务执行失败");
            throw;
        }
    }

    /// <summary>
    /// 清理超过保留期限的备份文件
    /// </summary>
    private async Task CleanupOldBackupsAsync(string backupDir)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);
            var deletedCount = 0;

            foreach (var file in Directory.GetFiles(backupDir, "nexus-*.db"))
            {
                var fileInfo = new FileInfo(file);
                if (fileInfo.LastWriteTimeUtc < cutoff)
                {
                    fileInfo.Delete();
                    deletedCount++;
                    _logger.LogDebug("删除过期备份: {Path}", file);
                }
            }

            if (deletedCount > 0)
            {
                _logger.LogInformation("清理了 {Count} 个过期数据库备份", deletedCount);
            }

            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "清理过期数据库备份失败");
        }
    }

    /// <summary>
    /// 从连接字符串提取数据库文件路径
    /// </summary>
    private static string ExtractDbPath(string connectionString)
    {
        // 格式: "Data Source=nexus.db" 或 "Data Source=/path/to/nexus.db"
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (trimmed.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed["Data Source=".Length..].Trim();
            }
        }
        return "nexus.db";
    }
}
