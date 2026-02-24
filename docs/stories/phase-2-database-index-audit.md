# Phase 2: 数据库索引审计 — 用户故事

## 概述

对 Zero-NAS 后端 SQLite 数据库进行全面索引审计，基于实际查询模式添加复合索引。当前 22 张实体表除主键外**零索引**（仅 ExecutionLogs 手工表有 3 个索引），随着数据量增长将导致严重性能退化。

## 现状分析

### 查询热点矩阵（基于 Repository 代码审计）

| 实体表 | 高频查询列 | 查询类型 | 预估数据量 | 当前索引 |
|--------|-----------|----------|-----------|---------|
| **FileItems** | OwnerId+ParentId+IsDeleted, Path+OwnerId, Name+ParentId+OwnerId, MimeType, Size | WHERE+ORDER | 10万+ | 无 |
| **AuditLogs** | UserId+CreatedAt, Action, EntityType, CreatedAt | WHERE+ORDER+分页 | 100万+ | 无 |
| **Users** | Username, Email, RefreshToken, Role, IsActive, LastLoginAt | WHERE+COUNT | 100+ | 无 |
| **RefreshTokens** | TokenHash, FamilyId+RevokedAt, UserId+RevokedAt, ExpiresAt | WHERE+UPDATE | 1000+ | 无 |
| **ShareLinks** | Token, FileId, CreatedAt | WHERE+ORDER | 1000+ | 无 |
| **UserQuotas** | UserId | WHERE（高频缓存穿透） | 100+ | 无 |
| **SystemSettings** | Key, Category | WHERE | 100+ | 无 |
| **MediaMetadata** | FileItemId | WHERE（1:1 关联） | 10万+ | 无 |
| **Persons** | UserId | WHERE | 1000+ | 无 |
| **Faces** | PersonId, FileItemId | WHERE | 10万+ | 无 |
| **SearchHistory** | UserId+CreatedAt | WHERE+ORDER | 10000+ | 无 |
| **DownloadTasks** | UserId, Status | WHERE+ORDER | 1000+ | 无 |
| **BackupPlans** | IsActive | WHERE | 10+ | 无 |
| **BackupHistory** | PlanId+CreatedAt | WHERE+ORDER | 1000+ | 无 |
| **FolderPermissions** | FolderId, UserId | WHERE | 100+ | 无 |
| **ComposeProjects** | UserId | WHERE | 100+ | 无 |
| **Albums** | UserId | WHERE | 100+ | 无 |
| **AlbumPhotos** | AlbumId, FileItemId | WHERE | 10000+ | 无 |
| **StorageUsageHistory** | UserId+RecordedAt | WHERE+ORDER | 10000+ | 无 |
| **ImageEmbeddings** | FileItemId | WHERE | 10万+ | 无 |

### 影响最大的缺失索引（Top 5）

1. **FileItems(OwnerId, ParentId, IsDeleted)** — 文件列表页的核心查询，每次目录浏览触发，全表扫描
2. **AuditLogs(CreatedAt DESC)** — 审计日志分页，百万级表无索引
3. **AuditLogs(UserId, CreatedAt DESC)** — 用户审计日志过滤
4. **RefreshTokens(TokenHash)** — 每次 API 请求的 token 验证
5. **FileItems(Path, OwnerId)** — 路径解析查询

## 用户画像

| 角色 | 目标 | 痛点 | 使用频率 | 技术水平 |
|------|------|------|----------|----------|
| NAS 用户 | 快速浏览和搜索文件 | 文件列表加载越来越慢 | 高频 | 初级 |
| 系统管理员 | 查看审计日志 | 日志分页卡顿 | 中频 | 中级 |
| 安全审计员 | 过滤特定用户操作 | 复合过滤查询慢 | 低频 | 高级 |

## 复杂度评估

**simple** — 纯数据库层优化，不涉及业务逻辑变更。

## 用户旅程地图

| 步骤 | 用户操作 | 页面 | 查询模式 | 风险点 |
|------|----------|------|----------|--------|
| 1 | 浏览文件目录 | Files | FileItems WHERE OwnerId+ParentId+IsDeleted | 文件量大时全表扫描 |
| 2 | 搜索文件 | Files/Search | FileItems WHERE Name LIKE + OwnerId | LIKE 无法用 B-Tree 索引 |
| 3 | 查看审计日志 | Audit | AuditLogs WHERE 多条件 ORDER BY CreatedAt | 百万行无索引排序 |
| 4 | 刷新 Token | 全局 | RefreshTokens WHERE TokenHash | 每次请求触发 |
| 5 | 查看分享 | Shares | ShareLinks WHERE Token | 公开链接访问 |
| 6 | AI 相册浏览 | AI Album | Persons+Faces WHERE UserId/PersonId | 大量人脸数据 |

