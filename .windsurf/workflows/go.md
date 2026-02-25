---
description: 总调度 — 串联所有角色完成开发流程
version: 2.1.0
---

# 总调度工作流

协调 PM→架构师→开发者→UI 审查→QA 五角色自动流转。Agent 直接读写 `forge/data/state.json`，不依赖脚本。

**数据架构：** 本地 `forge/data/`（state.json + reviews.local.jsonl）+ 中央 `config.json.centralforge` 路径（patterns.json + reviews.jsonl）

## 流程模式

| 模式 | 触发 | 说明 |
|------|------|------|
| 标准 | `/go` | PM→架构→开发→UI→QA 单轮 |
| 快速 | `/go 快速` | 3轮PM审查 → 2轮流程 → 3轮E2E，~8轮，连续2轮无新发现提前终止 |
| 高级 | `/go 高级` | 构建(3+1+3)→稳定(2+1+2)→打磨(1+1+1)，~15轮漏斗收敛 |

**高级流程：** 构建阶段 3轮PM深度审查+完整流程+3轮E2E → 稳定阶段 2轮PM回顾+精修(跳架构)+2轮E2E → 打磨阶段 1轮PM终审+精修+1轮E2E。连续2轮无新发现可跳阶段。

## 执行步骤

### 1. 读取状态

读取 `config.json` + `state.json`。缺少字段自动补全：`workflowMode`→`standard`、`advancedStage`→`""`、`advancedRound`→`0`、`stageProgress`→`{pmRounds:0,flowRounds:0,e2eRounds:0}`、`currentStep`→`""`、`stepSummary`→`""`。

`project` 为空时询问项目名称和 Phase 列表，初始化 `currentRole`→`pm`，`currentPhase`→`0`。

**流程模式 state 字段映射：** 标准→`workflowMode:"standard"`；快速→`workflowMode:"quick"`，用 `advancedRound` 追踪当前轮次，`stageProgress:{pmRounds,flowRounds,e2eRounds}` 记录各阶段进度；高级→`workflowMode:"advanced"`，`advancedStage` 依次为 `build`→`stabilize`→`polish`，阶段切换时重置 `stageProgress`。

### 2. 显示状态 + 执行当前角色

输出：`📋 项目: {project} | Phase {N}/{total} | 角色: {role} | 模式: {mode}`。

**恢复模式：** `currentStep` 非空时为中断恢复，输出 `✅ 恢复: {currentStep} — {stepSummary}`，**跳过已完成步骤**，从 `currentStep` 继续执行。仅读取当前角色已产出的文件作为上下文（不重新生成）。

**前置读取：** `lessons.md` 当前角色章节 + `checklists.json` shared 段当前角色适用项（按 `roles` 过滤）

**复杂度感知：** PM 标注 `simple`→仅 `[core]`、`standard`→`[core]+[standard]`（默认）、`complex`→全部含 `[deep]`

读取 `currentRole` 直接执行对应 workflow：`pm`→`/pm-story` | `architect`→`/arch-spike` | `developer`→`/dev-implement` | `ui-reviewer`→`/ui-review` | `qa`→`/qa-review`

### 3. 角色流转

`pm → architect → developer → ui-reviewer → qa → (下一 Phase pm)`。PM 多轮审查仅用户要求时启动。

### 4. 硬门禁（⚠️ 一次成型核心）

每角色流转前必须通过：PM(验收标准+负面场景+边界) | 架构师(矩阵覆盖所有字段和负面场景) | 开发者(自测全过+gate无❌) | UI(报告+记录) | QA(验收+契约验证)。未通过 → `⚠️ 终检未通过: {项}`，留在当前角色修复。

### 4a. 自动推进

硬门禁通过后自动：更新 `state.json`（清空 `currentStep`+`stepSummary`，更新 `lastUpdated` 为当前 ISO8601 时间戳）→ 增量知识保存 → Git 提交。QA 完成时 Phase 加入 `completedPhases`，`currentPhase`+1。全部完成 → 提示 `/learn`。

