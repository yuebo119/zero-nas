---
inclusion: manual
title: "异步方法 CancellationToken 传递规范 - 确保异步操作可取消"
category: "code-standards"
tags: ["async", "CancellationToken", "ConfigureAwait", "异步编程", "取消令牌"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 违规类型

异步方法未传递 `CancellationToken` 参数，或库代码未使用 `ConfigureAwait(false)`，导致异步操作无法被取消或可能产生死锁。

## 错误示例

```csharp
// ❌ 缺少 CancellationToken
public async Task<Post> GetPostAsync(string name)
{
    return await _repository.FindByNameAsync(name);
}

// ❌ 使用 .Result 阻塞异步调用
var data = GetDataAsync().Result;
```

## 正确示例

```csharp
// ✅ 传递 CancellationToken，参数命名为 ct
public async Task<Post?> GetPostAsync(string name, CancellationToken ct)
{
    return await _repository
        .FindByNameAsync(name, ct)
        .ConfigureAwait(false);
}

// ✅ 异常处理中允许取消传播
catch (OperationCanceledException) when (ct.IsCancellationRequested)
{
    throw;
}
```

## 适用编程语言

C# / .NET（ASP.NET Core、库代码、后台服务）

## 适用场景

所有异步方法，特别是数据库查询、HTTP 请求、文件 I/O 等可能长时间运行的操作。后台服务（BackgroundService）中尤为重要，确保应用关闭时能优雅停止。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
