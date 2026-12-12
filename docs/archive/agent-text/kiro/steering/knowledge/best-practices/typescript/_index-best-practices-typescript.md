---
inclusion: manual
---
> 知识库 > 最佳实践 > typescript

# 最佳实践 - TypeScript 索引

> 该目录下所有知识条目的索引。

| 文件名 | 标题 | 创建时间 | 简要描述 |
|--------|------|---------|---------|
| tanstack-query-server-state.md | TanStack Query 服务端状态管理 - 自定义 Hook 封装 | 2026-02-09 | 使用 useQuery/useMutation 封装 API 调用为自定义 Hook，职责分离：TanStack Query 管服务端状态，Zustand 管 UI 状态 |
| axios-token-refresh-queue.md | Axios Token 自动刷新队列 - 401 拦截 + 请求排队 + 并发安全 | 2026-02-09 | isRefreshing 标志防并发刷新，refreshSubscribers 队列暂存等待请求，刷新失败触发 auth:logout |
| query-key-factory.md | Query Key 工厂函数 - TanStack Query 缓存键的类型安全管理 | 2026-02-09 | queryKeys 对象按模块分组，as const 确保类型推断，支持层级失效 |
| zustand-persist-partialize.md | Zustand 持久化与部分序列化 - persist + partialize 模式 | 2026-02-09 | partialize 选择持久化字段，onRehydrateStorage 重置临时状态，导出选择器避免重渲染 |
| error-handler-non-react-i18n.md | 非 React 上下文国际化 - 直接导入 JSON 语言包 + Store 获取 locale | 2026-02-09 | 直接 import JSON 语言包，Zustand getState() 获取 locale，interpolate 模板插值 |
