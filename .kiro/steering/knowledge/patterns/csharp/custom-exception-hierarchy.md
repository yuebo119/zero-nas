---
title: "自定义异常体系 - 基类携带 ErrorCode + StatusCode 的领域异常"
category: "patterns"
tags: ["异常处理", "领域异常", "ErrorCode", "中间件", "本地化"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
自定义异常体系（Custom Exception Hierarchy）

## 适用场景
需要统一错误码、HTTP 状态码和本地化错误消息的 Web API 项目。异常基类携带结构化信息，全局中间件统一转换为 API 响应。

## 实现方式
1. 定义 `NexusException` 基类，包含 `ErrorCode`、`StatusCode`、`Details`
2. 各业务模块继承基类（如 `FileItemNotFoundException`、`QuotaExceededException`）
3. `ErrorCodes` 静态类集中定义所有错误码常量
4. `ErrorMiddleware` 通过 pattern matching 映射异常到 HTTP 响应
5. 使用 `IStringLocalizer` 实现错误消息国际化

## 代码
```csharp
public class NexusException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }
    public object? Details { get; }
    public NexusException(string errorCode, string message,
        int statusCode = 500, object? details = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
        Details = details;
    }
}
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（NexusException.cs + ErrorMiddleware.cs + ErrorCodes.cs）
