---
description: 历史经验教训 - 各角色必读
---

# 历史经验教训

> 自动生成自中央 `lessons.jsonl`，由 `/learn` workflow 更新。
> 各角色 workflow 在执行前**必须读取本文件中对应章节**，避免重复犯错。
>
> 最后更新：2026-02-17 | 数据来源：62 条审查记录（forge、i-zone、z-zone、zero-nas）

---

## PM 注意事项

### [LL-PM-001] 用户旅程必须闭环（高频：8 次）

历史项目中最常见的问题是功能做了但旅程断裂：按钮不可点、页面无入口、注册后无引导。必查：每个页面交互按钮是否有实际功能、新用户注册后是否有引导、Hook/API 是否有 UI 入口、通知点击是否能跳转、列表页是否有分页。

- **来源**: i-zone | **标签**: journey, ux, high-frequency

### [LL-PM-002] 契约一致性（高频：5 次）

前后端契约不匹配是高严重度问题的主要来源。必查：targetType 映射是否覆盖所有实体类型、pathMap 与后端 API 路由一致、枚举值使用常量而非硬编码数字、DTO 字段名前后端一致。

- **来源**: i-zone | **标签**: contract, api, high-frequency

### [LL-PM-003] 安全与权限（高频：5 次）

AuthGuard 的 PUBLIC_ROUTES 必须覆盖所有公开页面。Token 过期需自动刷新。编辑/删除需权限校验。API 返回不暴露敏感字段。SSR 场景 QueryClient 不能模块级单例。

- **来源**: i-zone | **标签**: security, auth, high-frequency


## 开发注意事项

### [LL-DEV-001] 前端高频问题汇总（高频：7 次）

1. 暗色模式遗漏（7+次）— 每个颜色类加 dark: 变体。2. 数字未格式化（5+次）— formatCount()。3. 时间格式不一致（3+次）— 列表 formatRelativeTime、详情 formatDate。4. Loading 用 Spinner 而非 Skeleton（3+次）。5. 空状态无提示。

- **来源**: i-zone | **标签**: frontend, dark-mode, formatting, high-frequency

### [LL-DEV-002] 后端高频问题汇总

1. 级联删除遗漏 — 删除 Post/Project/Gig 时检查 Like/Comment/Notification/Bookmark。2. 自操作未检查 — 关注/点赞/收藏检查是否操作自己。3. null-forgiving 滥用 — 用 null 条件运算符替代 !。4. 同步方法中不要调用异步操作。

- **来源**: i-zone | **标签**: backend, cascade-delete, null-safety

### [LL-DEV-003] 代码质量规范

不要重复实现已有 Hook（如 debounce）。DTO 定义放在 Models/Dtos/ 目录。使用 router.push() 而非 window.history.back()。

- **来源**: i-zone | **标签**: code-quality, refactor

### [LL-DEV-004] N+1 查询问题

foreach 内不要 await DB 查询，应使用批量查询替代。z-zone 发现 19 处 N+1 查询问题。

- **来源**: z-zone | **标签**: performance, n-plus-1, backend

### [LL-DEV-005] 高频 DTO 使用共享方法构造

z-zone 发现 29 处 DTO 重复构造代码。高频 DTO 应使用共享方法或 AutoMapper 替代手动映射。

- **来源**: z-zone | **标签**: code-quality, dto, refactor

### [LL-DEV-008] 文件重命名必须全量搜索引用

重命名文件后，必须用 git grep 扫描所有跟踪文件中的旧名引用（包括 .md/.ps1/.json/.gitignore）。gitignored 的自动生成文件（pack.json/state.json）需单独处理或重新生成。ASCII 框图中的文件名容易被遗漏。

- **来源**: forge | **标签**: refactoring, rename, git-grep

### [LL-DEV-009] Workflow 副本必须同步

修改 forge/workflows/ 后必须同步到 .windsurf/workflows/，否则 Cascade 读取的是过期版本。建议在每次 workflow 修改后立即执行 Copy-Item 同步。push.ps1 -SyncBack 也需覆盖此路径。

- **来源**: forge | **标签**: workflow, sync, windsurf

### [LL-DEV-010] AI/ML 集成调试成本 3-5 倍（高频：15 次）

