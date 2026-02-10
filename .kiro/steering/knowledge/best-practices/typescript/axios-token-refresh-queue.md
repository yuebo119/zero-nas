---
title: "Axios Token 自动刷新队列 - 401 拦截 + 请求排队 + 并发安全"
category: "best-practices"
tags: ["Axios", "Token刷新", "拦截器", "JWT", "并发安全"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
Axios Token 自动刷新队列

## 适用场景
前端使用 JWT 认证，Access Token 过期时需要自动刷新并重试原始请求，同时处理并发请求的 Token 刷新竞态。

## 实现方式
1. 响应拦截器捕获 401 错误
2. `isRefreshing` 标志防止并发刷新
3. `refreshSubscribers` 队列暂存等待刷新的请求
4. 刷新成功后通知所有排队请求重试
5. 刷新失败清除 Token 并触发 `auth:logout` 自定义事件
6. 请求拦截器自动附加 `Authorization` 和 `Accept-Language` 头

## 代码
```typescript
// 并发请求排队等待 Token 刷新
if (isRefreshing) {
  return new Promise((resolve) => {
    subscribeTokenRefresh((token) => {
      originalRequest.headers.Authorization = `Bearer ${token}`;
      resolve(api(originalRequest));
    });
  });
}
```

## 收益说明
用户无感知的 Token 刷新体验，避免多个请求同时触发刷新导致的竞态问题。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（api.ts）
