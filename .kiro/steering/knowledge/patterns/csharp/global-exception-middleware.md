---
inclusion: manual
title: "全局异常中间件 - 领域异常到 RFC 7807 Problem Details 的统一映射"
category: "patterns"
tags: ["middleware", "exception-handling", "problem-details", "RFC7807", "异常映射", "pattern-matching"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 模式名称

全局异常处理中间件 — 在 ASP.NET Core 中间件管道中统一捕获领域异常，通过 pattern matching 映射到 HTTP 状态码和 RFC 7807 Problem Details 响应。

## 适用场景

API 项目需要统一的错误响应格式，避免在每个端点中重复 try-catch。领域层抛出语义化异常（如 `NotFoundException`、`ConflictException`），中间件负责转换为 HTTP 响应。

## 实现方式

1. 定义 `FlavorException` 基类，所有领域异常继承自它
2. 中间件 `catch(FlavorException)` 捕获领域异常，`catch(Exception)` 兜底未知异常
3. 使用 C# switch expression 将异常类型映射到 `(HttpStatusCode, ErrorType)` 元组
4. 构造 `ProblemDetails` 对象返回 `application/problem+json`
5. 未知异常隐藏内部细节，仅返回通用错误信息

## 代码

```csharp
var (statusCode, type) = exception switch
{
    ExtensionNotFoundException => (HttpStatusCode.NotFound, "not-found"),
    ConcurrencyConflictException => (HttpStatusCode.Conflict, "conflict"),
    ValidationException => (HttpStatusCode.BadRequest, "validation"),
    AuthorizationException => (HttpStatusCode.Forbidden, "forbidden"),
    _ => (HttpStatusCode.InternalServerError, "unknown")
};

var problemDetails = new ProblemDetails
{
    Type = $"https://flavor.io/errors/{type}",
    Title = GetTitle(exception),
    Status = (int)statusCode,
    Detail = exception.Message,
    Instance = context.Request.Path
};
```

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
