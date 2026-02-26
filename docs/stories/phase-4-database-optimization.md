# Phase 4: 数据库设计优化

## 用户故事

**作为** 系统架构师  
**我希望** 优化当前数据库设计，消除数据冗余、补全索引、修正范式违规  
**以便** 提高数据一致性、查询性能和系统可维护性

## 复杂度：standard

## 优化清单

### P0 — 数据冗余修复（必须）
1. **User 表冗余字段清理**：移除 `StorageQuota`/`StorageUsed`（由 UserQuotas 表管理）、`RefreshToken`/`RefreshTokenExpiresAt`（由 RefreshTokens 表管理）
2. **ShareLink 第一范式修正**：新增 `ShareLinkFiles` 关联表，替代逗号分隔 ID
3. **MediaMetadata.Faces 冗余移除**：已有独立 Faces 表

### P1 — 索引补全 + 类型安全（重要）
4. **缺失索引补全**：BackupPlans、ComposeProjects/Versions/Environments、ComposeTemplates、MediaDirectories、UserPreferences、FolderPermissions
5. **魔术字符串 → 枚举**：BackupPlan.Type/Status、ComposeProject.Status

### P2 — 缺失字段 + 其他（建议）
6. **FileItem 增加 Hash 字段**：支持重复文件检测
7. **ShareLink 增加 CreatedBy 字段**：追溯分享创建者

## 验收标准
- AC-1: User 表无冗余存储/Token 字段
- AC-2: ShareLink 使用关联表
- AC-3: 所有高频查询表有索引
- AC-4: 字符串状态替换为枚举
- AC-5: FileItem 支持 Hash
- AC-6: 后端编译通过 + 现有 API 无回归