### 4b. 增量知识保存

有重要产出时追加到 `reviews.local.jsonl`：pm(`requirement-change`) | architect(`adr`) | developer(`decision`) | ui/qa(`bug`)。无重要产出则跳过。

格式：`{"timestamp":"ISO8601","project":"...","phase":N,"role":"...","type":"...","severity":"info","title":"...","content":"...","tags":[...]}`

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


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

## 触发方式

用户输入 `/go` 时执行。














### 快速高级流程详细说明

一轮强化迭代，适合中小型项目或时间有限的场景：

```text
3 轮 PM 审查 → 2 轮标准流程 → 3 轮 E2E 测试
```

- **3 轮 PM 审查**：从用户旅程、边界条件、安全等核心维度审视方案
- **2 轮标准流程**：第 1 轮完整流程（PM → 架构 → 开发 → UI审查 → QA），第 2 轮精修（开发 → UI审查 → QA）
- **3 轮 E2E 测试**：Playwright 自动化测试，发现 Bug 自动修复重测

**提前终止：** 每阶段连续 2 轮无新发现可提前进入下一阶段。

**预期 Bug 覆盖率 ~95%，总计 ~8 轮。**














### 高级流程详细说明

渐进式三阶段，轮次递减，像漏斗一样逐步收敛问题：

```text
构建阶段: 3 轮 PM 审查 → 标准流程 → 3 轮 E2E    ← 从 0 到 1，建立完整产品
稳定阶段: 2 轮 PM 回顾 → 精修流程 → 2 轮 E2E    ← 从 1 到 0.9，消灭主要问题
打磨阶段: 1 轮 PM 终审 → 精修流程 → 1 轮 E2E    ← 从 0.9 到 0.98，最终验收
```

**构建阶段（3+1+3）**

- 3 轮 PM 深度审查：需求还只是文档，改动成本最低，投入最多轮次打磨（用户旅程、边界条件、安全、性能、API 严谨性等）
- 1 轮完整标准流程：PM → 架构师 → 开发 → UI审查 → QA，第一次把代码跑起来
- 3 轮 E2E 测试：Playwright 模拟真实用户操作，每轮补充新场景，发现 Bug 自动修复重测

**稳定阶段（2+1+2）**

- 2 轮 PM 回顾：只看构建阶段暴露的问题、用户旅程断裂点、遗漏功能（不再全维度审查）
- 1 轮精修流程：架构已定，跳过架构师，直接 开发 → UI审查 → QA
- 2 轮 E2E 测试：补充新边界场景，消灭残留 Bug

**打磨阶段（1+1+1）**

- 1 轮 PM 终审：最终验收，确认所有功能和体验达标
- 1 轮精修流程：最后一轮修复
- 1 轮 E2E 测试：全量回归，确保零 Bug 交付

**提前终止规则：** 每个阶段内，如果 PM 审查或 E2E 测试连续 2 轮无新发现，跳到下一阶段。如果稳定阶段已无新发现，可跳过打磨阶段直接完成。

**总计：** 最多 ~15 轮有效迭代，预期 Bug 覆盖率 ~98%。














### 2. 显示状态并自动执行当前角色

先输出状态摘要，让用户知道当前进度：

```text
📋 项目: {project} | Phase {currentPhase}/{totalPhases} | 角色: {currentRole} | 模式: {workflowMode}
   已完成: {completedPhases 列表或“无”}
   上次更新: {lastUpdated 或“新项目”}
```

如果 `currentRole` 不为空且 `lastUpdated` 已有值（说明是恢复上次进度），追加提示：`✅ 继续上次进度，当前步骤: {currentStep}`

**统一前置读取（执行角色 workflow 前）：**
- `.windsurf/workflows/lessons.md` 中**当前角色对应章节**（不读全文）
- `forge/data/config.json`（中央路径，已在步骤 1 读取）
- `forge/data/checklists.json` 中 `shared` 段**当前角色适用项**（按 `roles` 字段过滤）

