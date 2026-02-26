---
description: 总调度 — 串联所有角色完成开发流程
version: 2.1.0
---

# 总调度工作流

协调 PM→架构师→开发者→UI 审查→QA 五角色自动流转。Agent 直接读写 `forge/data/state.json`，不依赖脚本。

**数据架构：** `/go` 期间只读写**本地** `forge/data/`（state.json + reviews.local.jsonl + patterns.json + checklists.json）。中央数据（`config.json.centralforge` 路径下的 patterns.json + reviews.jsonl）仅在 `/learn` 时合并更新。

## 流程模式

| 模式 | 触发 | 说明 |
|------|------|------|
| 标准 | `/go` | PM→架构→开发→UI→QA 单轮 |
| 快速 | `/go 快速` | 3轮PM审查 → 2轮流程 → 3轮E2E，~8轮，连续2轮无新发现提前终止 |
| 高级 | `/go 高级` | 构建(3+1+3)→稳定(2+1+2)→打磨(1+1+1)，~15轮漏斗收敛 |

**高级流程：** 构建阶段 3轮PM深度审查+完整流程+3轮E2E → 稳定阶段 2轮PM回顾+精修(跳架构)+2轮E2E → 打磨阶段 1轮PM终审+精修+1轮E2E。连续2轮无新发现可跳阶段。

## 执行步骤

### 1. 读取状态

读取 `config.json` + `state.json`。`config.json` 不存在时，`centralforge` 降级为本地 `forge/`。缺少字段自动补全：`workflowMode`→`standard`、`advancedStage`→`""`、`advancedRound`→`0`、`stageProgress`→`{pmRounds:0,flowRounds:0,e2eRounds:0}`、`currentStep`→`""`、`stepSummary`→`""`。

`project` 为空时询问项目名称和 Phase 列表，初始化 `currentRole`→`pm`，`currentPhase`→`0`。

**流程模式 state 字段映射：** 标准→`workflowMode:"standard"`；快速→`workflowMode:"quick"`，用 `advancedRound` 追踪当前轮次，`stageProgress:{pmRounds,flowRounds,e2eRounds}` 记录各阶段进度；高级→`workflowMode:"advanced"`，`advancedStage` 依次为 `build`→`stabilize`→`polish`，阶段切换时重置 `stageProgress`。

### 2. 显示状态 + 执行当前角色

输出：`📋 项目: {project} | Phase {N}/{total} | 角色: {role} | 模式: {mode}`。

**恢复模式：** `currentStep` 非空时为中断恢复，输出 `✅ 恢复: {currentStep} — {stepSummary}`，**跳过已完成步骤**，从 `currentStep` 继续执行。仅读取当前角色已产出的文件作为上下文（不重新生成）。

**前置读取：** `lessons.md` 当前角色章节 + `checklists.json` shared 段当前角色适用项（按 `roles` 过滤） + `patterns.json`（QA/开发者用于扫描和反馈闭环）

**复杂度感知：** PM 标注 `simple`→仅 `[core]`、`standard`→`[core]+[standard]`（默认）、`complex`→全部含 `[deep]`

读取 `currentRole` 直接执行对应 workflow：`pm`→`/pm-story` | `architect`→`/arch-spike` | `developer`→`/dev-implement` | `ui-reviewer`→`/ui-review` | `qa`→`/qa-review`

### 3. 角色流转

`pm → architect → developer → ui-reviewer → qa → (下一 Phase pm)`。PM 多轮审查仅用户要求时启动。

### 4. 硬门禁（⚠️ 一次成型核心）

每角色流转前必须通过：PM(验收标准+负面场景+边界) | 架构师(矩阵覆盖所有字段和负面场景) | 开发者(自测全过+gate无❌) | UI(报告+记录) | QA(验收+契约验证)。未通过 → `⚠️ 终检未通过: {项}`，留在当前角色修复。

### 4a. 自动推进

硬门禁通过后自动：增量知识保存(4b) → 更新 `state.json`（清空 `currentStep`+`stepSummary`，更新 `lastUpdated`）→ Git 提交。QA 完成时 Phase 加入 `completedPhases`，`currentPhase`+1。全部完成 → 提示 `/learn`。

### 4b. 增量知识保存（仅 UI 审查 + QA）

**UI 审查员和 QA** 完成后，用编辑工具将发现的问题逐条追加到 `forge/data/reviews.local.jsonl`：

```json
{"timestamp":"2026-01-01T00:00:00+08:00","project":"项目名","phase":1,"role":"qa","type":"code-quality","severity":"medium","title":"一句话摘要","content":"详情","tags":["tag1"]}
```

UI 审查员 type: `ui-consistency`。QA type: `data-consistency` | `input-validation` | `contract-mismatch` | `ui-consistency` | `feature-missing` | `journey-broken` | `code-quality` | `security` | `performance` | `resource-leak`。无问题时跳过，`/learn` 5b 会从审查报告中补充提取。

PM/架构师/开发者**不写此文件**（其产出已在故事卡/ADR/代码中）。

### 5. 精准回退

QA Must Fix 按 `root_cause` 回退：`pm-gap`→PM(全流程重走) | `arch-gap`→架构师→开发→UI→QA | `dev-gap`/`ui-gap`→开发→UI→QA。交接验收回退同理。

### 6. Git 提交

每角色完成后：`git add -A && git commit -m "phase-{N}/{role}: {名称} - {摘要≤50字}"`。回退修复用 `phase-{N}/fix:`。无变更跳过。

### 7. 批量模式

相关 Phase(如 2-4)：批量 PM+架构 → 逐个 开发+UI → 批量 QA。

### 8. 门禁失败处理

业务失败(构建/测试)→❌ 阻断回退开发者。脚本异常(路径/依赖)→⚠️ 跳过继续。扫描警告→记录不阻断。

### 9. 脚本降级（⚠️ 全局）

所有 `// turbo` + `pwsh` 块为可选加速器。脚本不存在/失败 → Cascade 原生执行等效操作。`centralMode: standalone` 时中央路径降级为本地 `forge/data/`。

### 10. 检查点机制（⚠️ 防中断）

每个角色 workflow 中标注 `💾` 的步骤为**检查点**。完成检查点步骤后立即更新 `state.json`：

```json
{ "currentStep": "dev:backend:7", "stepSummary": "后端构建验证通过，开始前端" }
```

**格式：** `{role缩写}:{section}:{stepN}`。role 缩写：`pm`/`arch`/`dev`/`ui`/`qa`。

**恢复时：** 读取 `currentStep` 解析到具体步骤，跳过该步骤之前的所有步骤，从下一步继续。已产出的文件直接读取，不重新生成。

**上下文优化：** 恢复时仅加载：state.json + 当前角色 workflow + 当前角色已产出文件。不加载其他角色 workflow 和历史对话。
