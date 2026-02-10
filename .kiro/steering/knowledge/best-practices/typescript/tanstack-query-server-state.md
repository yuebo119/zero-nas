---
inclusion: manual
title: "TanStack Query 服务端状态管理 - 自定义 hooks 封装 API 查询"
category: "best-practices"
tags: ["TanStack-Query", "React-Query", "server-state", "custom-hooks", "staleTime", "queryKey"]
tech_stack: "typescript"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 实践名称

TanStack Query 服务端状态管理 — 通过自定义 hooks 封装 `useQuery`，统一管理 queryKey、staleTime 和 API 调用逻辑。

## 适用场景

前端需要管理来自后端 API 的数据（文章列表、分类、标签等），需要自动缓存、后台刷新、分页支持。TanStack Query 专职管理服务端状态，Zustand 仅管理客户端 UI 状态，两者不重叠。

## 实现方式

1. 每个资源类型创建独立的 hook 文件（如 `usePosts.ts`、`useCategories.ts`）
2. hook 内部构造 queryKey（包含分页/排序参数）和 queryFn
3. 设置合理的 `staleTime`（如 60s），避免频繁请求
4. `QueryProvider` 在 `useState` 中创建 `QueryClient`，避免 SSR 时共享实例
5. 列表查询 hook 接收分页参数对象，单个资源查询使用 `enabled` 控制

## 代码

```tsx
export function usePosts({ page = 1, size = 10, sort }: UsePostsOptions = {}) {
  const params = new URLSearchParams({ page: String(page), size: String(size) })
  if (sort) params.set('sort', sort)

  return useQuery({
    queryKey: ['posts', { page, size, sort }],
    queryFn: () => get<ListResult<Post>>(`/api/v1/posts?${params}`),
    staleTime: 60 * 1000,
  })
}

// QueryProvider — 避免 SSR 共享实例
const [queryClient] = useState(() => new QueryClient({
  defaultOptions: { queries: { staleTime: 60_000, retry: 1 } }
}))
```

## 收益说明

API 数据自动缓存和后台刷新，组件卸载后缓存仍保留。queryKey 结构化设计支持精确的缓存失效。自定义 hooks 统一了 API 调用模式，避免组件中直接写 fetch 逻辑。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
