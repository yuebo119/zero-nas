---
title: "Query Key 工厂函数 - TanStack Query 缓存键的类型安全管理"
category: "best-practices"
tags: ["TanStack Query", "Query Key", "缓存", "类型安全", "工厂函数"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
Query Key 工厂函数

## 适用场景
使用 TanStack Query 的项目中，需要统一管理缓存键，确保 `invalidateQueries` 和 `queryKey` 一致性。

## 实现方式
1. 定义 `queryKeys` 对象，按功能模块分组
2. 每个模块提供 `all`（基础键）、`list`（列表键）、`detail`（详情键）等工厂方法
3. 使用 `as const` 确保类型推断精确
4. 列表键支持传入 filters 参数实现细粒度缓存
5. `invalidateQueries({ queryKey: queryKeys.files.all })` 可批量失效

## 代码
```typescript
export const queryKeys = {
  files: {
    all: ["files"] as const,
    list: (folderId?: string | null, filters?: Record<string, unknown>) =>
      [...queryKeys.files.all, "list", folderId, filters] as const,
    detail: (id: string) => [...queryKeys.files.all, id] as const,
    search: (query: string) =>
      [...queryKeys.files.all, "search", query] as const,
  },
};
```

## 收益说明
类型安全的缓存键管理，避免字符串拼写错误，支持层级失效（失效 `all` 自动失效所有子键）。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（QueryProvider.tsx）
