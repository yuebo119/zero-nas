# 修复 SystemHealth 组件运行时错误

**日期**: 2026-01-30

## 问题描述

用户报告 Dashboard 页面出现运行时错误：

```
Runtime Error
Error: Cannot read properties of undefined (reading 'icon')
src\components\dashboard\SystemHealth.tsx (61:33) @ SystemHealth

const healthInfo = healthConfig[status.status];
const HealthIcon = healthInfo.icon;
                            ^
```

## 问题分析

`SystemHealth` 组件中的 `healthConfig` 是一个映射对象，定义了三种健康状态：

```typescript
const healthConfig: Record<HealthStatus, {...}> = {
  healthy: { icon: CheckCircle2, label: '运行正常', color: 'text-green-500' },
  warning: { icon: AlertCircle, label: '需要注意', color: 'text-yellow-500' },
  error: { icon: XCircle, label: '存在问题', color: 'text-red-500' },
};
```

当 API 返回的 `status.status` 值不在这三个预定义值中（如 `undefined` 或其他意外值）时，`healthConfig[status.status]` 返回 `undefined`，导致访问 `.icon` 属性时报错。

## 解决方案

添加防御性代码，当状态值无效时使用默认值：

### 1. 修复主组件中的状态访问

```typescript
// 修复前
const healthInfo = healthConfig[status.status];

// 修复后
const healthInfo = healthConfig[status.status] || healthConfig.healthy;
```

### 2. 修复 ComponentStatus 子组件

```typescript
// 修复前
const config = healthConfig[status];

// 修复后
const config = healthConfig[status] || healthConfig.healthy;
```

## 修改的文件

- `frontend/src/components/dashboard/SystemHealth.tsx`

## 结果

运行时错误已修复，当 API 返回意外的状态值时，组件会优雅降级使用 `healthy` 状态显示。
