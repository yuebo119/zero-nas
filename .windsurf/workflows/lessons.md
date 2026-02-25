---
description: 项目教训库（自动生成）
---

# 项目教训库

> 自动生成自 lessons.jsonl，请勿直接编辑此文件

---

## 

### Windows bat scripts must use pure ASCII

Chinese characters and emoji in .bat files cause encoding errors when invoked from PowerShell. Always use English-only output or switch to .ps1 format.

---

### NapCat plugin page system uses single-file HTML

NapCat plugins register pages via ctx.router.page() with htmlFile path. No build tools needed. CSS/JS must be inline or use CDN.

---

### Windows bat scripts must use pure ASCII

Chinese characters and emoji in .bat files cause encoding errors when invoked from PowerShell. Always use English-only output or switch to .ps1 format.

---

### NapCat plugin page system uses single-file HTML

NapCat plugins register pages via ctx.router.page() with htmlFile path. No build tools needed. CSS/JS must be inline or use CDN.

---


## 架构师

### API 契约设计要点

评论/点赞/收藏等通用功能的 targetType 枚举必须在 ADR 中明确定义所有值。DTO 设计最小化原则。公开 API 和需认证 API 必须在契约中明确标注。

标签: `api``, ``contract``, ``adr`

---

### 数据模型要点

删除实体时必须考虑级联删除（子评论、Like、Notification、Bookmark）。计数器字段递减时防止负数 Math.Max(0, count-1)。邮箱和用户名比较必须规范化 ToLower + Trim。

标签: `data-model``, ``cascade-delete``, ``counter`

---

### API 契约优先于实现

先定义 DTO 和路由，前后端同步开发，减少 80% 的契约不匹配 Bug。z-zone 实践验证。

标签: `api``, ``contract``, ``best-practice`

---

### ExecuteUpdateAsync 替代全量 UPDATE

AsNoTracking 查询后不要修改实体再 Update（会全量 UPDATE 所有列），使用 ExecuteUpdateAsync 精确更新指定字段。适用于单字段更新如 StorageUsed。

标签: `efcore``, ``performance``, ``update`

---

### ORM 迁移需要完整测试保护

EF Core 到 SqlSugar 迁移涉及 17 个 Repository + 22 个实体。1816 个测试是成功迁移的关键保护网。无测试覆盖的迁移风险极高。

标签: `orm``, ``migration``, ``testing``, ``sqlsugar`

---

### PRAGMA 组合优化是 SQLite 必选项

busy_timeout(5s) + WAL + cache_size(64MB) + mmap_size(256MB) + foreign_keys 缺一不可。尤其 busy_timeout 在多线程(API+Hangfire)下必需，否则报 SQLITE_BUSY。

标签: `sqlite``, ``pragma``, ``configuration``, ``performance`

---

### SqlSugar+SQLite PRAGMA 组合优化是必选项

busy_timeout(5s)+WAL+cache_size(64MB)+mmap_size(256MB)+foreign_keys 缺一不可。尤其 busy_timeout 在多线程(API+Hangfire)下必需。

标签: `sqlite``, ``pragma``, ``performance``, ``sqlsugar`

---

### 两阶段流水线并行构建模式

CPU密集的文档提取(分词/分面/地理)适合并行，IO密集的存储写入(DocumentStore)需串行。将IndexBatch拆为并行提取+串行合并两阶段，每分区独立Builder，完成后MergeFrom合并。阈值10文档以下回退单线程避免并行开销。

标签: `parallel``, ``pipeline``, ``builder``, ``performance`

---

### 启发式范围判断保守策略优于激进策略

MayOverlapWithUniverse采用保守策略：同高16位桶时不跳过，仅跨桶且采样点全不命中时跳过。保守策略保证正确性(宁可多解码不可漏)，激进策略需要额外API(如桶存在性查询)。性能优化应先保证正确性再逐步精确化。

标签: `heuristic``, ``correctness``, ``optimization``, ``bitmap`

---


## 开发者

### 前端高频问题汇总

1. 暗色模式遗漏（7+次）— 每个颜色类加 dark: 变体。2. 数字未格式化（5+次）— formatCount()。3. 时间格式不一致（3+次）— 列表 formatRelativeTime、详情 formatDate。4. Loading 用 Spinner 而非 Skeleton（3+次）。5. 空状态无提示。

