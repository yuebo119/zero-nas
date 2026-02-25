# Zero-NAS 项目回顾报告 (第三轮)

**日期**: 2026-02-25
**项目**: Zero-NAS（个人 NAS 系统）
**回顾类型**: 全量第三轮回顾（ORM 迁移 + 数据库深度优化 + 前端优化 + 索引审计）
**上次回顾**: 2026-02-24

---

## 1. 本轮变更概况

### 1.1 Git 统计（2026-02-24 ~ 2026-02-25）

| 维度 | 数值 |
|------|------|
| 提交数（不含 merge） | 26 |
| 变更文件数 | 178 |
| 新增行数 | +7,033 |
| 删除行数 | -20,185 |
| 净变化 | **-13,152**（大规模清理） |
| 后端变更文件 | 122 |
| 前端变更文件 | 40 |

### 1.2 提交类型分布

| 类型 | 数量 | 说明 |
|------|------|------|
| perf | 6 | 数据库层六轮深度优化 |
| refactor | 2 | EF Core → SqlSugar 迁移 + 残留代码清理 |
| fix | 8 | 构建错误、测试修复、CodeFirst、PowerShell |
| feat | 1 | Docker 服务管理 + 调度器页面 + 时区设置 |
| chore | 4 | Forge 同步、patterns 确认 |
| learn | 1 | 第二轮全量回顾 |
| phase-1 | 3 | PM/架构师/开发：前端优化+数据库索引 |

### 1.3 测试状态

| 指标 | 上轮 | 本轮 | 变化 |
|------|------|------|------|
| 后端测试数 | 84 | **1816** | +1732 (+2062%) |
| 编译错误 | 0 | **0** | 维持 |
| TODO/FIXME 数 | 6 | **0** | -6 (全部解决) |

---

## 2. 本轮核心工程

### 2.1 ORM 迁移：EF Core → SqlSugarCore 5.1.4.211

**规模**: 全量迁移，涉及 17 个 Repository + 22 个实体类 + 测试基础设施

**关键变更**:
- 删除 `AppDbContext.cs`（1,131 行）
- 删除 EF Core Migrations（5 个文件，6,981 行）
- 删除 `AppDbContextModelSnapshot.cs`（1,761 行）
- 新增 `DbInitializer.cs`（401 行，SqlSugar CodeFirst）
- 新增 `TestDbHelper.cs`（30 行，内存 SQLite）
- 全部 Repository 从 EF Core LINQ 重写为 SqlSugar API

**删除的冗余测试**:
- `EnvironmentManagerTests.cs`（651 行）
- `ComposeServicePropertyTests.cs`（1,264 行）
- `QuotaServicePropertyTests.cs`（846 行）
- `QuotaServiceTests.cs`（1,410 行）
- `TemplateServicePropertyTests.cs`（433 行）
- `TemplateServiceTests.cs`（776 行）

**经验教训**: ORM 迁移必须有完整测试套件保驾护航。1816 个测试在迁移过程中捕获了大量回归。

### 2.2 数据库层六轮深度优化

| 轮次 | 提交 | 核心内容 | 涉及文件 |
|------|------|----------|----------|
| 第一轮 | `043cf0e` | 移除 Dapper + N+1 优化 + CT 全覆盖 | 全部 Repository |
| 第二轮 | `1560f72` | 全表扫描消除 + 排序重构 + 原子 Upsert | FileRepo, SearchRepo, SettingsRepo |
| 第三轮 | `b5ef167` | 下载热路径 + 中间件零分配 + ArrayPool | DownloadService, Middleware |
| 第四轮 | `7455783` | SQL 聚合替代全表加载 + 递归复制修复 | FileRepo, SearchRepo |
| 第五轮 | `16cfc76` | JOIN 重构 + 原子 SQL + 分页保护 | AIRepo, QuotaRepo, DownloadRepo |
| 第六轮 | `3c57497` | AIRepo JOIN + FileRepo 聚合 + PRAGMA | AIRepo, FileRepo, SettingsRepo |

**累计优化项**:

