---
name: error-handling
description: 错误处理、结构化日志与可观测性最佳实践。当用户设计异常处理策略、配置日志系统、实现全局错误中间件、处理前端错误边界或讨论应用监控时自动调用。覆盖 Serilog（后端）和 React Error Boundary（前端）。
---

# 错误处理与可观测性最佳实践

> 后端：Serilog + ASP.NET Core | 前端：React Error Boundary + toast

## 1. 后端异常体系

### 异常层次

```csharp
/// <summary>业务异常基类（返回 4xx）</summary>
public class BusinessException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>资源不存在（404）</summary>
public class NotFoundException(string resource, object id)
    : BusinessException($"{resource} [{id}] 不存在", 404);

/// <summary>权限不足（403）</summary>
public class ForbiddenException(string message = "权限不足")
    : BusinessException(message, 403);

/// <summary>业务冲突（409）</summary>
public class ConflictException(string message)
    : BusinessException(message, 409);

/// <summary>验证失败（422）</summary>
public class ValidationException : BusinessException
{
    public Dictionary<string, string[]> Errors { get; }
    public ValidationException(Dictionary<string, string[]> errors)
        : base("验证失败", 422) => Errors = errors;
}
```

### 全局异常处理中间件

```csharp
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

        var (statusCode, title, errors) = exception switch
        {
            ValidationException ve => (ve.StatusCode, ve.Message, ve.Errors),
            BusinessException be => (be.StatusCode, be.Message, null as Dictionary<string, string[]>),
            _ => (500, "服务器内部错误", null)
        };

        // 仅记录 5xx 为 Error 级别
        if (statusCode >= 500)
            logger.LogError(exception, "未处理异常: {Path}", context.Request.Path);
        else
            logger.LogWarning("业务异常 {StatusCode}: {Message} [{Path}]",
                statusCode, exception?.Message, context.Request.Path);

        context.Response.StatusCode = statusCode;
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Instance = context.Request.Path
        };

        if (errors is not null)
            problemDetails.Extensions["errors"] = errors;

        // 生产环境不暴露内部异常详情
        if (context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
            problemDetails.Detail = exception?.ToString();

        await context.Response.WriteAsJsonAsync(problemDetails);
    });
});
```

### 服务层使用

```csharp
public class UserService(IRepository<User> repo) : IUserService
{
    public async Task<User> GetByIdAsync(long id)
    {
        return await repo.GetByIdAsync(id)
            ?? throw new NotFoundException("用户", id);
    }

    public async Task<long> CreateAsync(CreateUserRequest request)
    {
        var exists = await repo.GetListAsync(u => u.Email == request.Email);
        if (exists.Count > 0)
            throw new ConflictException("邮箱已被注册");

        var user = new User { /* ... */ };
        return await repo.InsertAsync(user);
    }
}
```

## 2. 结构化日志（Serilog）

### 配置

```csharp
builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithEnvironmentName()
    .WriteTo.Console(new JsonFormatter()) // 生产用 JSON 格式
);

// 请求日志
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("UserId",
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
    };
});
```

### appsettings.json

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning",
        "System": "Warning"
      }
    },
    "WriteTo": [
      { "Name": "Console" },
      {
        "Name": "File",
        "Args": {
          "path": "logs/app-.log",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 30
        }
      }
    ]
  }
}
```

### 日志级别规范

| 级别 | 用途 | 示例 | 生产输出 |
|------|------|------|---------|
| Error | 需人工介入 | 数据库连接失败、未处理异常 | 是 |
| Warning | 可自动恢复 | 限流触发、降级到缓存 | 是 |
| Information | 关键业务事件 | 用户注册、订单创建 | 是（最低级别） |
| Debug | 调试详情 | SQL 语句、请求详情 | 否 |

### 日志编写规范

```csharp
// ✅ 结构化参数（Serilog 自动索引）
Log.Information("用户 {UserId} 创建了订单 {OrderId}，金额 {Amount}",
    userId, orderId, amount);

// ✅ 包含上下文的异常日志
Log.Error(exception, "处理订单 {OrderId} 失败", orderId);

// ❌ 字符串插值（无法结构化查询）
Log.Information($"用户 {userId} 创建了订单 {orderId}");

// ❌ 敏感数据入日志
Log.Information("用户登录 密码: {Password}", password);
```

## 3. 前端错误处理

### Error Boundary

```tsx
// app/error.tsx — 路由级错误边界
"use client";

import { useEffect } from "react";
import { AlertCircle } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";

export default function Error({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  useEffect(() => {
    // 上报错误到监控服务
    console.error("页面错误:", error);
  }, [error]);

  return (
    <div className="flex min-h-[400px] items-center justify-center p-6">
      <Alert variant="destructive" className="max-w-lg">
        <AlertCircle className="h-4 w-4" />
        <AlertTitle>出错了</AlertTitle>
        <AlertDescription className="mt-2">
          {error.message || "页面加载时出现了问题"}
        </AlertDescription>
        <Button variant="outline" size="sm" className="mt-4" onClick={reset}>
          重试
        </Button>
      </Alert>
    </div>
  );
}
```

### API 错误处理

```typescript
// lib/api.ts — 统一错误处理
class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public errors?: Record<string, string[]>
  ) {
    super(message);
    this.name = "ApiError";
  }
}

async function handleResponse<T>(res: Response): Promise<T> {
  if (!res.ok) {
    const body = await res.json().catch(() => ({}));
    throw new ApiError(
      res.status,
      body.title || body.message || `HTTP ${res.status}`,
      body.errors
    );
  }
  return res.json();
}

// 组件中使用
const { data, error } = useQuery({
  queryKey: ["users"],
  queryFn: () => api.get<User[]>("/api/users"),
  retry: (failureCount, error) => {
    if (error instanceof ApiError && error.status < 500) return false; // 4xx 不重试
    return failureCount < 3; // 5xx 重试 3 次
  },
});
```

### Toast 通知策略

```typescript
import { toast } from "sonner";

// 成功操作
toast.success("保存成功");

// 已知业务错误 — 用户可操作
toast.error("邮箱已被注册，请更换邮箱");

// 网络/服务错误 — 提供重试
toast.error("网络请求失败", {
  action: { label: "重试", onClick: () => refetch() },
});

// 异步操作 — 自动跟踪状态
toast.promise(saveData(), {
  loading: "正在保存...",
  success: "保存成功",
  error: (err) => err.message || "保存失败",
});
```

## 4. 健康检查

```csharp
// 应用健康检查端点
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy())
    .AddNpgSql(connectionString, name: "database")
    .AddUrlGroup(new Uri("https://external-api.com/health"), name: "external-api");

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                duration = e.Value.Duration.TotalMilliseconds
            })
        });
    }
});
```

## 错误处理决策表

| 错误类型 | 后端处理 | 前端处理 |
|----------|---------|---------|
| 输入验证失败 | 422 + errors 字段 | 表单字段级错误提示 |
| 资源不存在 | 404 | 重定向到 404 页面 |
| 权限不足 | 403 | toast + 重定向到首页 |
| 业务冲突 | 409 | toast 提示具体原因 |
| 限流 | 429 | toast + 延迟重试 |
| 服务端异常 | 500 + 日志 | Error Boundary + 重试按钮 |
| 网络超时 | — | toast + 自动重试（TanStack Query） |