标签: `frontend``, ``dark-mode``, ``formatting``, ``high-frequency`

---

### 后端高频问题汇总

1. 级联删除遗漏 — 删除 Post/Project/Gig 时检查 Like/Comment/Notification/Bookmark。2. 自操作未检查 — 关注/点赞/收藏检查是否操作自己。3. null-forgiving 滥用 — 用 null 条件运算符替代 !。4. 同步方法中不要调用异步操作。

标签: `backend``, ``cascade-delete``, ``null-safety`

---

### 代码质量规范

不要重复实现已有 Hook（如 debounce）。DTO 定义放在 Models/Dtos/ 目录。使用 router.push() 而非 window.history.back()。

标签: `code-quality``, ``refactor`

---

### N+1 查询问题

foreach 内不要 await DB 查询，应使用批量查询替代。z-zone 发现 19 处 N+1 查询问题。

标签: `performance``, ``n-plus-1``, ``backend`

---

### 高频 DTO 使用共享方法构造

z-zone 发现 29 处 DTO 重复构造代码。高频 DTO 应使用共享方法或 AutoMapper 替代手动映射。

标签: `code-quality``, ``dto``, ``refactor`

---

### 文件重命名必须全量搜索引用

重命名文件后，必须用 git grep 扫描所有跟踪文件中的旧名引用（包括 .md/.ps1/.json/.gitignore）。gitignored 的自动生成文件（pack.json/state.json）需单独处理或重新生成。ASCII 框图中的文件名容易被遗漏。

标签: `refactoring``, ``rename``, ``git-grep`

---

### Workflow 副本必须同步

修改 forge/workflows/ 后必须同步到 .windsurf/workflows/，否则 Cascade 读取的是过期版本。建议在每次 workflow 修改后立即执行 Copy-Item 同步。push.ps1 -SyncBack 也需覆盖此路径。

标签: `workflow``, ``sync``, ``windsurf`

---

### AI/ML 集成调试成本 3-5 倍

AI 模型下载、人脸识别输出解析、重置功能在 zero-nas 中反复调试 15+ sessions。需要：预留充分调试时间、多备选下载源、详细的中间状态日志、独立的模型状态重置入口。

标签: `ai``, ``ml``, ``debugging``, ``high-frequency`

---

### Repository Pattern + GlobalExceptionFilter 组合

将 DbContext 封装在 Repository 层，Endpoint 层通过 IEndpointFilter 统一异常处理。实测消除 20+ try/catch，代码量减少 30%。配合 AsNoTracking + CancellationToken 传播，性能和可维护性显著提升。

标签: `architecture``, ``repository``, ``filter``, ``efcore`

---

### TypeScript nullable 传播是高频错误源

前端 T|undefined 传给 T 参数、import type 用于运行时值、空桩文件导致模块错误、Record 类型缺少枚举成员 — 这些在 zero-nas 重构中修复了 12+ 个。建议：开启 strict 模式、CI 门禁 tsc --noEmit、桩文件至少导出一个符号。

标签: `typescript``, ``nullable``, ``strict``, ``high-frequency`

---

### Axios 幂等重试 + 指数退避

前端 GET 请求自动重试（2次、指数退避、仅 GET/HEAD）对抗瞬时网络抖动。通过 axios interceptor + _retryCount 元数据实现，不影响 POST/PUT/DELETE。

标签: `frontend``, ``axios``, ``retry``, ``resilience`

---

### SSRF 防护三层验证

下载/代理 URL 验证需要三层：1)协议白名单(仅HTTP/HTTPS) 2)DNS解析后验证IP 3)排除回环/私有/链路本地地址。不能只检查域名，必须解析后验证IP。

标签: `security``, ``ssrf``, ``validation`

---

### CancellationToken 全栈传播模式

接口使用 default 参数(CancellationToken ct = default)实现向后兼容，调用方逐步传播。链路：Endpoint→Service→Repository→EF Core。批量操作循环内也要传播CT。

标签: `cancellation``, ``async``, ``pattern`

---

### SqlSugar InnerJoin 替代两步查询

