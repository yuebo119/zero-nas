# 修复 DownloadTasks 表不存在错误

## 日期
2026-02-02 12:10

## 用户问题
后端启动后访问下载中心报错：
```
SQLite Error 1: 'no such table: DownloadTasks'
```

## 问题分析
之前通过 PowerShell 执行的迁移脚本由于 SQLite 库依赖问题没有成功创建表。

## 解决方案
在 `Program.cs` 的数据库初始化部分添加自动迁移代码，在应用启动时自动检查并创建 `DownloadTasks` 表：

```csharp
// 手动迁移：创建 DownloadTasks 表（如果不存在）
try
{
    var connection = dbContext.Database.GetDbConnection();
    if (connection.State != System.Data.ConnectionState.Open)
        await connection.OpenAsync();
    
    using var checkCommand = connection.CreateCommand();
    checkCommand.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='DownloadTasks'";
    var tableExists = Convert.ToInt32(await checkCommand.ExecuteScalarAsync()) > 0;
    
    if (!tableExists)
    {
        using var createCommand = connection.CreateCommand();
        createCommand.CommandText = @"
            CREATE TABLE DownloadTasks (
                Id TEXT PRIMARY KEY NOT NULL,
                Name TEXT NOT NULL,
                Url TEXT NOT NULL,
                Type INTEGER NOT NULL DEFAULT 0,
                Status INTEGER NOT NULL DEFAULT 0,
                TotalSize INTEGER NOT NULL DEFAULT 0,
                DownloadedSize INTEGER NOT NULL DEFAULT 0,
                SavePath TEXT NOT NULL,
                ErrorMessage TEXT,
                Seeds INTEGER,
                Peers INTEGER,
                Ratio REAL,
                OwnerId TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                CompletedAt TEXT,
                UpdatedAt TEXT NOT NULL,
                FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
            );
            CREATE INDEX IX_DownloadTasks_OwnerId ON DownloadTasks(OwnerId);
            CREATE INDEX IX_DownloadTasks_Status ON DownloadTasks(Status);
            CREATE INDEX IX_DownloadTasks_CreatedAt ON DownloadTasks(CreatedAt);
        ";
        await createCommand.ExecuteNonQueryAsync();
        Log.Information("数据库迁移：创建 DownloadTasks 表");
    }
}
catch (Exception ex)
{
    Log.Warning(ex, "检查/创建 DownloadTasks 表时出错");
}
```

## 修改的文件
- `backend/src/Nexus.API/Program.cs` - 添加 DownloadTasks 表自动迁移代码

## 最终结果
重启后端服务后，应用会自动检查并创建 `DownloadTasks` 表，下载中心功能可以正常使用。
