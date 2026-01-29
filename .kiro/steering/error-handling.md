---
inclusion: fileMatch
fileMatchPattern: "**/*Error*,**/*Exception*,**/Middleware/**"
---

# 错误处理规范

## 错误响应结构

```json
{
  "success": false,
  "error": {
    "code": "ERR_FILE_NOT_FOUND",
    "message": "文件不存在",
    "details": { "fileId": "xxx" },
    "suggestion": "请检查文件ID是否正确"
  },
  "timestamp": "2025-01-29T10:30:00Z",
  "traceId": "abc123def456"
}
```

## 错误码命名规范

格式：`{模块}_{错误类型}_{描述}`

示例：`AUTH_INVALID_CREDENTIALS`, `FILE_UPLOAD_FAILED`

## 常用错误码速查

### 认证错误 (AUTH_xxx)

| 错误码 | HTTP | 前端提示 |
|--------|------|----------|
| `AUTH_INVALID_CREDENTIALS` | 401 | 用户名或密码错误 |
| `AUTH_TOKEN_EXPIRED` | 401 | 登录已过期，请重新登录 |
| `AUTH_ACCOUNT_LOCKED` | 403 | 账号已锁定，请15分钟后重试 |
| `AUTH_INSUFFICIENT_PERMISSIONS` | 403 | 您没有执行此操作的权限 |

### 文件错误 (FILE_xxx)

| 错误码 | HTTP | 前端提示 |
|--------|------|----------|
| `FILE_NOT_FOUND` | 404 | 文件不存在或已被删除 |
| `FILE_TOO_LARGE` | 413 | 文件超过大小限制(最大1GB) |
| `FILE_TYPE_NOT_ALLOWED` | 415 | 不支持的文件类型 |
| `STORAGE_QUOTA_EXCEEDED` | 413 | 存储空间不足 |

### 系统错误 (SYS_xxx)

| 错误码 | HTTP | 前端提示 |
|--------|------|----------|
| `SYS_INTERNAL_ERROR` | 500 | 系统繁忙，请稍后重试 |
| `SYS_RATE_LIMIT` | 429 | 操作过于频繁，请稍后重试 |
| `SYS_MAINTENANCE` | 503 | 系统维护中 |

## 后端实现

```csharp
// 错误码常量
public static class ErrorCodes
{
    public const string AUTH_INVALID_CREDENTIALS = "AUTH_INVALID_CREDENTIALS";
    public const string FILE_NOT_FOUND = "FILE_NOT_FOUND";
    public const string STORAGE_QUOTA_EXCEEDED = "STORAGE_QUOTA_EXCEEDED";
}

// 业务异常类
public class NexusException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }
    public object Details { get; }
    
    public NexusException(string code, string message, 
        int statusCode = 400, object details = null) : base(message)
    {
        ErrorCode = code;
        StatusCode = statusCode;
        Details = details;
    }
}

// 使用示例
throw new NexusException(
    ErrorCodes.FILE_NOT_FOUND,
    "文件不存在",
    StatusCodes.Status404NotFound,
    new { fileId = id }
);
```

## 前端实现

```typescript
// 错误消息映射
export const errorMessages: Record<string, string> = {
  AUTH_INVALID_CREDENTIALS: '用户名或密码错误，请重试',
  FILE_NOT_FOUND: '文件不存在或已被删除',
  STORAGE_QUOTA_EXCEEDED: '存储空间不足，请清理文件',
};

// 错误处理
export function handleApiError(error: ApiError): string {
  const { code } = error;
  
  // 特殊处理
  switch (code) {
    case 'AUTH_TOKEN_EXPIRED':
      refreshTokenOrRedirect();
      return '登录已过期，正在重新登录...';
    case 'STORAGE_QUOTA_EXCEEDED':
      showUpgradeDialog();
      break;
  }
  
  return errorMessages[code] || error.message || '操作失败';
}

// API 拦截器
apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.data?.error) {
      const msg = handleApiError(error.response.data.error);
      toast.error(msg);
    }
    return Promise.reject(error);
  }
);
```

完整错误码定义参考：`docs/08-错误码规范.md`
