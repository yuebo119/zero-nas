---
title: "非 React 上下文国际化 - 直接导入 JSON 语言包 + Store 获取 locale"
category: "best-practices"
tags: ["国际化", "i18n", "非React上下文", "错误处理", "Zustand"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
非 React 上下文国际化

## 适用场景
在 Axios 拦截器、错误处理工具等非 React 组件上下文中需要国际化翻译，无法使用 `useTranslations` Hook。

## 实现方式
1. 直接 `import` JSON 语言包文件（如 `messages/zh-CN/errors.json`）
2. 通过 `useLocaleStore.getState().locale` 获取当前语言（Zustand 支持组件外访问）
3. 根据 locale 选择对应语言包，按错误码查找翻译
4. 提供 `interpolate()` 模板插值函数处理 `{key}` 占位符
5. 类型守卫函数（`isApiError`、`isAxiosError`）确保类型安全

## 代码
```typescript
import zhCNErrors from "../../messages/zh-CN/errors.json";
import enErrors from "../../messages/en/errors.json";

function getErrorMessages() {
  const locale = useLocaleStore.getState().locale;
  return locale === 'en' ? enErrors : zhCNErrors;
}
```

## 收益说明
在 Axios 拦截器和工具函数中实现国际化，无需依赖 React 上下文，保持错误提示的多语言一致性。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（errorHandler.ts + api.ts）
