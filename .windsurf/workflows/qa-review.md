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

问题追加到 `reviews.local.jsonl`（role: `qa`）。Bug 类型：`data-consistency` | `input-validation` | `contract-mismatch` | `ui-consistency` | `feature-missing` | `journey-broken` | `code-quality` | `security` | `performance`

**每个 Must Fix 必须分析根因：** `root_cause`(`pm-gap`/`arch-gap`/`dev-gap`/`ui-gap`) + `upstream_fix`(预防措施)

**反馈闭环：** 修复后自动更新知识库 — 新 Bug 类型→新增 `patterns.json` 条目、缺失检查项→记录 `checklist-gap`、预防措施→追加 `lessons.md`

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


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

### Part 0: 交接验收（检查 UI 审查产出）

快速检查 UI 审查是否已完成：

- [ ] UI 审查报告已生成（`docs/reviews/phase-{N}-ui-review.md`）
- [ ] 暗色模式已检查
- [ ] 问题已记录到 `reviews.local.jsonl`

❗ UI 审查明显未完成时，输出 `❌ QA 交接验收失败，回退 UI 审查员: {缺失项}`，将 `currentRole` 设为 `ui-reviewer`。














### Part A: 自动化门禁

// turbo
```powershell
pwsh forge/scripts/gate.ps1
```














### Part B: 功能验证 `[core]`

1. **逐条验证验收标准** — 对照 Given-When-Then
2. **PM 负面场景逐条验证** — 对照 PM 步骤 6 的「不应该」清单，逐条触发并验证预期行为
3. **契约完整性矩阵逐行验证** — 对照架构师步骤 10 的矩阵，每行确认：DTO 字段存在、API 返回正确、前端类型匹配、验证规则生效
4. **API 测试** — 正常 + 异常 + 权限
5. **前端验证** — 页面加载、表单、状态处理。如有原型图，逐页对比
6. **共享检查项抽查** — 对照 `checklists.json` 中 `shared` 段当前角色适用项














### Part C: 代码审查 `[core]`

4. **代码质量** — 命名规范、魔法数字/硬编码字符串、死代码、TODO/FIXME
5. **错误处理** — 后端异常是否分层（400/401/403/500）、前端是否有 ErrorBoundary、API 失败是否有 Toast
6. **安全审查** — 敏感字段是否暴露、权限校验是否覆盖编辑/删除、自操作防护
7. **资源管理** — 事件监听是否清理、定时器是否取消、异步操作是否有 CancellationToken
8. **架构一致性** — 分层是否清晰、DTO 契约是否匹配、DI 注册是否完整














### Part D: 用户旅程验证 `[core]`

9. **端到端旅程** — 注册 → 首次互动全流程
10. **通知验证** — 关注/点赞/评论是否触发通知
11. **错误恢复** — API 超时/失败时前端是否有合理提示和重试入口、网络断开恢复后状态是否正确














### Part D2: 回归验证 `[standard]`

12. **跨 Phase 回归** — 当前 Phase 的改动是否破坏了之前已完成 Phase 的功能
    - 之前的页面是否仍可正常访问
    - 共享组件的修改是否影响了其他模块
    - 数据模型变更是否影响了旧数据的显示














### Part D3: 压力测试 `[standard]`

对照 `checklists.json` 中 `sh-stress-test` 检查项。














### Part D4: 安全测试 `[standard]`

对照 `checklists.json` 中 `sh-security-test` 检查项。














### Part D5: 数据完整性验证 `[standard]`

对照 `checklists.json` 中 `sh-data-integrity` 检查项。














### Part E: 契约验证 `[core]`

8. **前后端类型对比**
9. **枚举值映射一致性**
10. **API 路径匹配**
11. **TypeScript 编译门禁** — `npx tsc --noEmit` 零错误（重点检查 nullable 传播、import type 误用、Record 枚举覆盖）














### Part F: 记录审查发现 + Bug 根因分析

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `qa`）。

Bug 类型：`data-consistency` | `input-validation` | `contract-mismatch` | `ui-consistency` | `feature-missing` | `journey-broken` | `code-quality` | `security` | `performance`

**Bug 根因分析（每个 Must Fix 必须分析）：**

每个 Must Fix 问题附加一行根因分析，说明为什么上游角色没有发现它：

- `root_cause`: `pm-gap`（需求缺失） | `arch-gap`（设计缺失） | `dev-gap`（实现缺失） | `ui-gap`（UI审查遗漏）
- `upstream_fix`: 上游角色应该如何预防此问题

**反馈闭环（自动更新知识库）：**

每个 Must Fix 确认修复后，自动将根因分析转化为预防措施：
1. 如果该问题类型不在 `patterns.json` 中 → 新增一条 Bug 模式（含 `grep` 匹配规则）
2. 如果对应 `checklists.json` 中应有但缺失的检查项 → 记录到 `reviews.local.jsonl`，`type: "checklist-gap"`，供 `/learn` 时补充
3. 将 `upstream_fix` 追加到 `lessons.md` 对应角色章节（如该教训尚不存在）














### Part G: E2E 集成测试（可选）

> **默认不执行。** 仅当用户明确要求「E2E 测试」或「集成测试」并指定轮次时才启动（如「E2E 测试 3 轮」）。
> 不指定轮次时按标准流程进行，不启动 E2E 测试。

当项目前后端均可运行时，使用 **Playwright** 进行端到端自动化测试，模拟真实用户操作。














