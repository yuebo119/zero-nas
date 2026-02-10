---
title: "SQLite PRAGMA 性能优化 - WAL 模式 + 内存映射 + 缓存调优"
category: "best-practices"
tags: ["SQLite", "PRAGMA", "WAL", "性能优化", "数据库"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
SQLite PRAGMA 性能优化

## 适用场景
使用 SQLite 作为嵌入式数据库的 .NET 应用，需要优化读写性能和并发能力。

## 实现方式
1. 启动时通过原始 SQL 批量设置 PRAGMA（合并为单条命令减少往返）
2. `journal_mode=WAL`：写前日志，支持并发读写
3. `synchronous=NORMAL`：平衡安全性和性能
4. `cache_size=-8000`：8MB 页缓存
5. `mmap_size=268435456`：256MB 内存映射
6. `temp_store=MEMORY`：临时表存内存
7. `busy_timeout=5000`：锁等待 5 秒
8. EF Core 配置 `NoTracking` 默认行为提升只读查询性能

## 代码
```csharp
using var pragmaCmd = connection.CreateCommand();
pragmaCmd.CommandText = @"
    PRAGMA journal_mode=WAL;
    PRAGMA synchronous=NORMAL;
    PRAGMA cache_size=-8000;
    PRAGMA mmap_size=268435456;
    PRAGMA temp_store=MEMORY;
    PRAGMA busy_timeout=5000;";
await pragmaCmd.ExecuteNonQueryAsync();
```

## 收益说明
WAL 模式显著提升并发读写性能，内存映射减少 I/O 系统调用，NoTracking 减少 EF Core 变更追踪开销。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（Program.cs 数据库初始化部分）
