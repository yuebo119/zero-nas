---
inclusion: manual
---
> 知识库 > 项目教训 > nexus-nas

# 项目教训 - Nexus NAS 索引

> 该目录下所有知识条目的索引。

| 文件名 | 标题 | 创建时间 | 简要描述 |
|--------|------|---------|---------|
| manual-sqlite-migration.md | SQLite 手动迁移策略 - 无 EF Core Migration 的渐进式 Schema 演进 | 2026-02-09 | 启动时通过 pragma_table_info 检查列/表是否存在，手动执行 ALTER TABLE/CREATE TABLE |
| i18n-middleware-resource-path.md | 本地化 ResourcesPath 配置陷阱 - 空字符串 vs 目录名的资源查找差异 | 2026-02-09 | ResourcesPath 设为空字符串避免命名空间重复，异常中间件显式恢复 CultureInfo |
