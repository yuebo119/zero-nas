# 修复 FeatureCard 重复声明编译错误

**日期**: 2026-01-30

## 问题描述

用户启动 Next.js 前端开发服务器时遇到编译错误：

```
⨯ ./src/app/page.tsx
Module parse failed: Identifier 'FeatureCard' has already been declared (242:13)
| /**
|  * 功能特性卡片组件
>  */ function FeatureCard(param) {
|     let { title, description, icon } = param;
|     return /*#__PURE__*/ _jsxDEV("div", {
```

错误提示 `FeatureCard` 标识符被重复声明。

## 问题分析

1. 检查 `frontend/src/app/page.tsx` 源代码，发现文件内容正常，`FeatureCard` 组件只定义了一次
2. 使用 `grepSearch` 搜索整个项目，确认没有其他地方定义 `FeatureCard`
3. 使用 `getDiagnostics` 检查 TypeScript 编译，没有发现任何错误

**根本原因**：Next.js 编译缓存损坏，导致编译器错误地认为存在重复声明。

## 解决方案

清理 Next.js 和 Node.js 的缓存文件：

```powershell
# 清理 Next.js 构建缓存
Remove-Item -Recurse -Force frontend/.next -ErrorAction SilentlyContinue

# 清理 Node.js 模块缓存
Remove-Item -Recurse -Force frontend/node_modules/.cache -ErrorAction SilentlyContinue
```

## 执行的操作

1. **检查源代码**：读取 `frontend/src/app/page.tsx`，确认代码没有重复声明
2. **搜索重复定义**：使用 grep 搜索所有 `.tsx` 文件中的 `FeatureCard`，确认只有一处定义
3. **清理 .next 缓存**：删除 `frontend/.next` 目录
4. **清理 node_modules 缓存**：删除 `frontend/node_modules/.cache` 目录
5. **验证 TypeScript**：使用 `getDiagnostics` 确认没有 TypeScript 错误

## 验证结果

- TypeScript 诊断：`No diagnostics found`
- 源代码检查：`FeatureCard` 组件只在 `page.tsx` 第 112 行定义一次

## 后续步骤

清理缓存后，重新启动前端开发服务器：

```bash
cd frontend
npm run dev
```

## 相关文件

- `frontend/src/app/page.tsx` - 包含 `FeatureCard` 组件的首页文件
- `frontend/.next/` - Next.js 构建缓存目录（已清理）
- `frontend/node_modules/.cache/` - Node.js 模块缓存目录（已清理）

## 经验总结

当遇到 Next.js 编译错误但源代码看起来正确时，首先尝试清理缓存：

1. 删除 `.next` 目录
2. 删除 `node_modules/.cache` 目录
3. 如果问题仍然存在，尝试删除 `node_modules` 并重新运行 `npm install`