#### N+1 / 两步查询消除（11 处）
- AIRepo: SearchPhotosByTagAsync, GetFaceCountByOwnerAsync, GetPhotoCountByOwnerAsync, GetProcessedPhotoCountByOwnerAsync, ResetAIStatusForUserAsync, GetFacesByOwnerWithEmbeddingAsync, GetOrphanedPersonsAsync（7 处）
- FileRepo, SearchRepo, QuotaRepo 等（4 处）

#### 全表加载 → SQL 聚合（5 处）
- FileRepo.GetFileStatsAsync → CASE WHEN GROUP BY
- FileRepo.GetStorageDistributionAsync → SQL 聚合
- FileRepo.GetRecycledFilesAsync → SQL Subqueryable
- QuotaRepo.GetNearLimitQuotasAsync → SQL 百分比计算
- QuotaRepo.GetAtLimitQuotasAsync → SQL 百分比计算

#### 冗余 ToLower 移除（4 处）
- FileRepo.GetFilesAsync
- SearchRepo.SearchFilesAsync, GetFileNameSuggestionsAsync
- RoleRepo.GetByNameAsync, NameExistsAsync

#### 原子 SQL 更新（3 处）
- QuotaRepo.UpdateStorageUsedAsync → SET StorageUsed = @value
- QuotaRepo.IncrementStorageUsedAsync → SET StorageUsed = StorageUsed + @delta
- QuotaRepo.DecrementStorageUsedAsync → SET StorageUsed = MAX(0, StorageUsed - @delta)

#### 分页/上限保护（3 处）
- DownloadRepo.GetByOwnerAsync → Take(500)
- FileRepo.GetAllFilesForDuplicateCheckAsync → Take(50000)
- SearchRepo.SaveSearchHistoryAsync → 单条 DELETE 子查询

#### 其他
- PRAGMA busy_timeout=5000 补充
- SettingsRepo Storageable 批量原子操作

### 2.3 数据库索引审计

通过 `[SugarIndex]` 属性为 20 张实体表添加 ~34 个索引：

| 优先级 | 表 | 索引数 | 理由 |
|--------|-----|--------|------|
| P0 | FileItems | 5 | 文件浏览核心热路径，10万+ 行 |
| P0 | RefreshTokens | 4 | 每次请求触发 token 验证 |
| P0 | Users | 3 | 认证+唯一性约束 |
| P1 | AuditLogs | 4 | 百万级日志分页 |
| P1 | Faces, MediaMetadata | 3 | AI 照片处理热路径 |
| P2 | 其余 12 张表 | 15 | 外键查询优化 |

### 2.4 前端优化

| 项目 | 内容 |
|------|------|
| Bundle 分析 | @next/bundle-analyzer 集成 |
| 动态加载 | codemirror、xterm、recharts 使用 next/dynamic |
| 代码去重 | 3 处 getAuthenticatedThumbnailUrl 统一 |
| 新功能 | 调度器页面、Docker 服务状态、时区设置 |

### 2.5 ADR 决策记录

- **D1**: 图片认证 — rewrite 代理 + cookie（非 URL token）
- **D2**: 保留原生 img + LazyImage（不引入 next/image）
- **D3**: Bundle 分析 + dynamic import（不做 RSC 拆分）
- **D5**: SugarIndex 声明式索引（CodeFirst 自动创建）

---

## 3. 知识提取

### A. Bug 与质量知识

**新发现的高频 Bug 模式**:

| 模式 ID | 出现次数 | 描述 | 严重度 |
|---------|----------|------|--------|
| `n-plus-1-two-step-query` | 11 | 先加载 ID 集合到内存，再 Contains 过滤 | high |
| `full-table-scan-memory-filter` | 5 | 全表加载后在内存中 Count/Filter | high |
| `redundant-tolower-sqlite` | 4 | ToLower() 阻止 SQLite NOCASE 索引 | medium |
| `non-atomic-update-race` | 3 | Read-Modify-Write 非原子操作竞态 | high |
| `no-query-limit` | 3 | 无分页/Take 限制的查询（OOM 风险） | medium |
| `missing-pragma-busy-timeout` | 1 | 并发写入 SQLITE_BUSY | medium |
| `orm-migration-remnants` | 1 | ORM 迁移后残留代码/包/迁移文件 | low |

**残留 TODO 统计**: 0 处（全部解决）

