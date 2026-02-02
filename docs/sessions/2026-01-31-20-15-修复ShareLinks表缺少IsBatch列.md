# 2026-01-31 20:15 修复 ShareLinks 表缺少 IsBatch 列

## 用户问题
后端报错：
```
SQLite Error 1: 'no such column: s.IsBatch'
```

## 问题原因
在之前的多文件分享功能中，给 `ShareLink` 实体添加了 `IsBatch` 字段，但数据库表中没有对应的列。

## 解决过程

### 第一次尝试：PowerShell 直接执行 SQL
尝试使用 PowerShell 加载 Microsoft.Data.Sqlite.dll 执行 SQL，但由于 DLL 版本路径问题失败。

### 最终解决方案：在 Program.cs 中添加自动迁移
在 `backend/src/Nexus.API/Program.cs` 的数据库初始化部分添加自动迁移逻辑：

```csharp
// 手动迁移：添加 ShareLinks.IsBatch 列（如果不存在）
try
{
    var connection = dbContext.Database.GetDbConnection();
    await connection.OpenAsync();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('ShareLinks') WHERE name='IsBatch'";
    var result = await command.ExecuteScalarAsync();
    if (Convert.ToInt32(result) == 0)
    {
        using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = "ALTER TABLE ShareLinks ADD COLUMN IsBatch INTEGER NOT NULL DEFAULT 0";
        await alterCommand.ExecuteNonQueryAsync();
        Log.Information("数据库迁移：添加 ShareLinks.IsBatch 列");
    }
}
catch (Exception ex)
{
    Log.Warning(ex, "检查/添加 IsBatch 列时出错（可能列已存在）");
}
```

## 修改文件
- `backend/src/Nexus.API/Program.cs` - 添加自动迁移逻辑

## 最终结果
- ✅ 编译成功（0 个警告，0 个错误）
- ✅ 启动时自动检查并添加 `IsBatch` 列
- ✅ 重启后端服务后问题解决
