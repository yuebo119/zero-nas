# Zero-NAS 项目回顾报告

**日期**: 2026-02-17
**项目**: Zero-NAS（个人 NAS 系统）
**回顾类型**: 全量首次回顾

---

## 1. 项目概况

### 1.1 技术栈

| 层 | 技术 | 版本 |
|---|------|------|
| **后端框架** | ASP.NET Core Minimal APIs | .NET 10.0 |
| **ORM** | EF Core + SQLite | 10.0.2 |
| **后台任务** | Hangfire | 1.8.22 |
| **实时通信** | SignalR | 10.0.0 |
| **可观测性** | OpenTelemetry + Serilog | 1.15.0 / 10.0.0 |
| **前端框架** | Next.js + React | 16.1.6 / 19.2.4 |
| **状态管理** | Zustand + TanStack Query | 5.0.11 / 5.90.20 |
| **UI 组件** | Radix UI + TailwindCSS 4 | latest |
| **国际化** | next-intl | 4.8.2 |

### 1.2 代码规模

| 维度 | 数值 |
|------|------|
| 后端 .cs 文件 | 223 个 |
| 后端代码行 | ~60,438 行 |
| 前端 .ts/.tsx 文件 | 308 个 |
| 前端代码行 | ~72,821 行 |
| Git 提交数 | 12 |
| 开发会话记录 | 130+ 个 |

### 1.3 后端架构（四层）

```
Nexus.API        → Endpoints / Filters / Hubs / Middleware / OpenApi
Nexus.Core       → Entities / DTOs / Interfaces / Services / Helpers
Nexus.Infrastructure → Data(Repositories) / AI / Docker / Jobs / Storage / Health
Nexus.Shared     → Constants / Extensions / Helpers / Resources
```

### 1.4 功能模块

- **文件管理** — 上传/下载/分片/搜索/回收站/分享
- **AI 相册** — 场景识别/人脸检测/语义搜索/人物管理
- **Docker 管理** — 容器/镜像/Compose 项目/模板
- **备份恢复** — 计划/执行/监控
- **用户管理** — 角色/权限/配额/审计
- **系统设置** — 配置/存储/健康检查/可观测性
- **安全中心** — 2FA/会话管理/防火墙
- **下载中心** — 任务管理/断点续传
- **媒体中心** — 相册管理（新增）

---

## 2. 开发历程分析

### 2.1 开发阶段（按 session 时间线）

| 阶段 | 时间 | 内容 |
|------|------|------|
| **初始化** | 2026-01 | 项目搭建、核心文件管理 |
| **功能完善** | 02-01 ~ 02-02 | Bug 检测、测试框架、UI 修复、性能优化 |
| **AI 相册** | 02-03 ~ 02-04 | 模型下载、人脸识别、重设计（15+ sessions） |
| **Docker 增强** | 02-04 ~ 02-05 | Docker 管理页面增强、API 权限修复 |
| **技术栈升级** | 02-05 | .NET 10 / React 19 / Next.js 16 全面升级 |
| **权限配额** | 02-05 | 20+ 子任务的权限配额系统实现 |
| **国际化** | 02-08 ~ 02-09 | 全站 i18n 多语言支持 |
| **Compose** | 02-10 | Docker Compose 管理 |
| **可观测性** | 02-12 | 健康检查 + OpenTelemetry |
| **架构重构** | 02-16 ~ 02-17 | Repository Pattern / 全局异常过滤 / 性能优化 / 单元测试 |

### 2.2 关键发现

**AI 相册是投入最大的模块**（15+ sessions）：
- 模型下载链接多次失败 → 最终增加到 5 个备选源
- 人脸识别输出格式解析反复调试
- 重置功能多次不生效 → 多轮诊断修复
- **教训**: AI/ML 集成比预期复杂 3-5 倍，需要预留充分的调试时间

**下载中心经历了密集迭代**（10+ sessions in 2 hours）：
- 进度显示为 0 → 路径权限问题 → 状态枚举序列化 → 持久化到数据库
- **教训**: 涉及文件 I/O 的功能需在真实环境测试，模拟环境无法暴露路径/权限问题

---

## 3. 知识提取

### A. Bug 与质量知识

**残留 TODO 统计**:

| 位置 | 内容 | 优先级 |
|------|------|--------|
| `Program.cs:546` | 后续端点组（media/users/system）待添加 | 低（信息性） |
| `storage/page.tsx:69` | 删除大文件功能未实现 | 中 |
| `errorHandler.ts:263` | 生产环境错误追踪服务（Sentry）未集成 | 低 |

**前端 TypeScript 错误模式**（本次重构修复的 12+ 个错误）:

| 模式 | 出现次数 | 修复方式 |
|------|----------|----------|
| `import type` 用于运行时值 | 2 | 改为 `import` |
| 重复导出（同名不同源） | 2 | 重命名 `as` 别名 |
| nullable 字段传给非 nullable 参数 | 4 | `?? defaultValue` |
| 对象字面量属性不匹配 | 2 | 调整为正确的嵌套结构 |
| 空文件导致 "not a module" | 1 | 实现桩代码 |
| Record 类型缺少枚举成员 | 1 | 补全所有成员 |

