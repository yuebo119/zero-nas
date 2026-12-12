---
inclusion: fileMatch
fileMatchPattern: "**/Log*,**/log*,**/*Logger*,**/*Audit*"
---

# 日志规范

## 日志级别

| 级别 | 使用场景 | 保留期 |
|------|----------|--------|
| Verbose | 最详细的调试信息 | 7天 |
| Debug | 调试信息 | 14天 |
| Information | 正常操作记录 | 30天 |
| Warning | 警告信息 | 90天 |
| Error | 错误信息 | 1年 |
| Fatal | 致命错误 | 永久 |

## 结构化日志格式

```json
{
  "timestamp": "2025-01-29T10:30:00.1234567Z",
  "level": "Information",
  "message": "User logged in successfully",
  "traceId": "abc123def456",
  "source": "Nexus.API.Controllers.AuthController",
  "userId": "usr_xxx",
  "operation": "USER_LOGIN",
  "duration": 150,
  "details": {
    "username": "alice",
    "ipAddress": "192.168.1.100"
  }
}
```

## 审计操作代码

| 操作代码 | 说明 |
|----------|------|
| `USER_LOGIN` | 用户登录 |
| `USER_LOGOUT` | 用户登出 |
| `FILE_UPLOAD` | 上传文件 |
| `FILE_DOWNLOAD` | 下载文件 |
| `FILE_DELETE` | 删除文件 |
| `FILE_MOVE` | 移动文件 |
| `FILE_SHARE` | 分享文件 |
| `PERMISSION_CHANGE` | 权限变更 |

## 后端实现 (Serilog)

```csharp
// 配置
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Environment", "Production")
    .WriteTo.Console()
    .WriteTo.File("logs/nexus-.log", rollingInterval: RollingInterval.Day)
    .WriteTo.File("logs/nexus-audit-.json", 
        formatter: new JsonFormatter(),
        restrictedToMinimumLevel: LogEventLevel.Information)
    .CreateLogger();

// 使用结构化参数
_logger.LogInformation(
    "File uploaded: {FileName} ({FileSize} bytes) by {UserId}",
    file.Name, file.Size, userId);

// ❌ 避免字符串拼接
// _logger.LogInformation($"File uploaded: {file.Name}");
```

## 审计日志服务

```csharp
public interface IAuditLogger
{
    void LogUserLogin(string username, bool success, string ipAddress);
    void LogFileUpload(string userId, FileItem file, string ipAddress);
    void LogFileDownload(string userId, string fileId, string ipAddress);
    void LogFileDelete(string userId, FileItem file, string ipAddress);
    void LogPermissionDenied(string userId, string operation, string resource);
}
```

## 前端日志

```typescript
// API 调用日志
export function logApiCall(
  method: string,
  url: string,
  duration: number,
  status: number,
  error?: Error
) {
  const logData = { operation: 'API_CALL', method, url, duration, status };
  
  if (error) {
    logger.error('API call failed', { ...logData, error: error.message });
  } else if (duration > 2000) {
    logger.warn('Slow API call', logData);
  } else {
    logger.debug('API call', logData);
  }
}

// 用户行为日志
export function logUserAction(action: string, details?: Record<string, any>) {
  logger.info('User action', {
    operation: action,
    userId: getCurrentUserId(),
    details,
  });
}
```

## 性能阈值告警

| 操作类型 | 警告阈值 | 严重阈值 |
|----------|----------|----------|
| API 响应 | > 500ms | > 2000ms |
| 数据库查询 | > 100ms | > 500ms |
| 文件上传 | > 5s | > 30s |
| AI 处理 | > 30s | > 2min |

详细规范参考：`docs/09-日志规范.md`
