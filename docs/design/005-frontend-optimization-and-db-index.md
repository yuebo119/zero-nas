# ADR-005: 前端优化与数据库索引审计

**状态**: 已通过  
**日期**: 2026-02-24  
**决策者**: 架构师

## 背景

Zero-NAS 经过四轮后端性能优化后，前端和数据库索引成为下一个瓶颈：
1. 前端 22 个页面全部 `'use client'`，零 RSC，图片使用原生 `<img>` 无优化
2. 22 张实体表除主键外零索引，随数据增长将严重退化

## 决策

### Phase 1: 前端优化

#### D1: 图片认证方案 — rewrite 代理 + cookie 认证（非 URL token）

**决策**: 移除所有 `getAuthenticatedThumbnailUrl` 函数（3 处重复），改用 Next.js rewrite 代理 + httpOnly cookie 自动认证。

**理由**:
- URL 中的 `token=xxx` 参数在浏览器历史、服务器日志、Referrer 头中暴露
- Next.js 已配置 `/api/v1/:path*` rewrite，cookie 在同源请求中自动携带
- 前端图片 URL 统一使用 `/api/v1/files/{id}/thumbnail` 相对路径即可

**影响**: 删除 3 处 `getAuthenticatedThumbnailUrl`，简化所有图片 URL 构建逻辑

#### D2: 图片组件方案 — 保留 LazyImage + 原生 img（不引入 next/image）

**决策**: 不使用 `next/image` 组件，保留现有 `<img loading="lazy">` + `LazyImage` 组件。

**理由**:
- NAS 所有图片通过后端 API 动态生成（非静态资源），`next/image` 的 Image Optimization API 会在 Next.js 服务端再次代理+处理图片，增加一层延迟
- 后端已有缩略图生成（small/medium/large），前端已有 `loading="lazy"` + IntersectionObserver
- `next/image` 的 WebP 自动转换对已有缩略图管线收益有限，却增加 CPU 开销
- NAS 场景图片量大（10万+），Next.js Image Optimization 的默认缓存机制不适合

**备选**: 使用 `next/image` + custom loader → 复杂度高，收益不明确

**影响**: 聚焦于统一懒加载策略和消除代码重复，而非引入新组件

#### D3: Bundle 优化方案 — @next/bundle-analyzer + dynamic import 扩展

**决策**: 
1. 安装 `@next/bundle-analyzer` 用于可视化分析
2. 对 `codemirror`（仅 Docker 页）、`@xterm/xterm`（仅 Docker Terminal）、`recharts`（仅 Dashboard/Storage）使用 `next/dynamic` 延迟加载
3. 不做 RSC 页面拆分（收益低、改动大）

**理由**:
- NAS 是认证后的 SPA 应用，SSR 数据获取无意义（所有数据需 cookie 认证）
- `'use client'` 页面拆分为 RSC+客户端部分，改动量大但 FCP 提升有限（Next.js 已自动做 streaming SSR）
- 重型第三方库的 dynamic import 是性价比最高的优化

#### D4: 代码去重 — getAuthenticatedThumbnailUrl 统一到 ai-utils.ts

**决策**: 删除 `PersonCard.tsx` 和 `media/page.tsx` 中的重复函数，统一 import from `@/lib/ai-utils`。由于 D1 决策（改用 rewrite 代理），最终目标是完全删除此函数，图片 URL 直接使用相对路径。

### Phase 2: 数据库索引

#### D5: 索引实现方案 — SugarIndex 属性（声明式）

**决策**: 在实体类上添加 `[SugarIndex]` 属性，由 CodeFirst 自动创建索引。

**理由**:
- 声明式索引定义与实体共存，版本控制友好
- SqlSugar CodeFirst `InitTables` 幂等创建索引（已有不重建）
- 测试中的 TestDbHelper 使用同样的 CodeFirst，索引自动覆盖

**影响**: 仅修改实体类，不需要手动 SQL 迁移脚本

> **迁移注记（2026-10-17）**：PalORM 替换后，索引定义迁到实体类的 `[Index]` 特性（53 个与本文清单逐一对应），由 `DbInitializerPalorm` 的 MigrateAsync 创建；`[SugarIndex]` 已随 SqlSugar 一并移除。`[Index]` 不支持逐列 OrderByType 方向，统一按 ASC 建（SQLite B-tree 索引可反向扫描）。

#### D6: 索引优先级分层

| 优先级 | 表 | 索引数 | 理由 |
|--------|-----|--------|------|
| **P0** | FileItems | 5 | 文件浏览核心热路径，10万+ 行 |
| **P0** | RefreshTokens | 4 | 每次请求触发 token 验证 |
| **P0** | Users | 3 | 认证+唯一性约束 |
| **P1** | AuditLogs | 4 | 百万级日志分页 |
| **P1** | Faces, MediaMetadata | 3 | AI 照片处理热路径 |
| **P2** | 其余 12 张表 | 15 | 外键查询优化 |

**总计**: ~34 个索引，涵盖 20 张实体表

#### D7: RoleRepository.NameExistsAsync ToLower 移除

**决策**: 与之前 FileRepository/UserRepository 同理，移除冗余 `.ToLower()`，利用 SQLite NOCASE。

## 契约完整性矩阵

### Phase 1: 前端优化

| PM Story | 实现项 | 文件 | 验证方式 |
|----------|--------|------|----------|
| S1: next/image 替代 | D2: 保留原生 img（不引入） | — | 架构决策 |
| S2: 统一懒加载 | D4: 删除 3 处重复函数 | PersonCard.tsx, media/page.tsx, ai-utils.ts | 代码审查 |
| S2: 统一懒加载 | D1: rewrite 代理认证 | 所有图片 URL 改为相对路径 | E2E 验证 |
| S3: Bundle 分析 | D3: analyzer + dynamic import | next.config.ts, Docker/Dashboard 页 | Bundle 报告 |
| S4: RSC 优化 | D3: 不做 RSC 拆分 | — | 架构决策 |

### Phase 2: 数据库索引

| PM Story | 实现项 | 文件 | 验证方式 |
|----------|--------|------|----------|
| S1: 核心实体索引 | D5+D6: FileItems 5 索引 | FileItem.cs | 编译+测试 |
| S2: 安全认证索引 | D5+D6: RefreshTokens 4 + Users 3 | RefreshToken.cs, User.cs | 编译+测试 |
| S3: 审计日志索引 | D5+D6: AuditLogs 4 索引 | AuditLog.cs | 编译+测试 |
| S4: 关联表索引 | D5+D6: 其余表 ~18 索引 | 12+ 实体文件 | 编译+测试 |
| S5: 实现方案 | D5: SugarIndex 属性 | 全部实体文件 | CodeFirst 验证 |
| 开放问题3 | D7: RoleRepo ToLower 移除 | RoleRepository.cs | 编译+测试 |

## 性能预算

| 指标 | 目标 | 当前估算 |
|------|------|----------|
| FileItems 目录查询 (10万行) | < 10ms | 无索引时 ~100ms+ |
| Token 验证查询 | < 1ms | 无索引时 ~5ms |
| AuditLogs 分页 (100万行) | < 50ms | 无索引时 ~500ms+ |
| 首屏 JS Bundle (gzip) | < 200KB | 待分析 |
| 图片懒加载代码行数 | 减少 50%+ | ~600 行重复 |
