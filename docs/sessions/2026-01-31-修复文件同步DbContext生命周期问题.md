# 修复文件同步 DbContext 生命周期问题

## 日期
2026-01-31

## 问题描述

### 问题 1：EntityFrameworkCore 编译错误
用户报告编译错误：
```
Nexus.Core net10.0 失败，出现 1 错误
D:\dev\ai\kiro\zero-nas\backend\src\Nexus.Core\Services\FileService.cs(4,17): 
error CS0234: 命名空间"Microsoft"中不存在类型或命名空间名"EntityFrameworkCore"(是否缺少程序集引用?)
```

### 问题 2：文件同步 DbContext 生命周期错误
用户报告文件同步功能失败：
```
同步失败: Cannot access a disposed context instance. A common cause of this error is disposing a context instance that was resolved from dependency injection and then later trying to use the same context instance elsewhere in your application.
```

## 执行的操作

### 问题 1 排查
1. 检查 `Nexus.Core.csproj` 项目文件
2. 检查 `FileService.cs` 的 using 语句
3. 执行 `dotnet build` 验证

结果：编译成功，错误可能是 IDE 缓存导致的误报。

### 问题 2 修复
分析发现 `FileSyncService.StartSyncAsync` 方法中使用 `Task.Run` 启动后台任务：
```csharp
_ = Task.Run(async () => await ExecuteSyncAsync(taskState));
```

问题是后台任务依赖的 `_fileRepository`、`_settingsService` 等服务是 Scoped 生命周期的，当 HTTP 请求结束后 DbContext 被释放。

**解决方案**：使用 `IServiceScopeFactory` 在后台任务中创建新的作用域。

修改 `FileSyncService.cs`：

1. 添加 `IServiceScopeFactory` 依赖注入
2. 修改后台任务启动方式：
```csharp
_ = Task.Run(async () =>
{
    using var scope = _serviceScopeFactory.CreateScope();
    var fileRepository = scope.ServiceProvider.GetRequiredService<IFileRepository>();
    var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
    await ExecuteSyncAsync(taskState, fileRepository, settingsService);
});
```
3. 修改相关方法签名，接受注入的服务参数

## 最终结果

编译成功，所有项目通过：
- Nexus.Shared ✓
- Nexus.Core ✓
- Nexus.Infrastructure ✓
- Nexus.API ✓
- Nexus.Tests.Unit ✓

## 补充说明

用户确认了系统设计理念：文件管理的所有操作（上传、复制、移动、删除等）都是直接操作用户指定根目录下的真实物理文件，这是 Nexus NAS 的核心设计特点——**基于操作系统的文件操作**。

## 涉及文件
- `backend/src/Nexus.Core/Services/FileSyncService.cs`