## 用户故事

### Story 1: 核心实体索引（Must — 高频热路径）

**作为** NAS 用户，**我想要** 文件浏览和搜索保持毫秒级响应，**以便** 在文件量增长后仍有流畅体验

**验收标准：**

- [ ] Given FileItems 表有 10 万条记录 When 用户浏览目录 Then 查询耗时 < 10ms（有索引 vs 无索引基准对比）
- [ ] Given 添加索引后 When 运行全量单元测试 Then 1816 测试全部通过
- [ ] Given SQLite 数据库 When 检查索引 Then 以下索引存在：
  - `IX_FileItems_OwnerId_ParentId_IsDeleted` (OwnerId, ParentId, IsDeleted)
  - `IX_FileItems_OwnerId_IsDeleted_UpdatedAt` (OwnerId, IsDeleted, UpdatedAt DESC)
  - `IX_FileItems_Path_OwnerId` (Path, OwnerId)
  - `IX_FileItems_Name_ParentId_OwnerId` (Name, ParentId, OwnerId)
  - `IX_FileItems_OwnerId_IsDirectory_Size` (OwnerId, IsDirectory, Size) — 存储分析

**边界条件：**

- SQLite 单表索引数建议 ≤ 10，避免写入性能退化
- 复合索引列顺序遵循最左前缀原则
- IsDeleted 布尔列选择性低但作为复合索引后缀有效

**错误状态：**

- 索引创建失败 → CodeFirst 日志记录，不阻断启动
- 重复创建索引 → SqlSugar CodeFirst 幂等处理

**成功指标：** 文件列表查询 P99 < 10ms（10 万文件）

**复杂度：** simple

**优先级：** Must

---

### Story 2: 安全与认证索引（Must — 每次请求触发）

**作为** 系统，**我想要** Token 验证和用户查询使用索引，**以便** 认证开销最小化

**验收标准：**

- [ ] Given RefreshTokens 表 When 验证 TokenHash Then 使用索引查找（非全表扫描）
- [ ] Given 添加索引后 When 检查 Then 以下索引存在：
  - `IX_RefreshTokens_TokenHash` (TokenHash) — UNIQUE
  - `IX_RefreshTokens_FamilyId_RevokedAt` (FamilyId, RevokedAt)
  - `IX_RefreshTokens_UserId_RevokedAt` (UserId, RevokedAt)
  - `IX_RefreshTokens_ExpiresAt` (ExpiresAt) — 过期清理
  - `IX_Users_Username` (Username) — UNIQUE
  - `IX_Users_Email` (Email) — UNIQUE
  - `IX_Users_RefreshToken` (RefreshToken)

**边界条件：**

- Username 和 Email 的唯一索引会在数据库层强制唯一性约束
- RefreshToken 列可能为 null，SQLite 允许 null 值索引

**错误状态：**

- 唯一索引冲突 → SqlSugar 抛出异常，已有 ErrorMiddleware 处理

**成功指标：** Token 验证查询 < 1ms

**复杂度：** simple

**优先级：** Must

---

### Story 3: 审计日志索引（Should — 高数据量）

**作为** 管理员，**我想要** 审计日志的筛选和分页保持快速，**以便** 在百万级日志中高效查找

**验收标准：**

- [ ] Given AuditLogs 表有 100 万条记录 When 管理员按时间范围+用户过滤 Then 查询耗时 < 50ms
- [ ] Given 添加索引后 When 检查 Then 以下索引存在：
  - `IX_AuditLogs_CreatedAt` (CreatedAt DESC) — 分页排序
  - `IX_AuditLogs_UserId_CreatedAt` (UserId, CreatedAt DESC) — 用户过滤
  - `IX_AuditLogs_Action` (Action) — 操作类型过滤
  - `IX_AuditLogs_EntityType_EntityId` (EntityType, EntityId) — 实体过滤

**边界条件：**

- AuditLogs 是只增表，索引对写入性能影响可接受
- Details 列 LIKE 搜索无法用索引，保持现状

**成功指标：** 审计日志分页 P99 < 50ms（100 万行）

**复杂度：** simple

**优先级：** Should

---

### Story 4: 关联表索引（Should — 外键查询）

**作为** 系统，**我想要** 所有外键列有索引，**以便** JOIN 和级联查询高效执行

**验收标准：**