AI 模型下载、人脸识别输出解析、重置功能在 zero-nas 中反复调试 15+ sessions。需要：预留充分调试时间、多备选下载源、详细的中间状态日志、独立的模型状态重置入口。

- **来源**: zero-nas | **标签**: ai, ml, debugging, high-frequency

### [LL-DEV-011] Repository Pattern + GlobalExceptionFilter 组合

将 DbContext 封装在 Repository 层，Endpoint 层通过 IEndpointFilter 统一异常处理。实测消除 20+ try/catch，代码量减少 30%。配合 AsNoTracking + CancellationToken 传播，性能和可维护性显著提升。

- **来源**: zero-nas | **标签**: architecture, repository, filter, efcore

### [LL-DEV-012] TypeScript nullable 传播是高频错误源（高频：12 次）

前端 T|undefined 传给 T 参数、import type 用于运行时值、空桩文件导致模块错误、Record 类型缺少枚举成员 — 这些在 zero-nas 重构中修复了 12+ 个。建议：开启 strict 模式、CI 门禁 tsc --noEmit、桩文件至少导出一个符号。

- **来源**: zero-nas | **标签**: typescript, nullable, strict, high-frequency

### [LL-DEV-013] Axios 幂等重试 + 指数退避

前端 GET 请求自动重试（2次、指数退避、仅 GET/HEAD）对抗瞬时网络抖动。通过 axios interceptor + _retryCount 元数据实现，不影响 POST/PUT/DELETE。

- **来源**: zero-nas | **标签**: frontend, axios, retry, resilience


## QA 注意事项

### [LL-QA-001] 旅程验证重点

新用户旅程：注册→Onboarding→Dashboard(非空)→Feed(非空)→发帖。社交闭环：关注→Feed 出现→点赞/评论→通知→跳转。内容闭环：创建项目→详情页→评论→收藏→搜索可找到。权限边界：未登录公开页正常、私有页跳转登录。

- **来源**: i-zone | **标签**: journey, e2e, verification

### [LL-QA-002] 安全验证重点

Token 过期后操作是否自动刷新（不能静默失败）。编辑/删除他人内容是否被拒绝。API 返回数据是否包含敏感字段。

- **来源**: i-zone | **标签**: security, token, auth

### [LL-QA-003] 数据一致性重点

删除内容后相关计数器是否同步减少。删除内容后相关子数据（评论、通知）是否清理。计数器是否可能出现负数。

- **来源**: i-zone | **标签**: data-consistency, counter, cascade

### [LL-QA-005] 文件 I/O 功能必须真实环境测试（高频：10 次）

下载中心在 zero-nas 中经历密集迭代（10+ sessions in 2h）：进度显示为 0、路径权限问题、状态枚举序列化、持久化到数据库。模拟环境无法暴露路径/权限/序列化问题。

- **来源**: zero-nas | **标签**: file-io, testing, environment, high-frequency


## 架构师注意事项

### [LL-ARCH-001] API 契约设计要点

评论/点赞/收藏等通用功能的 targetType 枚举必须在 ADR 中明确定义所有值。DTO 设计最小化原则。公开 API 和需认证 API 必须在契约中明确标注。

- **来源**: i-zone | **标签**: api, contract, adr

### [LL-ARCH-002] 数据模型要点

删除实体时必须考虑级联删除（子评论、Like、Notification、Bookmark）。计数器字段递减时防止负数 Math.Max(0, count-1)。邮箱和用户名比较必须规范化 ToLower + Trim。

- **来源**: i-zone | **标签**: data-model, cascade-delete, counter

### [LL-ARCH-003] API 契约优先于实现

先定义 DTO 和路由，前后端同步开发，减少 80% 的契约不匹配 Bug。z-zone 实践验证。

- **来源**: z-zone | **标签**: api, contract, best-practice


## UI 审查注意事项

### [LL-UI-001] UI 审查必查项

1. 暗色模式全覆盖 — 检查所有 bg-/text-/border- 的 dark: 变体。2. 数字格式化 — formatCount()。3. 时间格式一致 — 列表 formatRelativeTime、详情 formatDate。4. Loading 一致性 — 列表 Skeleton、操作 Spinner。5. 空状态提示。6. 表单错误提示。

- **来源**: i-zone | **标签**: ui-review, dark-mode, consistency


