---
inclusion: manual
title: "依赖注入模式 - 通过构造函数注入实现松耦合"
category: "patterns"
tags: ["dependency-injection", "DI", "IoC", "SOLID", "松耦合", "依赖倒置"]
tech_stack: "general"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 1
created: "2026-02-08"
updated: "2026-02-08"
---

## 模式名称

依赖注入（Dependency Injection, DI）— SOLID依赖倒置原则的核心实现方式

## 适用场景

当类/模块直接创建其依赖对象（使用 `new`），导致紧耦合、难以测试、难以替换实现时。适用于需要灵活切换实现（如数据库、缓存、日志）或需要编写单元测试的场景。

## 实现方式

1. 定义抽象接口（interface/abstract class）描述依赖的行为
2. 类通过构造函数参数接收依赖（而非内部 `new` 创建）
3. 由外部（调用方或DI容器）负责创建并注入具体实现
4. 测试时注入 mock/stub 实现，生产环境注入真实实现

## 代码

```
// ❌ 紧耦合：直接创建依赖
class OrderService {
  private db = new MySqlDatabase();
  getOrder(id) { return this.db.query(id); }
}

// ✅ 依赖注入：通过构造函数接收抽象依赖
interface IDatabase { query(id: string): any; }

class OrderService {
  constructor(private db: IDatabase) {}
  getOrder(id: string) { return this.db.query(id); }
}

// 使用时注入具体实现
const service = new OrderService(new MySqlDatabase());
```

## 更新历史
- 2026-02-08: 初始创建
