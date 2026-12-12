---
inclusion: manual
title: "一致的命名规范 - camelCase/PascalCase/UPPER_SNAKE_CASE统一使用"
category: "code-standards"
tags: ["naming-convention", "camelCase", "PascalCase", "UPPER_SNAKE_CASE", "命名规范"]
tech_stack: "general"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 1
created: "2026-02-08"
updated: "2026-02-08"
---

## 违规类型

命名风格不一致：在同一项目中混用不同的命名约定，如变量名有时用 camelCase 有时用 snake_case，类名有时用 PascalCase 有时用 camelCase，常量有时大写有时小写。

## 错误示例

```
// ❌ 命名风格混乱
const user_name = "张三";        // 变量应使用 camelCase
class order_service { }          // 类名应使用 PascalCase
const maxRetryCount = 3;         // 常量应使用 UPPER_SNAKE_CASE
function GetUserInfo() { }       // 函数应使用 camelCase
let MyVariable = true;           // 变量不应使用 PascalCase
```

## 正确示例

```
// ✅ 命名风格统一
const userName = "张三";          // 变量：camelCase
class OrderService { }            // 类/接口：PascalCase
const MAX_RETRY_COUNT = 3;        // 常量：UPPER_SNAKE_CASE
function getUserInfo() { }        // 函数/方法：camelCase
let isActive = true;              // 布尔变量：is/has/can前缀 + camelCase
```

## 适用编程语言

通用规则适用于 TypeScript、JavaScript、Java、C#（C# 中方法名使用 PascalCase）、Kotlin 等主流语言。Python 使用 snake_case 作为变量和函数命名约定，类名使用 PascalCase。各语言应遵循其社区公认的命名约定。

## 适用场景

适用于所有代码编写场景。在项目初始化时确定命名规范，并在代码审查中严格执行。团队协作项目中尤为重要，一致的命名能显著提升代码可读性和可维护性。

## 更新历史
- 2026-02-08: 初始创建