**复杂度感知执行：** PM 在用户故事中标注的 `复杂度` 标签（`simple`/`standard`/`complex`）影响后续角色的执行深度：
- `simple` → 仅执行 `[core]` 标注的步骤
- `standard` → 执行 `[core]` + `[standard]` 标注的步骤（默认）
- `complex` → 执行全部步骤（`[core]` + `[standard]` + `[deep]`）

然后读取 `currentRole`，**直接执行对应的 workflow 步骤**（不需要用户手动输入下一个命令）：

| currentRole | 执行 |
|-------------|------|
| `pm` | 执行 `/pm-story` 的全部步骤（如涉及可视化界面，产出 HTML 原型图） |
| `architect` | 执行 `/arch-spike` 的全部步骤 |
| `developer` | 执行 `/dev-implement` 的全部步骤 |
| `ui-reviewer` | 执行 `/ui-review` 的全部步骤 |
| `qa` | 执行 `/qa-review` 的全部步骤（用户要求时含 E2E 集成测试） |














### 3. 角色流转顺序

每个 Phase 内的角色流转：

```text
pm → architect → developer → ui-reviewer → qa → (下一 Phase 的 pm)
```

**PM 多轮审查（可选）**：仅当用户明确要求时启动。用户可指定轮次（如「审查 5 轮」），未指定时默认 10 轮。详见 `/pm-story` workflow。














### 4. 交付前终检（⚠️ 一次成型核心机制）

每个角色流转前，必须通过该角色的**硬门禁**，未通过则禁止流转：

| 角色 | 硬门禁条件 | 未通过处理 |
|------|-----------|-----------|
| PM | 每个 Story 有验收标准 + 负面场景 + 边界条件 | 补充后再流转 |
| 架构师 | 契约完整性矩阵覆盖所有 PM 字段和负面场景 | 补充矩阵行 |
| 开发者 | 自测清单 10 项全部通过 + gate.ps1 -ScanOnly 无 ❌ | 修复后再流转 |
| UI 审查 | 审查报告已生成 + 问题已记录 | 补充报告 |
| QA | 验收标准逐条验证 + 契约验证通过 | 记录 Must Fix |

**执行方式：** Agent 在每个角色 workflow 的「▶ 自动流转」步骤前，自动检查硬门禁条件。条件不满足时输出 `⚠️ 交付前终检未通过: {未通过项}`，留在当前角色继续修复。














### 4a. 自动推进规则

每个角色 workflow 完成且**硬门禁通过**后，Agent **自动**：
1. 更新 `state.json` 的 `currentRole` 为下一个角色
2. 更新 `currentStep` 描述
3. 更新 `lastUpdated` 为当前时间
4. **增量知识保存**（见步骤 4b）
5. **自动 Git 提交**（见步骤 6）
6. 如果当前角色是 `qa` 且完成：
   - 将当前 Phase 加入 `completedPhases`
   - `currentPhase` +1
   - `currentRole` 重置为 `pm`
7. 如果所有 Phase 已完成，输出项目完成提示，建议用户手动运行 `/learn`














### 6. 自动 Git 提交

每个角色 workflow 完成后，Agent 自动执行：

```text
git add -A
git commit -m "phase-{N}/{role}: {phase名称} - {工作摘要}"
```

**commit message 规范：**

| 角色 | 格式示例 |
|------|----------|
| pm | `phase-1/pm: 认证模块 - 用户故事 + API 契约草案` |
| architect | `phase-1/arch: 认证模块 - ADR + DTO 定义` |
| developer | `phase-1/dev: 认证模块 - 后端 API + 前端页面 + 120 测试通过` |
| ui-reviewer | `phase-1/ui: 认证模块 - 暗色模式/响应式/格式一致性通过` |
| qa | `phase-1/qa: 认证模块 - API 测试 + 代码审查 + 旅程验证通过` |

