# 修复 SystemHealth 组件 components 未定义错误

**日期**: 2026-01-30

## 问题描述

用户报告 Dashboard 页面出现运行时错误：

```
Runtime Error
Error: Cannot read properties of undefined (reading 'database')
src\components\dashboard\SystemHealth.tsx (89:39) @ SystemHealth

status={status.components.database === 'connected' ? 'healthy' : 'error'}
                          ^
```

## 问题分析

这是上一个修复的延续问题。虽然之前修复了 `status.status` 可能为 `undefined` 的情况，但 `status.components` 对象本身也可能是 `undefined`，导致访问 `.database` 属性时报错。

## 解决方案

添加对 `status.components` 及其他可能为空的属性的防御性检查：

```typescript
// 防御性处理：确保 components 存在
const components = status.components || {
  database: 'disconnected',
  storage: 'unavailable',
  aiService: 'stopped',
};
```

同时也为 `status.version` 和 `status.uptime` 添加了默认值：

```typescript
版本 {status.version || '未知'} · 运行 {formatUptime(status.uptime || 0)}
```

## 修改的文件

- `frontend/src/components/dashboard/SystemHealth.tsx`

## 结果

运行时错误已修复，当 API 返回不完整的数据时，组件会使用默认值优雅降级显示。