- [ ] Given 所有外键关联列 When 检查索引 Then 以下索引存在：
  - `IX_UserQuotas_UserId` (UserId) — UNIQUE
  - `IX_MediaMetadata_FileItemId` (FileItemId) — UNIQUE
  - `IX_ShareLinks_Token` (Token) — UNIQUE
  - `IX_ShareLinks_FileId` (FileId)
  - `IX_Faces_PersonId` (PersonId)
  - `IX_Faces_FileItemId` (FileItemId)
  - `IX_Persons_UserId` (UserId)
  - `IX_ImageEmbeddings_FileItemId` (FileItemId) — UNIQUE
  - `IX_FolderPermissions_FolderId` (FolderId)
  - `IX_FolderPermissions_UserId` (UserId)
  - `IX_AlbumPhotos_AlbumId` (AlbumId)
  - `IX_AlbumPhotos_FileItemId` (FileItemId)
  - `IX_Albums_UserId` (UserId)
  - `IX_SearchHistory_UserId_CreatedAt` (UserId, CreatedAt DESC)
  - `IX_DownloadTasks_UserId` (UserId)
  - `IX_SystemSettings_Key` (Key) — UNIQUE
  - `IX_SystemSettings_Category` (Category)
  - `IX_BackupHistory_PlanId_CreatedAt` (PlanId, CreatedAt DESC)
  - `IX_ComposeProjects_UserId` (UserId)
  - `IX_StorageUsageHistory_UserId_RecordedAt` (UserId, RecordedAt DESC)

**边界条件：**

- UNIQUE 索引需确认数据无重复，否则迁移失败
- 部分小表（Roles, BackupPlans）索引收益有限，但不会有副作用

**成功指标：** 所有外键查询使用索引扫描

**复杂度：** simple

**优先级：** Should

---

### Story 5: 索引实现方案 — SugarIndex 属性

**作为** 开发者，**我想要** 索引定义在实体类上（声明式），**以便** CodeFirst 自动创建和维护索引

**验收标准：**

- [ ] Given 实体类添加 `[SugarIndex]` 属性 When CodeFirst 初始化 Then 索引自动创建
- [ ] Given 已有数据库 When 升级 Then 新索引增量创建，不影响已有数据
- [ ] Given 编译 When 构建 Then 0 错误
- [ ] Given 运行测试 When 全量执行 Then 1816 测试通过

**边界条件：**

- SqlSugar `[SugarIndex]` 属性格式：`[SugarIndex("IX_TableName_Col1_Col2", nameof(Col1), OrderByType.Asc, nameof(Col2), OrderByType.Asc)]`
- UNIQUE 索引：`[SugarIndex("UK_TableName_Col", nameof(Col), OrderByType.Asc, true)]`
- DESC 排序：`OrderByType.Desc`

**成功指标：** 所有索引通过 CodeFirst 声明式管理

**复杂度：** simple

**优先级：** Must

## API 契约草案

本 Phase 无新 API。纯数据库层优化。

## 开放问题

1. SQLite WAL 模式下大量索引对写入性能的影响需基准测试
2. 是否需要部分索引（WHERE IsDeleted = 0）？SQLite 支持但 SqlSugar CodeFirst 可能不支持
3. RoleRepository.NameExistsAsync 中的 `.ToLower()` 是否也需移除（同 FileRepository 优化）？

---

## PM 审查记录

### R2: 边界条件与性能

- **发现 2 个改进点**
- 改进 1: Story 4 索引数量偏多（20+ 索引跨 20 张表）。SQLite 单表索引数建议 ≤ 10，但总索引数无硬限制。小表（Roles, BackupPlans ≤ 100 行）索引收益可忽略，建议仅对数据量 > 1000 的表添加索引 → 已在 Story 4 标注小表可选
- 改进 2: UNIQUE 索引创建前需验证数据无重复。Users.Username 和 Users.Email 理论上已通过业务层保证唯一，但需在迁移脚本中先检查 → 已在 Story 2 边界条件中补充
- 本轮结论: 通过，索引方案合理

### R3: 安全与可测试性

- **发现 2 个改进点**
- 改进 1: UNIQUE 索引（Username, Email, TokenHash 等）在数据库层强制唯一性，是对业务层校验的双重保障 → 安全性提升
- 改进 2: 索引变更的回归测试 — 现有 1816 单元测试使用内存 SQLite（SqlSugar CodeFirst 自动建表+索引），索引添加后测试自动覆盖。需确认 TestDbHelper 中的 CodeFirst 是否会自动创建 SugarIndex → 需架构师验证
- 本轮结论: 通过
