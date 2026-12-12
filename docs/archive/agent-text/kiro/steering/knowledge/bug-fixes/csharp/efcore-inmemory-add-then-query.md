---
title: "EF Core InMemory 中 AddAsync 后查询不包含未持久化实体"
category: "bug-fixes"
tags: ["EF Core", "InMemory", "AddAsync", "SaveChanges", "查询时序"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "2026-02-10-00-52-01"
updated: "2026-02-10-00-52-01"
---

## 错误现象
在 EF Core InMemory provider 中，调用 `AddAsync` 添加实体后，紧接着执行 LINQ 查询（如 `Where().OrderBy().Skip().ToListAsync()`），查询结果不包含刚添加的实体，导致依赖该查询的后续逻辑（如清理旧数据）出现 off-by-one 错误。

## 根因分析
EF Core InMemory provider 的 `AddAsync` 仅将实体加入 ChangeTracker（状态为 Added），但在 `SaveChangesAsync` 之前，某些查询操作可能不包含这些未持久化的实体。这与 SQLite/SQL Server 等关系型数据库的行为不同，后者在事务内可以查询到未提交的数据。

## 修复方案
将 `SaveChangesAsync` 调用拆分为两步：先保存新实体，再执行依赖该实体的查询和后续操作。

## 代码
```csharp
// ❌ 错误：Add 后直接查询，可能遗漏新实体
await _dbContext.Versions.AddAsync(newVersion);
var old = await _dbContext.Versions
    .OrderByDescending(v => v.Number).Skip(20).ToListAsync();
_dbContext.RemoveRange(old);
await _dbContext.SaveChangesAsync();

// ✅ 正确：先保存，再查询清理
await _dbContext.Versions.AddAsync(newVersion);
await _dbContext.SaveChangesAsync(); // 先持久化
var old = await _dbContext.Versions
    .OrderByDescending(v => v.Number).Skip(20).ToListAsync();
if (old.Count > 0) {
    _dbContext.RemoveRange(old);
    await _dbContext.SaveChangesAsync();
}
```

## 预防建议
当业务逻辑中存在"添加新数据后立即查询并基于查询结果做清理"的模式时，确保在查询前先调用 `SaveChangesAsync` 持久化新数据。编写属性测试（PBT）可有效发现此类时序问题。

## 适用场景
使用 EF Core（尤其是 InMemory provider 做单元测试时）进行"添加-查询-清理"操作序列的场景。

## 更新历史
- 2026-02-10-00-52-01: 初始创建，来源于 ComposeService.SaveVersionHistoryAsync 版本清理 bug