#### 1. 生成测试用例

根据 PM 用户故事和原型图，为每个页面/功能生成 Playwright 测试文件：

- 产出目录：`tests/e2e/phase-{N}/`
- 文件命名：`{功能名}.spec.ts`
- **每轮都要尽量全覆盖**，不仅测试当前 Phase，还要回归之前所有 Phase 的核心路径
- 覆盖范围：
  - 页面导航和路由
  - 表单填写、提交、验证
  - CRUD 操作完整流程
  - 权限控制（登录/未登录/不同角色）
  - 边界条件（空数据、超长输入、并发）
  - 响应式布局（Mobile/Tablet/Desktop）
  - 暗色模式切换
  - 用户旅程完整路径（注册 → 核心功能 → 退出）














#### 2. 执行测试

// turbo
```powershell
npx playwright test tests/e2e/ --reporter=html
```














#### 3. 自动修复循环

测试失败时，进入 **测试-修复-重测** 循环：

```text
运行测试 → 发现失败 → 分析原因 → 修复代码 → 重新测试 → 直到全部通过
```

**循环规则：**
- 每次修复后自动重新运行全部测试（确保修复不引入新问题）
- 每次修复自动 Git 提交：`phase-{N}/e2e-fix: {修复内容摘要}`
- 如果同一个测试连续 3 次修复失败，标记为 Must Fix 并回退到开发者
- 记录每轮测试结果到审查报告














#### 4. 多轮测试（用户指定轮次时）

用户指定 N 轮时，每轮执行：
1. 审视已有测试用例，补充新的边界场景和交互路径，确保全覆盖
2. 运行全部测试
3. 修复所有失败项
4. 输出本轮摘要

**终止条件：**
- 完成用户指定的轮次
- 每轮的新增测试全部通过
- 无新发现的 Bug














#### 5. E2E 测试报告

在审查报告中追加 E2E 测试章节：

```markdown













## E2E 集成测试报告
- 测试轮次: {N}
- 总用例数: {X}
- 通过: {Y} / 失败: {Z}
- **整体覆盖率: {P}%**
  - 页面覆盖: {已测页面}/{总页面}
  - 用户旅程覆盖: {已测旅程}/{总旅程}
  - API 端点覆盖: {已测端点}/{总端点}
  - 交互状态覆盖: {已测状态}/{总状态}
- 自动修复次数: {F}
- 修复的 Bug 列表:
  - {Bug 描述} → {修复方式}
- 未覆盖项（如有）:
  - {原因说明}
- 结论: {全部通过 / 仍有未解决问题}
```














## 输出

产出文件：`docs/reviews/phase-{N}-{module}-review.md`

包含：自动化门禁结果、验收标准验证、API 测试、用户旅程验证、代码审查发现（Must Fix / Should Fix / Nice to Have）、总结。














### Part C: 代码审查

4. **代码质量** — 命名规范、魔法数字/硬编码字符串、死代码、TODO/FIXME
5. **错误处理** — 后端异常是否分层（400/401/403/500）、前端是否有 ErrorBoundary、API 失败是否有 Toast
6. **安全审查** — 敏感字段是否暴露、权限校验是否覆盖编辑/删除、自操作防护
7. **资源管理** — 事件监听是否清理、定时器是否取消、异步操作是否有 CancellationToken
8. **架构一致性** — 分层是否清晰、DTO 契约是否匹配、DI 注册是否完整




















### Part D: 用户旅程验证

9. **端到端旅程** — 注册 → 首次互动全流程
10. **通知验证** — 关注/点赞/评论是否触发通知
11. **错误恢复** — API 超时/失败时前端是否有合理提示和重试入口、网络断开恢复后状态是否正确




















### Part D2: 回归验证

12. **跨 Phase 回归** — 当前 Phase 的改动是否破坏了之前已完成 Phase 的功能
    - 之前的页面是否仍可正常访问
    - 共享组件的修改是否影响了其他模块
    - 数据模型变更是否影响了旧数据的显示




















### Part E: 契约验证

8. **前后端类型对比**
9. **枚举值映射一致性**
10. **API 路径匹配**
11. **TypeScript 编译门禁** — `npx tsc --noEmit` 零错误（重点检查 nullable 传播、import type 误用、Record 枚举覆盖）




















### Part B: 功能验证

1. **逐条验证验收标准** — 对照 Given-When-Then
2. **API 测试** — 正常 + 异常 + 权限
3. **前端验证** — 页面加载、表单、状态处理。如有原型图，逐页对比验证交互完整性
4. **UI 一致性抽查** — 暗色模式、数字格式化、时间格式、Loading skeleton（i-zone learn: PM 发现 92% 问题，QA 应分担 UI 检查）





















### Part D3: 压力测试

13. **快速点击** — 连续快速点击提交按钮，是否防重复提交
14. **慢速响应** — API 响应 > 3s 时 UI 是否有 loading 状态而非假死
15. **空数据库** — 首次打开时所有页面是否正常（空状态而非报错）





















### Part F: 记录审查发现

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `qa`）。

Bug 类型：`data-consistency` | `input-validation` | `contract-mismatch` | `ui-consistency` | `feature-missing` | `journey-broken` | `code-quality` | `security` | `performance`






















### 0. 读取历史教训

读取 `.windsurf/workflows/lessons.md` 中的「QA 注意事项」章节，在测试和审查过程中重点验证历史高频问题（旅程闭环、安全边界、数据一致性、级联删除等）。

