---
inclusion: manual
title: "Reconciler 最终一致性模式 - 基于 Channel 工作队列的声明式状态协调"
category: "patterns"
tags: ["reconciler", "eventual-consistency", "channel", "background-service", "指数退避", "状态协调"]
tech_stack: "csharp"
scope: "project"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 模式名称

Reconciler 最终一致性模式 — 借鉴 Kubernetes Controller 的 Reconcile Loop，通过后台工作队列将资源的实际状态调整为期望状态。

## 适用场景

需要异步处理资源状态变更（如生成永久链接、同步搜索索引、定时发布），且允许短暂的状态不一致。适用于读多写少、需要解耦写操作副作用的系统。

## 实现方式

1. `IReconciler<T>` 接口定义协调逻辑，返回 `ReconcileResult`（成功/重试/延迟重试）
2. `ReconcilerManager` 继承 `BackgroundService`，为每个 GVK 维护一个 `Channel<ReconcileRequest>` 工作队列
3. 资源变更时通过 `Enqueue` 入队，工作线程消费并调用对应 Reconciler
4. 失败时使用指数退避重试（1s → 2s → 4s → ... → 5min 上限）
5. 使用 `ConcurrentDictionary` 跟踪重试计数，成功后重置

## 代码

```csharp
// Reconciler 接口
public interface IReconciler<in T> where T : class
{
    Task<ReconcileResult> Reconcile(T resource, CancellationToken ct);
}

// 结果类型：静态工厂方法
public record ReconcileResult
{
    public bool Requeue { get; init; }
    public TimeSpan? RequeueAfter { get; init; }
    public static ReconcileResult Success() => new();
    public static ReconcileResult Retry() => new() { Requeue = true };
    public static ReconcileResult RetryAfter(TimeSpan delay)
        => new() { Requeue = true, RequeueAfter = delay };
}
```

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