先查 ID 列表再 Contains 是 SqlSugar 最常见的 N+1 变体。改用 InnerJoin 一条 SQL 解决，万级数据性能提升数量级。zero-nas 11 处修复。

标签: `sqlsugar``, ``join``, ``n-plus-1``, ``performance`

---

### SQL 聚合替代全表加载

ToList() 后的 Count/Where/GroupBy 应改为 SQL 层 CASE WHEN + GROUP BY。万级记录时性能差距 10-100 倍。zero-nas 5 处修复。

标签: `sql``, ``aggregation``, ``performance`

---

### SQLite NOCASE 下 ToLower 冗余且有害

SQLite 默认 NOCASE 排序已支持不区分大小写。额外 ToLower() 会阻止索引使用，应直接移除。zero-nas 4 处修复。

标签: `sqlite``, ``nocase``, ``index``, ``performance`

---

### 原子 SQL 防竞态

Read-Modify-Write 三步操作在并发下有竞态。改为 SET col = col + @delta 单条 SQL 原子更新。适用于存储配额、计数器等场景。

标签: `atomic``, ``sql``, ``race-condition``, ``concurrency`

---

### 死代码在迭代中快速累积

4 Phase 迭代产生 22 处死代码（11未用import+11未用类型导出）。后端更严重：9个死API端点+5个死方法+4个死DTO。建议每 Phase 结束后执行 tsc --noUnusedLocals 清理。

标签: `dead-code``, ``cleanup``, ``gate`

---

### 条件轮询是前端性能关键

无条件 refetchInterval: 2000 在空闲时浪费 93% 请求。改为条件函数后空闲时降为 30s。适用于所有状态轮询场景。

标签: `polling``, ``performance``, ``tanstack-query`

---

### API baseURL 必须从第一天就环境变量化

硬编码 localhost:5160 在 2 处出现，部署时需逐个替换。使用 NEXT_PUBLIC_API_URL 环境变量可一次性解决。

标签: `config``, ``env``, ``deployment`

---

### 双份文件必然漂移

中央仓库和子项目维护同一文件的两份副本（如 forge/workflows/ 和 .windsurf/workflows/），即使有同步脚本也会频繁漂移。解决方案：只保留一份权威源，push/sync 直接从该位置读取。

标签: `sync``, ``architecture``, ``single-source`

---

### AI Agent 会跳过可选文件写入

给 Cascade 的指令如果包含可跳过选项（如有重要产出时追加...无重要产出则跳过），AI 几乎总是选择跳过。解决方案：1)限定写入角色（仅 QA/UI）2)提供精确 JSON 模板 3)用 /learn 5b 从审查报告兜底提取。

标签: `ai-agent``, ``workflow``, ``reliability`

---

### pattern regex 必须项目无关

patterns.json 中的 regex 不能包含特定项目的字段名（如 FollowerCount/Gig），否则无法跨项目复用。应使用通配符模式（如 \w*Count）匹配通用结构。

标签: `patterns``, ``regex``, ``reusability`

---

### Builder+MergeFrom 并行构建不可变数据结构

非线程安全的Builder在并行场景中必须每分区创建独立实例。完成后在单线程中通过MergeFrom方法合并：InvertedIndex用HashSet.UnionWith，FacetIndex用Bitmap.Or，GeoIndex用List.AddRange。此模式适用于任何需要并行构建的不可变数据结构。

标签: `builder``, ``merge``, ``parallel``, ``pattern`

---

### ReadOnlySpan不能跨线程传递

ReadOnlySpan<T>是栈上引用类型，不能传入Parallel.ForEach/Task.Run等跨线程上下文。必须先.ToArray()转为堆数组。编译器不会报错但运行时行为未定义。

标签: `span``, ``parallel``, ``memory-safety`

---

### BP128跳表跳过块仍需维护delta累加状态

BP128压缩使用delta编码，跳过某块时仍需解码该块的delta值来维护prev状态(累加器)，否则后续块的docId计算错误。真正节省的是universe.Contains检查，而非解码本身。除非记录每块的lastDocId绝对值。

标签: `bp128``, ``skip-table``, ``delta-encoding``, ``compression`

---

### SQLite PRAGMA 五件套