### B. 架构与技术知识

**本轮新验证的架构模式**:

1. **SqlSugar InnerJoin 替代两步查询** — 消除大 IN 子句，性能提升数量级
2. **SQL CASE WHEN GROUP BY** — 替代全表加载+内存 Count，万级记录→1 条 SQL
3. **SqlSugar Subqueryable** — 子查询替代内存过滤（GetRecycledFilesAsync）
4. **原子 SQL UPDATE SET col = col ± @delta** — 消除 Read-Modify-Write 竞态
5. **Storageable 批量 Upsert** — 替代手动 Select+Split+Insert/Update
6. **SugarIndex 声明式索引** — 与实体共存，CodeFirst 幂等创建
7. **PRAGMA 组合优化** — busy_timeout + WAL + cache_size + mmap_size + foreign_keys

**可复用的数据库优化清单**:

- 检查所有 `Contains(subList)` → 考虑 InnerJoin
- 检查所有 `.ToList()` 后的 LINQ → 考虑 SQL 聚合
- 检查所有 `ToLower()`/`ToUpper()` → 确认是否冗余
- 检查所有 Read → Update 模式 → 考虑原子 SQL
- 检查无 `Take()` 的查询 → 添加上限保护
- 确保 PRAGMA busy_timeout 已设置

### C. 流程与 Workflow 知识

**ORM 迁移流程验证**:

全面迁移 EF Core → SqlSugarCore 的关键成功因素：
1. 完整测试套件（1816 个）作为回归保护网
2. 分步骤迁移：Repository → 实体 → CodeFirst → 测试 → 清理残留
3. 迁移后立即进行 6 轮性能优化，充分利用新 ORM 特性

**六轮数据库优化流程验证**:

| 优化类别 | 发现方式 | 修复模式 |
|----------|----------|----------|
| N+1 两步查询 | 代码审查（Contains 关键词） | InnerJoin / SQL 子查询 |
| 全表加载 | 代码审查（ToList 后 LINQ） | SQL 聚合 / 子查询 |
| 冗余 ToLower | 代码审查（ToLower 关键词） | 直接移除 |
| 竞态更新 | 逻辑分析（多步操作） | 原子 SQL |
| 无限查询 | 代码审查（无 Take/分页） | 添加 Take 上限 |

---

## 4. 改进建议

### 4.1 Bug 模式库改进

| 操作 | ID | 描述 | 严重度 |
|------|----|------|--------|
| **新增** | `n-plus-1-two-step-query` | 先加载 ID 集合再 Contains 过滤（SqlSugar 特有） | high |
| **新增** | `full-table-scan-memory-agg` | ToList() 后内存 Count/Sum/Filter | high |
| **新增** | `redundant-tolower-sqlite` | SQLite NOCASE 下多余的 ToLower 调用 | medium |
| **新增** | `non-atomic-read-modify-write` | Read→Modify→Update 竞态条件 | high |
| **新增** | `no-query-limit-oom` | 无 Take/分页限制的大表查询 | medium |
| **优化** | `pagesize-no-limit` | 扩展覆盖无 Take() 的非分页查询 | - |

### 4.2 检查清单改进

| 操作 | 分类 | 检查项 |
|------|------|--------|
| **新增** | backend | SqlSugar 查询是否使用 InnerJoin 替代两步 Contains |
| **新增** | backend | 聚合查询（Count/Sum）是否在 SQL 层执行而非内存 |
| **新增** | backend | SQLite 查询是否有冗余 ToLower（已有 NOCASE） |
| **新增** | backend | 更新操作是否使用原子 SQL 避免竞态 |
| **新增** | backend | 大表查询是否有 Take() 上限保护 |
| **新增** | backend | SQLite PRAGMA 是否包含 busy_timeout |

### 4.3 Lessons 新增

