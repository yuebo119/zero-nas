# 修复 Dashboard 路由问题

**日期**: 2026-01-30

## 问题描述

用户报告 dashboard 页面无法打开。

## 问题分析

经过检查发现路由结构存在冲突：

1. `app/page.tsx` - 对应 `/` 路径（欢迎页）
2. `app/(dashboard)/page.tsx` - 也对应 `/` 路径（仪表盘页面）
3. 没有独立的 `/dashboard` 路由

`(dashboard)` 是 Next.js 的路由组（Route Group），它不会创建 URL 路径段，所以其中的 `page.tsx` 实际上对应根路径 `/`，与欢迎页冲突。

## 解决方案

### 1. 创建独立的 `/dashboard` 路由

创建 `frontend/src/app/(dashboard)/dashboard/page.tsx`，将仪表盘页面移动到 `/dashboard` 路径。

### 2. 更新路由常量

修改 `frontend/src/lib/constants.ts`：

```typescript
export const ROUTES = {
  // ...
  DASHBOARD: "/dashboard",  // 从 "/files" 改为 "/dashboard"
  // ...
}
```

### 3. 更新登录重定向

修改 `frontend/src/app/(auth)/login/page.tsx`：

```typescript
const redirectTo = searchParams.get("redirect") || "/dashboard";
```

### 4. 更新首页重定向

修改 `frontend/src/app/page.tsx`：

```typescript
if (isAuthenticated && !isLoading) {
  redirect('/dashboard');
}
```

### 5. 删除冲突的旧文件

删除 `frontend/src/app/(dashboard)/page.tsx`，避免与根路径冲突。

## 最终路由结构

- `/` - 欢迎页（未登录）或重定向到 `/dashboard`（已登录）
- `/login` - 登录页
- `/dashboard` - 仪表盘（需要登录）
- `/files` - 文件管理（需要登录）

## 结果

Dashboard 路由问题已修复，登录后会自动跳转到 `/dashboard` 仪表盘页面。
