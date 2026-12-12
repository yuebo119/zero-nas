---
inclusion: fileMatch
fileMatchPattern: "**/*.cs,**/*.csproj,**/backend/**"
---

# .NET 后端开发规范

## 项目命名空间

```
Nexus.API          # API 入口层
Nexus.Core         # 核心业务层
Nexus.Infrastructure # 基础设施层
Nexus.Shared       # 共享库
```

## 代码组织规范

### 服务类结构

```csharp
namespace Nexus.Core.Services
{
    /// <summary>
    /// 服务描述
    /// </summary>
    public class XxxService : IXxxService
    {
        #region Fields
        private readonly IXxxRepository _repository;
        private readonly ILogger<XxxService> _logger;
        #endregion
        
        #region Constructor
        public XxxService(IXxxRepository repository, ILogger<XxxService> logger)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }
        #endregion
        
        #region Public Methods
        // 公共方法
        #endregion
        
        #region Private Methods
        // 私有方法
        #endregion
    }
}
```

### 命名规范

| 类型 | 规范 | 示例 |
|------|------|------|
| 类名 | PascalCase | `FileService` |
| 接口 | I + PascalCase | `IFileRepository` |
| 方法 | PascalCase + Async | `GetFileAsync` |
| 私有字段 | _camelCase | `_fileRepository` |
| 常量 | PascalCase | `MaxFileSize` |
| 参数 | camelCase | `fileName` |

## 异步编程规范

```csharp
// ✅ 正确：使用 async/await
public async Task<FileDto> GetFileAsync(string id, CancellationToken ct)
{
    return await _repository.GetByIdAsync(id, ct);
}

// ✅ 正确：并行处理时控制并发
public async Task ProcessFilesAsync(List<string> ids)
{
    var semaphore = new SemaphoreSlim(10);
    var tasks = ids.Select(async id =>
    {
        await semaphore.WaitAsync();
        try { await ProcessFileAsync(id); }
        finally { semaphore.Release(); }
    });
    await Task.WhenAll(tasks);
}

// ❌ 错误：避免 async void
// public async void ProcessFile(string id) { }

// ❌ 错误：避免 .Result 或 .Wait()
// var result = GetFileAsync(id).Result;
```

## 错误处理

使用项目定义的异常类和错误码：

```csharp
// 抛出业务异常
throw new NexusException(
    ErrorCodes.FILE_NOT_FOUND,
    "文件不存在",
    StatusCodes.Status404NotFound,
    new { fileId = id }
);

// 错误码定义在 docs/08-错误码规范.md
```

## 日志规范

使用 Serilog 结构化日志：

```csharp
// ✅ 使用结构化参数
_logger.LogInformation("File uploaded: {FileName} ({FileSize} bytes) by {UserId}",
    file.Name, file.Size, userId);

// ❌ 避免字符串拼接
// _logger.LogInformation($"File uploaded: {file.Name}");
```

## 文件操作特殊规范

本项目使用 OS 原生文件操作，参考 `docs/02-设计方案文档.md` 第8节：

```csharp
// 虚拟路径 → 物理路径转换
var physicalPath = PathHelper.ToPhysicalPath(virtualPath, userId);

// 删除文件进系统回收站
await _recycledStorage.MoveToRecycleBinAsync(physicalPath);

// 大文件使用流式处理
await _streamingService.CopyLargeFileAsync(source, dest, progress);
```

## API 响应格式

```json
{
  "success": true,
  "data": { },
  "message": "操作成功",
  "timestamp": "2025-01-29T10:30:00Z"
}
```
