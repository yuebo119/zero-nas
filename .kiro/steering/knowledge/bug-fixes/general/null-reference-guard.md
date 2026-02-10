---
inclusion: manual
title: "空引用异常防护 - 使用防御性检查避免NullReferenceException"
category: "bug-fixes"
tags: ["null-reference", "defensive-programming", "null-check", "空引用"]
tech_stack: "general"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 1
created: "2026-02-08"
updated: "2026-02-08"
---

## 错误现象

程序在运行时抛出 NullReferenceException（或类似的空引用异常），通常发生在访问对象属性、调用方法或遍历集合时，因为目标对象为 null/undefined/None。

## 根因分析

代码未对可能为空的变量进行防御性检查，直接访问其属性或方法。常见场景包括：函数返回值可能为空、外部API响应数据缺失字段、集合查询结果为空。

## 修复方案

1. 在访问对象属性前，先检查对象是否为空
2. 使用空值合并运算符（`??`）或可选链运算符（`?.`）简化空值检查
3. 对函数参数添加空值守卫（guard clause），在函数入口处提前返回或抛出有意义的异常

## 代码

```
// ❌ 错误：未检查空值，直接访问属性
const name = user.profile.name;

// ✅ 正确：使用可选链 + 空值合并
const name = user?.profile?.name ?? "未知用户";

// ✅ 正确：函数入口空值守卫
function processUser(user) {
  if (!user) throw new Error("user 参数不能为空");
  // 安全地使用 user
}
```

## 预防建议

启用严格的空值检查（如 TypeScript 的 `strictNullChecks`、C# 的 nullable reference types），在编译阶段捕获潜在的空引用问题。对所有外部输入和API返回值始终进行空值防护。

## 适用场景

适用于所有编程语言中涉及对象属性访问、方法调用、集合操作的场景，尤其是处理外部数据源（API、数据库、用户输入）返回值时。

## 更新历史
- 2026-02-08: 初始创建
