---
title: "Zustand 持久化与部分序列化 - persist + partialize 模式"
category: "best-practices"
tags: ["Zustand", "状态管理", "持久化", "localStorage", "partialize"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
Zustand 持久化与部分序列化

## 适用场景
需要将部分状态持久化到 localStorage（如认证信息、主题偏好），同时排除不应持久化的状态（如 isLoading）。

## 实现方式
1. 使用 `persist` 中间件包裹 store
2. `partialize` 函数选择需要持久化的字段
3. `onRehydrateStorage` 回调在恢复状态后重置临时状态
4. 分离 State 接口和 Actions 接口，保持类型清晰
5. 导出选择器函数（`selectUser`、`selectIsAuthenticated`）避免不必要的重渲染
6. 监听自定义事件（`auth:logout`）实现跨模块通信

## 代码
```typescript
export const useAuthStore = create<AuthStore>()(
  persist(
    (set, get) => ({ ...initialState, login: (user, tokens) => { ... } }),
    {
      name: "nexus-auth-storage",
      storage: createJSONStorage(() => localStorage),
      partialize: (state) => ({
        user: state.user,
        isAuthenticated: state.isAuthenticated,
      }),
      onRehydrateStorage: () => (state) => {
        if (state) state.isLoading = false;
      },
    }
  )
);
```

## 收益说明
页面刷新后保持登录状态，同时避免序列化临时状态导致的 UI 闪烁。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（authStore.ts + themeStore.ts）
