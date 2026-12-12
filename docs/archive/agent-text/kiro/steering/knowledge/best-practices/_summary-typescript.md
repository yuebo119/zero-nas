---
inclusion: fileMatch
fileMatchPattern: "**/*.ts,**/*.tsx"
---
# 最佳实践 - TypeScript 知识汇总

- **TanStack Query 服务端状态管理**: useQuery/useMutation 封装 API 调用，职责分离：TanStack Query 管服务端状态，Zustand 管 UI 状态
- **Axios Token 自动刷新队列**: isRefreshing 防并发刷新，refreshSubscribers 队列暂存等待请求，刷新失败触发 auth:logout
- **Query Key 工厂函数**: queryKeys 对象按模块分组，as const 确保类型推断，支持层级失效
- **Zustand 持久化**: persist + partialize 选择持久化字段，onRehydrateStorage 重置临时状态
- **非 React 上下文国际化**: 直接 import JSON 语言包，Zustand getState() 获取 locale，interpolate 模板插值
