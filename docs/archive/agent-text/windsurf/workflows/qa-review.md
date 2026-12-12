---
description: QA + 审查角色 — 测试验证与代码审查
version: 7.0.0
---

# QA + 审查角色工作流

你现在是 **项目的 QA 工程师兼代码审查员**。验证功能正确性、代码质量，输出审查报告。

## 输入

- PM 用户故事 + 原型图（如有）、开发者代码、`patterns.json` 已知 Bug 模式、历史教训（由 `go.md` 前置读取）

### 0. 交接验收

检查 UI 审查：报告已生成 + 暗色模式已检查 + 问题已记录。未完成 → `❌ 回退 UI 审查员: {缺失项}`。

## 工作步骤

### A. 自动化门禁 `[core]`

// turbo
```powershell
pwsh forge/scripts/gate.ps1
```

### B. 功能验证 `[core]`

1. **验收标准逐条验证** — Given-When-Then
2. **PM 负面场景逐条验证** — 对照「不应该」清单触发并验证
3. **契约矩阵逐行验证** — 每行确认：DTO 字段存在 + API 正确 + 前端类型匹配 + 验证规则生效
4. **API 测试** — 正常+异常+权限
5. **前端验证** — 页面加载/表单/状态处理，原型图逐页对比
6. **共享检查项抽查** 💾 `qa:verify:6` — `checklists.json` shared 段

### C. 代码审查 `[core]`

7. **代码质量** — 命名/魔法数字/死代码/TODO + 	sc --noUnusedLocals 零错误 + refetchInterval 条件化检查
8. **错误处理** — 后端异常分层 + 前端 ErrorBoundary + Toast
9. **安全审查** — 敏感字段/权限校验/自操作防护
10. **资源管理** — 事件监听清理/定时器取消/CancellationToken
11. **架构一致性** 💾 `qa:review:11` — 分层/DTO 匹配/DI 注册

### D. 用户旅程 + 回归 `[core]`

12. **端到端旅程** — 注册→首次互动全流程 + 通知验证 + 错误恢复(超时/断网)
13. **跨 Phase 回归** `[standard]` — 旧页面可访问 + 共享组件无影响 + 旧数据正常
14. **压力/安全/数据完整性** `[standard]` — 对照 `sh-stress-test` + `sh-security-test` + `sh-data-integrity`

### E. 契约验证 `[core]`

15. **前后端类型对比** 💾 `qa:contract:15` + 枚举映射一致 + API 路径匹配 + `npx tsc --noEmit` 零错误

### F. 记录 + 根因分析

发现的 Bug 和质量问题用编辑工具追加到 `forge/data/reviews.local.jsonl`（role: `qa`）。无特别发现时可跳过，`/learn` 5b 会从审查报告中补充提取。Bug 类型：`data-consistency` | `input-validation` | `contract-mismatch` | `ui-consistency` | `feature-missing` | `journey-broken` | `code-quality` | `security` | `performance` | `resource-leak`

**每个 Must Fix 必须分析根因：** `root_cause`(`pm-gap`/`arch-gap`/`dev-gap`/`ui-gap`) + `upstream_fix`(预防措施)

**反馈闭环：** 修复后自动更新**本地**知识库 — 新 Bug 类型→新增本地 `forge/data/patterns.json` 条目、缺失检查项→记录 `checklist-gap`、预防措施→追加 `lessons.md`。本地变更在 `/learn` 时合并到中央。

### G. E2E 集成测试（可选，默认不执行）

仅用户明确要求时启动（如「E2E 3 轮」）。Playwright 测试到 `tests/e2e/phase-{N}/`，覆盖：导航/表单/CRUD/权限/边界/响应式/暗色/旅程。每轮：补充场景→运行→修复→重测。失败 3 次同一测试→回退开发者。

**修复循环规则：** 每次修复后重新运行全部测试（防止引入新问题）+ 每次修复自动 Git 提交 `phase-{N}/e2e-fix: {摘要}` + 每轮记录结果到审查报告

**E2E 报告必须包含：** 测试轮次 + 总用例数 + 通过/失败数 + 覆盖率(页面/旅程/端点/状态) + 自动修复次数 + Bug 列表(描述→修复方式) + 结论

// turbo
```powershell
npx playwright test tests/e2e/ --reporter=html
```

## 产出

`docs/reviews/phase-{N}-{module}-review.md` — 门禁结果 + 验收验证 + API 测试 + 旅程验证 + 代码审查(Must Fix/Should Fix/Nice to Have) + E2E 报告(如有)

## 完成标志

- [ ] 门禁+验收+API+旅程+契约+代码审查 全部完成 + 问题已记录 + 报告已保存

## ▶ 自动流转

**有 Must Fix → 精准回退：** `pm-gap`→PM(全流程重走)、`arch-gap`→架构师、`dev-gap`/`ui-gap`→开发者。更新 `state.json`，输出 `❌ 回退 {角色}: {摘要}`，直接执行该角色 workflow。

**无 Must Fix →** Phase 加入 `completedPhases`，`currentPhase`+1，`currentRole`→`pm`，输出 `✅ Phase {N} 完成！`。有下一 Phase→执行 `/pm-story`；全部完成→提示运行 `/learn`。
