---
inclusion: manual
title: "乐观并发控制 - 基于版本号递增的资源更新冲突检测"
category: "best-practices"
tags: ["optimistic-concurrency", "version", "conflict-detection", "并发控制", "版本号"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 实践名称

乐观并发控制（Optimistic Concurrency Control）— 通过资源版本号（ResourceVersion）检测并发更新冲突，避免悲观锁的性能开销。

## 适用场景

读多写少的系统（如 CMS、博客），多个客户端可能同时编辑同一资源。需要在不使用数据库锁的情况下检测并发冲突。

## 实现方式

1. 每个资源包含 `Version` 字段（long 类型），创建时设为 1
2. 更新时客户端提交当前持有的版本号
3. 服务端比较提交版本与数据库版本，不匹配则抛出 `ConcurrencyConflictException`
4. 匹配则执行更新并自动递增版本号（`Version++`）
5. 异常中间件将 `ConcurrencyConflictException` 映射为 HTTP 409 Conflict

## 代码

```csharp
if (existing.ResourceVersion != ext.Metadata.Version)
{
    throw new ConcurrencyConflictException(
        ext.Metadata.Name,
        ext.Metadata.Version,    // 客户端期望版本
        existing.ResourceVersion // 数据库实际版本
    );
}
ext.Metadata.Version++; // 自动递增
```

## 收益说明

无需数据库级别的行锁或表锁，读操作零开销。冲突时返回明确的错误信息（期望版本 vs 实际版本），客户端可据此决定重试或合并策略。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