**注意事项：**
- 工作摘要由 Agent 根据当前角色实际完成的内容自动生成，不超过 50 字
- 如果 QA 回退后开发者修复，commit message 为 `phase-{N}/fix: {修复内容摘要}`
- 如果 `git add` 后没有变更（nothing to commit），跳过提交
- 批量模式下，每个角色的每个 Phase 单独提交














### 8. 门禁失败处理规则

`gate.ps1` 或其他扫描脚本执行时可能遇到两类失败：

| 失败类型 | 示例 | 处理方式 |
|----------|------|----------|
| **业务失败** | 构建失败、测试失败 | ❌ 阻断流程，回退到开发者修复 |
| **脚本异常** | 脚本本身报错、路径不存在、依赖未安装 | ⚠️ 记录警告，继续流程 |

- 构建/测试失败 → `currentRole` 设为 `developer`，`currentStep` 设为 `门禁失败修复: {失败项}`
- 扫描脚本异常（如 `scan-ui.ps1` 因无前端目录报错）→ 输出 `⚠️ {脚本名} 执行异常，已跳过`，继续后续步骤
- 扫描警告（如 Bug 模式匹配到 3 处）→ 记录到审查报告，不阻断流程














### 9. 脚本降级规则（⚠️ 全局适用）

**本规则适用于所有 workflow 中的 `// turbo` + `pwsh` 代码块。**

所有 PowerShell 脚本都是**可选加速器**。脚本不存在或执行失败时，Cascade 根据对应角色 workflow 的步骤描述直接执行等效操作。

**执行逻辑：** 脚本文件存在且 pwsh 可用 → 运行脚本；否则 → Cascade 原生执行。

**中央数据降级：** 当 `centralMode` 为 `standalone` 时，所有中央数据路径降级为本地副本（`forge/data/` 和 `.windsurf/workflows/`）。


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。














### 4. 自动推进规则

每个角色 workflow 完成后，Agent **自动**：
1. 更新 `state.json` 的 `currentRole` 为下一个角色
2. 更新 `currentStep` 描述
3. 更新 `lastUpdated` 为当前时间
4. **增量知识保存**（见步骤 4a）
5. **自动 Git 提交**（见步骤 6）
6. 如果当前角色是 `qa` 且完成：
   - 将当前 Phase 加入 `completedPhases`
   - `currentPhase` +1
   - `currentRole` 重置为 `pm`
7. 如果所有 Phase 已完成，输出项目完成提示，建议用户手动运行 `/learn`
















### 4a. 增量知识保存

每个角色完成时，**如果有值得记录的关键产出**，自动追加一条记录到 `forge/data/reviews.local.jsonl`。不强制每个角色都记录，只记录重要决策和变更。

| 角色 | 记录类型 | 记录内容 | 何时跳过 |
|------|---------|---------|---------|
| pm | `type: "requirement-change"` | 需求变更、新增/删除故事 | 需求无变化 |
| architect | `type: "adr"` | 技术选型、架构决策及理由 | 无新决策 |
| developer | `type: "decision"` | 重要技术决策（如选库、重构） | 纯实现无决策 |
| ui-reviewer | `type: "bug"` | UI 一致性问题（已有行为） | 无问题 |
| qa | `type: "bug"` | 质量问题（已有行为） | 无问题 |

**记录格式（追加到 reviews.local.jsonl）：**

```jsonl
{"timestamp":"ISO8601","project":"<项目名>","phase":<N>,"role":"<角色>","type":"<类型>","severity":"info","title":"<简短标题>","content":"<详细内容>","tags":["<标签>"]}
```

- `type` 新增值：`decision`、`adr`、`requirement-change`、`lesson`（向后兼容，旧记录无 type 字段视为 `bug`）
- `severity` 新增值：`info`（用于非问题类记录，如决策和知识）
















### 5. 回退

如果 QA 发现 Must Fix 问题：
1. 将 `currentRole` 设为 `developer`
2. 更新 `currentStep` 为 "回退修复: {问题描述}"
3. 开发者修复后，流转回 `ui-reviewer` → `qa`

