---
title: "SignalR 实时通信 Hook - 自动连接管理 + 事件订阅模式"
category: "patterns"
tags: ["SignalR", "WebSocket", "React Hook", "实时通信", "自动重连"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
SignalR 实时通信 Hook 模式

## 适用场景
React 前端需要与 ASP.NET Core SignalR Hub 建立实时连接，管理连接生命周期、事件订阅和自动重连。

## 实现方式
1. `useRef` 持有 `HubConnection` 实例，避免重复创建
2. `useCallback` 封装 connect/disconnect/subscribe 方法
3. 监听 `isAuthenticated` 状态自动连接/断开
4. 配置指数退避重连策略（0s → 2s → 10s → 30s）
5. 心跳检测（30s 间隔 Ping）保持连接活跃
6. 事件处理器通过 `connection.on()` 注册，配合 `useQueryClient` 自动刷新缓存

## 代码
```typescript
const connection = new HubConnectionBuilder()
  .withUrl(HUB_URL, {
    accessTokenFactory: () => accessToken,
  })
  .withAutomaticReconnect({
    nextRetryDelayInMilliseconds: (ctx) =>
      ctx.previousRetryCount < 4
        ? [0, 2000, 10000, 30000][ctx.previousRetryCount]
        : 30000,
  })
  .configureLogging(LogLevel.Warning)
  .build();
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（useSignalR.ts）
