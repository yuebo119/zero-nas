---
inclusion: manual
title: "主题系统 - CSS 变量注入 + 组件注册表实现运行时主题切换"
category: "patterns"
tags: ["theme", "CSS变量", "component-registry", "React-Context", "主题切换", "动态组件"]
tech_stack: "typescript"
scope: "project"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 模式名称

CSS 变量 + 组件注册表主题系统 — 主题定义为 CSS 变量映射 + React 组件映射，切换主题 = 替换 `:root` CSS 变量 + 切换组件映射表。

## 适用场景

需要运行时切换主题（颜色、字体、布局组件）的前端应用。主题配置存储在后端 API，前端通过 Context 注入。不使用后端模板引擎。

## 实现方式

1. 后端存储主题配置：`cssVariables`（CSS 变量键值对）+ `componentMappings`（插槽→组件名映射）
2. `ThemeProvider` 通过 TanStack Query 获取激活主题，注入 React Context
3. `useEffect` 将 CSS 变量写入 `document.documentElement.style`，卸载时清理
4. `ComponentRegistry` 维护组件名→React 组件的 Map，`resolveComponent()` 根据主题映射查找实际组件
5. 提供 `defaultTheme` 作为后端无数据时的降级方案

## 代码

```tsx
// ThemeProvider — CSS 变量注入
useEffect(() => {
  const root = document.documentElement
  for (const [key, value] of Object.entries(theme.spec.cssVariables)) {
    root.style.setProperty(key, value)
  }
  return () => {
    for (const key of Object.keys(theme.spec.cssVariables)) {
      root.style.removeProperty(key)
    }
  }
}, [theme.spec.cssVariables])

// ComponentRegistry — 组件解析
export function resolveComponent(
  slot: string, mappings: Record<string, string>
): ComponentType | null {
  const name = mappings[slot]
  return name ? registry.get(name) ?? null : null
}
```

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