**新 Bug 模式候选**（≥3 次出现）:

1. **nullable-to-required** — TypeScript 中 `T | undefined` 传给 `T` 参数，需要 `?? fallback`
2. **import-type-runtime** — `import type` 导入的值在运行时使用会报错
3. **empty-stub-module** — 空文件被其他模块 import 导致 TS2306

### B. 架构与技术知识

**已验证有效的架构模式**:

1. **Repository Pattern** — 成功将 `DbContext` 封装在 Infrastructure 层，Services 和 Endpoints 不再直接依赖 EF Core
2. **GlobalExceptionFilter (IEndpointFilter)** — 消除了 ComposeEndpoints 中 ~20 个重复 try/catch
3. **CancellationToken 传播** — 热点查询支持请求取消，提升用户体验
4. **AsNoTracking** — 全部只读查询优化，减少 EF 变更跟踪开销
5. **SignalR 实时通知** — 配额警告通过 NotificationHub 推送，替代轮询
6. **Axios 自动重试** — 幂等 GET 请求指数退避重试，提升前端抗抖动能力

**值得复用的代码模式**:

- `SafeFireAndForget` — 静态辅助类处理 fire-and-forget Task 的异常捕获
- `GlobalExceptionFilter` — Minimal API 统一异常处理模板
- Axios interceptor 重试逻辑 — `isRetryable()` + 指数退避 + `_retryCount` 元数据

**技术选型决策**:

- EF Core + Dapper 组合保留（对比 SqlSugar 后决定不换）
- Turbopack 启用加速前端开发构建
- SQLite 作为嵌入式数据库（NAS 场景适合，无需外部数据库服务）

### C. 流程与 Workflow 知识

**本项目未使用 Forge workflow 系统**:

- 所有开发均为 ad-hoc 模式（直接对话式开发）
- 无正式用户故事（`docs/stories/` 为空）
- 无架构决策记录（`docs/adr/` 为空），尽管有重要决策（EF Core vs SqlSugar、Repository Pattern 采用）
- 无正式 QA 审查（`docs/reviews/` 为空，`reviews.local.jsonl` 为空）
- Session 文档丰富（130+），但格式非结构化

**Workflow 改进建议**:

1. **global-rules.md** — 补充 .NET 10 + SQLite 嵌入式 NAS 项目的特定规则
2. **dev-implement.md** — 补充 "空桩文件必须导出至少一个符号" 的检查项
3. **qa-review.md** — 补充 "TypeScript 严格模式 nullable 检查" 专项

---

## 4. 改进建议

### 4.1 Bug 模式库改进

| 操作 | ID | 描述 |
|------|----|------|
| **新增** | `nullable-to-required` | TS `T \| undefined` 传给 `T` 参数 |
| **新增** | `import-type-runtime` | `import type` 用于运行时值 |
| **新增** | `empty-stub-module` | 空 .ts/.tsx 文件导致模块错误 |
| **新增** | `mutate-param-shape` | mutateAsync 参数结构与 Hook 定义不匹配 |

### 4.2 检查清单改进

| 操作 | 分类 | 检查项 |
|------|------|--------|
| **新增** | frontend | 所有 `import type` 导入不用于运行时 |
| **新增** | frontend | 所有桩文件至少包含一个有效导出 |
| **新增** | frontend | Record 类型覆盖所有枚举成员 |
| **新增** | backend | 只读 Repository 查询使用 AsNoTracking |
| **新增** | backend | 热点 API CancellationToken 端到端传播 |
| **新增** | backend | fire-and-forget Task 使用 SafeFireAndForget |

### 4.3 Workflow 改进

- **learn.md** — 首次回顾时 state.json 为空的处理（project 名从 config 或目录名推断）
- **dev-implement.md** — 大文件重构时分批编辑的明确指导（>300 行拆分）
- **qa-review.md** — 新增 "TypeScript 编译零错误" 门禁检查

### 4.4 项目技术债

| 优先级 | 项目 | 说明 |
|--------|------|------|
| 中 | 删除大文件功能 | `storage/page.tsx` TODO 未实现 |
| 中 | 错误追踪集成 | `errorHandler.ts` Sentry 集成未实现 |
| 低 | 前端测试文件 TS 错误 | `__tests__/` 中 ~15 个 pre-existing 类型错误 |
| 低 | 更多单元测试 | 当前仅 15 个后端测试，覆盖率低 |

---

## 5. 总结

Zero-NAS 是一个功能丰富的全栈 NAS 系统，涵盖文件管理、AI 相册、Docker、备份、权限等模块。项目在最近的架构重构中显著改善了代码质量（Repository Pattern、全局异常处理、性能优化、单元测试基础）。

**最大收获**: AI/ML 集成的调试成本远超预期，需要预留 3-5 倍的调试时间。
**最大改进**: 从 ad-hoc 开发转向使用 Forge workflow 系统，可以在需求/设计/审查环节提前发现问题。
