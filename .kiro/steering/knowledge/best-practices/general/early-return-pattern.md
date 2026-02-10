---
inclusion: manual
title: "提前返回模式 - 使用Guard Clause减少代码嵌套层级"
category: "best-practices"
tags: ["early-return", "guard-clause", "code-readability", "减少嵌套", "提前返回"]
tech_stack: "general"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 1
created: "2026-02-08"
updated: "2026-02-08"
---

## 实践名称

提前返回模式（Early Return Pattern / Guard Clause）

## 适用场景

当函数中存在多层 if-else 嵌套，导致代码缩进过深、逻辑难以跟踪时。特别适用于函数入口处需要验证多个前置条件的场景。

## 实现方式

1. 将异常/边界条件检查放在函数最前面
2. 不满足条件时立即返回（return）或抛出异常
3. 所有前置条件通过后，执行核心逻辑（此时无需嵌套）

## 代码

```
// ❌ 深层嵌套，难以阅读
function processOrder(order) {
  if (order) {
    if (order.items.length > 0) {
      if (order.status === "pending") {
        // 核心逻辑被埋在三层嵌套中
      }
    }
  }
}

// ✅ 提前返回，逻辑清晰
function processOrder(order) {
  if (!order) return;
  if (order.items.length === 0) return;
  if (order.status !== "pending") return;
  // 核心逻辑在最外层，一目了然
}
```

## 收益说明

减少代码嵌套层级（通常从3-4层降至0-1层），显著提升代码可读性和可维护性。函数的"快乐路径"（happy path）始终在最外层，便于快速理解核心逻辑。

## 更新历史
- 2026-02-08: 初始创建
