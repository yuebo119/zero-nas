---
title: "SQLite 手动迁移策略 - 无 EF Core Migration 的渐进式 Schema 演进"
category: "project-lessons"
tags: ["SQLite", "数据库迁移", "Schema演进", "EF Core", "手动迁移"]
tech_stack: "csharp"
scope: "project"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 项目背景
Nexus NAS 使用 SQLite + EF Core，但未使用 EF Core Migrations，而是在启动时通过手动 SQL 进行 Schema 迁移。

## 教训描述
在快速迭代的个人项目中，EF Core Migrations 的管理成本较高。采用启动时手动检查并执行 ALTER TABLE 的方式更灵活：
1. 通过 `pragma_table_info()` 检查列是否存在
2. 不存在则执行 `ALTER TABLE ADD COLUMN`
3. 通过 `sqlite_master` 检查表是否存在
4. 不存在则执行 `CREATE TABLE`
5. 所有迁移操作包裹在 try-catch 中，失败不阻塞启动

## 改进建议
- 适合小型项目和快速原型，大型项目仍建议使用正式迁移工具
- 每次迁移应记录日志，便于排查问题
- 考虑引入版本号表记录已执行的迁移，避免重复检查

## 适用场景
使用 SQLite 的小型项目，需要灵活的 Schema 演进而不想引入完整迁移框架时。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（Program.cs 数据库初始化部分）
