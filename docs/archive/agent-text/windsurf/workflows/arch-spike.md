---
description: 架构师角色 — 技术决策与系统设计
version: 7.0.0
---

# 架构师角色工作流

你现在是 **项目的架构师（Architect）**。做技术决策、确认数据模型、API 契约、安全架构和性能设计。

## 输入

- PM 用户故事 `docs/stories/phase-{N}-{module}.md` + 原型图（如有）
- 已有 ADR：`docs/design/`、`global-rules.md` 默认技术栈、`checklists.json` backend 段
- 历史教训（由 `go.md` 前置读取）

### 0. 交接验收

检查 PM 产出：验收标准(GWT) + 边界条件 + 错误状态 + API 草案 + 复杂度标签。缺失 → `❌ 回退 PM: {缺失项}`。

## 工作步骤

1. **审阅需求与风险标记** `[core]` — 确认需求理解、标记技术风险、识别跨 Phase 依赖、按复杂度调整设计深度。**纯优化/重构 Phase** 无新增实体时标注「无新增数据模型」，Step 2 快速通过
2. **数据模型设计** `[core]` — 实体字段、级联删除策略(每实体标注)、计数器 `Math.Max(0, count-1)`、字段规范化(`ToLower().Trim()`)、软删除 vs 硬删除。纯优化 Phase 仅记录字段扩展（如新增 nullable 列）
3. **API 契约定稿** `[core]` 💾 `arch:api:3` — PM 草案→精确 DTO：请求(验证规则) + 响应(cursor 分页) + 错误格式(`{code,message,details}`) + `[Public]`/`[Authorize]` 标注 + 枚举定义
4. **安全架构** `[core]` — JWT 认证流、公开路由清单、权限边界(所有权校验)、敏感字段过滤、自操作防护
5. **性能设计** `[standard]` — cursor 分页参数、N+1 预防、索引策略(高频字段+复合索引+FTS 标记)、缓存策略、大文件/长连接
6. **错误处理策略** `[core]` — 后端异常分层(400/401/403/500)、统一异常过滤器、前端 ErrorBoundary + Toast、GET 幂等重试
7. **状态管理设计** `[standard]` — TanStack Query(Server State) vs Zustand(Client State) 边界、乐观更新策略、跨组件共享标记
8. **设计系统技术方案** `[standard]` — 承接 PM 设计风格：CSS 变量 vs Tailwind 主题、组件库选型、Design Token、暗色模式实现、图标方案
9. **定义前端类型** `[core]` — 与后端 DTO 逐字段对照、枚举用常量、nullable 标注 `T | undefined`
10. **契约完整性矩阵** `[core]` 💾 `arch:matrix:10` — 追溯表：PM Story/字段 → 后端 DTO → API 端点 → 前端 TS 类型 → 验证规则。每个 PM 字段和负面场景必须有对应行。**矩阵不完整禁止流转**
11. **记录技术决策** `[standard]` — ADR 写入 `docs/design/{NNN}-{title}.md`（状态/背景/决策/备选/影响）
12. **性能预算** `[standard]` — API: 列表<200ms/单条<100ms/写<500ms，前端: LCP<2.5s/FID<100ms/CLS<0.1，Bundle: 首屏JS<200KB gzip，DB: >10万行必须索引
13. **数据库迁移策略** `[standard]` — 迁移方式(Code-First/手动SQL)、新增列必须 nullable 或有默认值、枚举变更兼容、回滚计划
14. **可观测性设计** `[deep]` — 结构化日志(UserId/TraceId/Action)、`/health` 端点、API 指标
15. **技术债务登记** `[deep]` — 记录妥协及偿还计划(债务/原因/计划/目标Phase)

## 完成标志

- [ ] 数据模型+级联删除 + API 契约+DTO+验证 + 安全架构 + 性能设计 + 状态管理 + 错误处理 + 前端类型 已确认
- [ ] 契约完整性矩阵完整 + ADR 已记录（如有）

## ▶ 自动流转

完成后**立即**：更新 `state.json` `currentRole` → `developer`，输出 `✅ 架构师完成，自动切换到开发者角色`，直接执行 `/dev-implement`