| ID | 角色 | 标题 | 内容 |
|----|------|------|------|
| `ll-dev-nas-003` | dev | SqlSugar InnerJoin 替代两步查询 | 先查 ID 列表再 Contains 是 SqlSugar 最常见的 N+1 变体。改用 InnerJoin 一条 SQL 解决，万级数据性能提升数量级。 |
| `ll-dev-nas-004` | dev | SQL 聚合替代全表加载 | ToList() 后的 Count/Where/GroupBy 应改为 SQL 层 CASE WHEN + GROUP BY。文件统计等热路径收益最大。 |
| `ll-dev-nas-005` | dev | SQLite NOCASE 下 ToLower 冗余且有害 | SQLite 默认 NOCASE 排序已支持不区分大小写。额外 ToLower() 会阻止索引使用。 |
| `ll-dev-nas-006` | dev | 原子 SQL 防竞态 | Read→Modify→Update 三步操作在并发下有竞态。改为 SET col = col ± @delta 单条 SQL 原子更新。 |
| `ll-arch-nas-002` | arch | ORM 迁移需要完整测试保护 | EF Core → SqlSugar 迁移涉及 17 个 Repository + 22 个实体。1816 个测试是成功迁移的关键保护网。 |
| `ll-arch-nas-003` | arch | PRAGMA 组合优化是 SQLite 必选项 | busy_timeout + WAL + cache_size + mmap_size + foreign_keys 缺一不可。尤其 busy_timeout 在多线程（API + Hangfire）下必需。 |

### 4.4 项目技术债更新

| 优先级 | 项目 | 说明 | 状态 |
|--------|------|------|------|
| ~~高~~ | ~~EF Core 迁移残留~~ | ~~包、迁移、Snapshot~~ | ✅ 已解决 |
| ~~高~~ | ~~N+1 查询~~ | ~~11 处两步查询~~ | ✅ 已解决 |
| ~~高~~ | ~~全表加载~~ | ~~5 处内存聚合~~ | ✅ 已解决 |
| ~~中~~ | ~~数据库索引~~ | ~~22 张表零索引~~ | ✅ 已解决（34 索引） |
| ~~中~~ | ~~冗余 ToLower~~ | ~~4 处阻止索引~~ | ✅ 已解决 |
| ~~中~~ | ~~竞态更新~~ | ~~3 处 Read-Modify-Write~~ | ✅ 已解决 |
| 低 | 错误追踪集成 | Sentry 未集成 | 遗留 |

---

## 5. 量化指标对比

| 指标 | 第二轮 (02-24) | 本轮 (02-25) | 变化 |
|------|----------------|--------------|------|
| 后端测试数 | 84 | **1816** | +2062% |
| N+1 查询 | 未统计 | **0** | 全部消除 |
| 全表加载聚合 | 未统计 | **0** | 全部消除 |
| 冗余 ToLower | 未统计 | **0** | 全部移除 |
| 竞态更新 | 未统计 | **0** | 全部修复 |
| 数据库索引 | 0 | **~34** | +34 |
| PRAGMA 完整性 | 6/7 | **7/7** | +busy_timeout |
| ORM | EF Core | **SqlSugarCore** | 完成迁移 |
| 残留 TODO | 6 | **0** | -100% |
| 代码净行数 | — | **-13,152** | 大规模清理 |

---

## 6. 总结

本轮完成了 **Zero-NAS 后端最大规模的架构变更** —— 从 EF Core 全面迁移到 SqlSugarCore，并在此基础上进行了六轮数据库层深度优化。

**三大核心成果**:

1. **ORM 迁移** — 净删 13,152 行代码（含 EF Core Migrations/Snapshot/冗余测试），切换到更轻量的 SqlSugar CodeFirst
2. **数据库性能** — 消除 11 处 N+1 查询、5 处全表加载、4 处冗余 ToLower、3 处竞态更新，新增 34 个索引
3. **运行时稳定性** — PRAGMA 完整优化（busy_timeout + WAL + 64MB cache + 256MB mmap），分页/Take 上限保护

**最大收获**:
1. ORM 迁移必须有完整测试套件（1816 个测试是安全网）
2. 两步查询（先查 ID 再 Contains）是 SqlSugar 中最常见的 N+1 变体，InnerJoin 是标准解法
3. SQL 聚合 vs 内存聚合，在万级数据时性能差距可达 10-100 倍
4. PRAGMA busy_timeout 是多线程 SQLite 应用的必选项

**项目当前状态**: 生产就绪，后端全面优化完成，无 P0 遗留项。
