---
title: "中间件管道模式 - 审计 + 权限 + 异常处理的有序管道"
category: "patterns"
tags: ["中间件", "管道模式", "审计", "权限", "异常处理", "扩展方法"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
中间件管道模式（Middleware Pipeline Pattern）

## 适用场景
Web API 需要多层横切关注点（异常处理、审计日志、权限验证）时，通过中间件管道有序组合，每层职责单一。

## 实现方式
1. 每个中间件一个类 + 一个扩展方法（如 `UseErrorHandling()`）
2. 管道顺序：异常处理（最外层）→ 压缩 → 缓存 → 认证 → 审计 → 权限
3. 权限中间件使用路径-权限映射字典，区分读/写操作
4. 审计中间件根据路径和方法自动解析操作类型
5. 异常中间件根据状态码分级记录日志（500→Error, 400→Warning）

## 代码
```csharp
// Program.cs 中间件注册顺序
app.UseErrorHandling();      // 最外层：捕获所有异常
app.UseResponseCompression();
app.UseAuthentication();
app.UseAuthorization();
app.UseAuditLogging();       // 认证后：记录用户操作
app.UsePermissionValidation(); // 审计后：检查功能权限
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（ErrorMiddleware.cs + AuditMiddleware.cs + PermissionMiddleware.cs）
