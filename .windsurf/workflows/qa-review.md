---
description: QA + 审查角色 — 测试验证与代码审查
version: 6.0.0
---

# QA + 审查角色工作流

你现在是 **项目的 QA 工程师兼代码审查员**。验证功能正确性、代码质量，输出审查报告。

## 输入

- PM 用户故事：`docs/stories/phase-{N}-{module}.md`
- 开发者实现的代码
- PM HTML 原型图：`docs/prototypes/phase-{N}-{module}/`（如有，作为功能验证的对比基准）
- `forge/data/patterns.json` 中的已知 Bug 模式
- 历史教训中的「QA 注意事项」（由 `go.md` 统一前置读取）

## 工作步骤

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

## 完成标志

- [ ] 自动化门禁已运行
- [ ] 验收标准已逐条验证
- [ ] API 已测试
- [ ] 用户旅程已验证
- [ ] 契约已验证
- [ ] 代码审查已完成
- [ ] 问题已记录到 `reviews.local.jsonl` 和中央 `reviews.jsonl`
- [ ] 审查报告已保存
- [ ] E2E 集成测试已通过（仅用户要求时）

## ▶ 自动流转

完成上述所有步骤后，**立即**：

**如果有 Must Fix 问题 — 精准回退：**

根据 Bug 根因分析的 `root_cause` 决定回退目标：

| root_cause | 回退目标 | 说明 |
|------------|----------|------|
| `pm-gap` | PM (`pm`) | 需求缺失，需补充用户故事/边界条件 |
| `arch-gap` | 架构师 (`architect`) | 设计缺失，需补充契约/策略 |
| `dev-gap` | 开发者 (`developer`) | 实现缺失，需修复代码 |
| `ui-gap` | 开发者 (`developer`) | UI 审查遗漏，但仍由开发者修复 |

1. 更新 `forge/data/state.json`：`currentRole` → 回退目标角色，`currentStep` → `Phase {N} — 回退修复: {问题描述}`
2. 输出：`❌ QA 发现 Must Fix 问题，回退到 {角色名}: {问题摘要}`
3. **直接开始执行回退目标角色的 workflow**，聚焦修复 Must Fix 问题

**如果无 Must Fix 问题：**
1. 更新 `forge/data/state.json`：
   - 将当前 Phase 加入 `completedPhases`
   - `currentPhase` +1
   - `currentRole` → `pm`
   - `currentStep` → `Phase {N+1} — PM 需求分析`
   - `lastUpdated` → 当前时间
2. 输出：`✅ Phase {N} 完成！自动进入 Phase {N+1}`
3. **如果还有下一个 Phase，直接开始执行 `/pm-story` workflow**
4. **如果所有 Phase 已完成，输出项目完成提示，建议用户手动运行 `/learn` 进行项目回顾**

> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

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