SQLite 多线程并发（API + BackgroundService）必须配置 PRAGMA：busy_timeout(5000) + journal_mode(WAL) + cache_size(-65536) + mmap_size(268435456) + foreign_keys(ON)。仅 DbType==Sqlite 时执行，PostgreSQL 跳过。

标签: `sqlite``, ``pragma``, ``concurrency`

---

### JWT Refresh Token Rotation + 前端请求队列

后端：每次刷新生成新 Refresh Token，旧 Token 立即失效（防重放）。前端：模块级 isRefreshing + refreshSubscribers 队列，首个 401 触发刷新，后续 401 等待队列。避免并发刷新竞争。

标签: `jwt``, ``refresh-token``, ``security``, ``frontend`

---

### ConcurrentDictionary 反射缓存

高频 PropertyInfo 查找使用 ConcurrentDictionary<Type, (PropertyInfo, PropertyInfo)> + GetOrAdd 缓存。线程安全且零锁竞争。适用于 ORM 映射、序列化、动态类型解析等场景。

标签: `performance``, ``reflection``, ``cache`

---


## PM 产品经理

### 用户旅程必须闭环

历史项目中最常见的问题是功能做了但旅程断裂：按钮不可点、页面无入口、注册后无引导。必查：每个页面交互按钮是否有实际功能、新用户注册后是否有引导、Hook/API 是否有 UI 入口、通知点击是否能跳转、列表页是否有分页。

标签: `journey``, ``ux``, ``high-frequency`

---

### 契约一致性

前后端契约不匹配是高严重度问题的主要来源。必查：targetType 映射是否覆盖所有实体类型、pathMap 与后端 API 路由一致、枚举值使用常量而非硬编码数字、DTO 字段名前后端一致。

标签: `contract``, ``api``, ``high-frequency`

---

### 安全与权限

AuthGuard 的 PUBLIC_ROUTES 必须覆盖所有公开页面。Token 过期需自动刷新。编辑/删除需权限校验。API 返回不暴露敏感字段。SSR 场景 QueryClient 不能模块级单例。

标签: `security``, ``auth``, ``high-frequency`

---


## QA 审查

### 旅程验证重点

新用户旅程：注册→Onboarding→Dashboard(非空)→Feed(非空)→发帖。社交闭环：关注→Feed 出现→点赞/评论→通知→跳转。内容闭环：创建项目→详情页→评论→收藏→搜索可找到。权限边界：未登录公开页正常、私有页跳转登录。

标签: `journey``, ``e2e``, ``verification`

---

### 安全验证重点

Token 过期后操作是否自动刷新（不能静默失败）。编辑/删除他人内容是否被拒绝。API 返回数据是否包含敏感字段。

标签: `security``, ``token``, ``auth`

---

### 数据一致性重点

删除内容后相关计数器是否同步减少。删除内容后相关子数据（评论、通知）是否清理。计数器是否可能出现负数。

标签: `data-consistency``, ``counter``, ``cascade`

---

### 文件 I/O 功能必须真实环境测试

下载中心在 zero-nas 中经历密集迭代（10+ sessions in 2h）：进度显示为 0、路径权限问题、状态枚举序列化、持久化到数据库。模拟环境无法暴露路径/权限/序列化问题。

标签: `file-io``, ``testing``, ``environment``, ``high-frequency`

---

### 系统化深度审计流程

分Sprint小批量修复(每轮8-16项)比一次性大改更安全。每轮保持编译通过+测试通过。六轮审计共55项优化，零回退。关键：先安全→再数据完整性→再性能→最后代码质量。

标签: `audit``, ``process``, ``quality`

---

### reviews 写入仅限审查角色

reviews.local.jsonl 的写入应限定为 UI 审查员和 QA，不应让所有角色都写。PM/架构师/开发者的产出已在故事卡/ADR/代码中，重复记录无价值且 AI 会跳过。

标签: `reviews``, ``process``, ``data-quality`

---


## ui

### UI 审查必查项

1. 暗色模式全覆盖 — 检查所有 bg-/text-/border- 的 dark: 变体。2. 数字格式化 — formatCount()。3. 时间格式一致 — 列表 formatRelativeTime、详情 formatDate。4. Loading 一致性 — 列表 Skeleton、操作 Spinner。5. 空状态提示。6. 表单错误提示。

标签: `ui-review``, ``dark-mode``, ``consistency`

---


