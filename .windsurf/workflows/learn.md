---
description: 项目回顾 — 全量知识提取 + 中央知识库双向同步（手动触发）
version: 2.0.0
---

# 项目回顾工作流

**⚠️ 手动触发，不参与自动流转。** 扫描项目全部文件，提取知识，融合中央知识库，同步回本地。

| 命令 | 说明 |
|------|------|
| `/learn` | 全量扫描 |
| `/learn 增量` | 仅扫描 Git diff 变更文件 |

**前置：** 读取 `config.json`(中央路径) + `state.json`(项目/Phase)。增量模式用 `git diff --name-only` 限定范围。

---

## Part A: 扫描与知识提取

### 1. 采集数据

扫描：`forge/data/`(reviews.local.jsonl + state.json) + `docs/`(stories/design/reviews) + `.windsurf/workflows/`(对比中央) + 源代码(目录结构/代码模式/TODO) + 配置依赖(package.json/csproj/env/Docker)

### 2. 知识分类

- **Bug 与质量** — 统计(总数/类型/严重度/角色/Phase)、高频标签、回退次数、需求覆盖度
- **架构与技术** — ADR 验证、技术栈优劣、可复用模式
- **流程与 Workflow** — 步骤顺畅/阻塞、本地 workflow 修改、门禁有效性

### 3. 改进建议

输出：Bug 模式改进(新增/优化 regex) + Workflow 改进(步骤/描述/顺序) + 门禁脚本改进 + 流程改进

### 4. 生成回顾报告

`docs/reviews/retro-{project}.md` — 概况+统计+知识+改进建议

**✅ 检查点：** 报告已生成 + 改进建议已列出

---

## Part B: 融合中央知识库

### 5. 融合审查日志

// turbo
```powershell
pwsh forge/scripts/sync.ps1
```

### 6. 跨项目分析

读中央 `reviews.jsonl`：项目 Bug 对比、高频标签对(潜在新模式)、趋势分析

### 7. 更新 patterns.json

新增(≥3次出现→`needs_review:true`) + 优化(regex/fix/severity) + 去重(同 id 保留更完整)

### 8. 更新 checklists.json

新增(高频 Bug→backend/frontend) + 优化(描述/verify) + 清理(≥3项目未触发→dormant) + 去重

### 9. 更新 lessons（⚠️ 须在步骤 10 前完成）

**9a.** 更新 `lessons.jsonl`：新增教训 + 优化条目 + 刷新 occurrences + 去重(同 category+title)
**9b.** 从 `.jsonl` 重生成 `lessons.md`（按角色分节）。⚠️ 不直接编辑 `.md`

### 10. 融合中央 Workflow

**10a.** 逐个对比本地 vs 中央 workflow，分析本地修改原因
**10b.** 基于改进建议更新中央：补充步骤 + 优化描述 + 优化门禁命令。⚠️ 不改核心结构
**10c.** 改进门禁脚本（如需）

### 11. 中央回顾报告

`docs/reports/retro-{project}.md` — 跨项目对比 + patterns/workflows/scripts 变更清单

**✅ 检查点：** reviews/patterns/checklists/lessons/workflows 全部更新 + 报告已生成

---

## Part C: 同步回本地

### 12-14. 重生成 + 同步 + 验证

// turbo
```powershell
pwsh forge/scripts/gen-rules.ps1
pwsh forge/scripts/sync.ps1 -SyncBack
pwsh forge/scripts/sync.ps1 -Verify
```

**✅ 检查点：** .windsurfrules 已重生成 + 本地与中央一致 + Verify 通过

---

## Part D: 知识库维护

### 15. reviews 压缩

同 file+title ≥2次→合并(保留最新+occurrences)。low 且>6月→归档。high 不归档。

### 16. patterns 生命周期

`hitCount=0` 且≥3项目→dormant → ≥6项目→deprecated → 归档。`hitCount>0`→active。

### 17. lessons 清理

被 patterns 覆盖→`covered_by`。`occurrences=1` 且≥6项目未触发→dormant。⚠️ 不重生成 md（9b 已完成）。

### 18. 归档文件

确保 `reviews.archive.jsonl` + `patterns.archive.json` 存在。

---

## Part E: 收尾

### 19. 变更摘要

输出：扫描文件数+知识点数 + reviews/patterns/lessons/workflows/scripts 变更统计 + 同步文件数

### 20. 提醒人工确认

patterns.json `needs_review` 条目 + 修改的 workflows + lessons.md 更新 + 修改的 scripts + .windsurfrules


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

## 触发方式

| 命令 | 模式 | 说明 |
|------|------|------|
| `/learn` | 全量 | 扫描项目所有文件，完整知识提取 |
| `/learn 项目名` | 全量 | 指定项目名的全量回顾 |
| `/learn 增量` | 增量 | 仅扫描自上次 learn 以来变更的文件（基于 Git diff） |














## 前置：读取配置

读取 `forge/data/config.json` 获取中央路径（`centralforge`），读取 `forge/data/state.json` 获取项目名和 Phase 信息。

**增量模式额外步骤：** 如果是增量模式，执行 `git diff --name-only HEAD~{N}` 获取自上次 learn 以来变更的文件列表（N 根据 `state.json` 中的 `lastLearnCommit` 确定）。后续 Part A 仅扫描变更文件，Part B/C/D 流程不变。

---














## Part A: 本项目全量扫描与知识提取

**目标：** 扫描项目中所有有价值的文件，提取可复用的知识和改进点。














### 1. 采集本项目全部数据

扫描以下所有文件，构建项目全貌：

**forge 数据：**

- `forge/data/reviews.local.jsonl` — Bug 记录、问题发现
- `forge/data/state.json` — Phase 进度、回退历史

**项目文档：**

- `docs/stories/*.md` — PM 用户故事、需求定义、验收标准
- `docs/design/*.md` — 架构决策记录、技术选型理由
- `docs/reviews/*.md` — QA/UI 审查报告

**本地 Workflow 实际执行情况：**

- `.windsurf/workflows/*.md` — 本项目实际使用的 workflow 版本
- 对比中央 `{centralforge}/workflows/*.md`，找出本地是否有临时修改或改进

**源代码（提取模式，不逐行审查）：**

- 扫描项目源代码目录结构，识别技术栈和架构模式
- 提取常见的代码模式（如错误处理、API 调用、状态管理）
- 识别重复出现的代码问题（如 TODO/FIXME/HACK 注释）

**配置与依赖：**

- `package.json` / `*.csproj` / `requirements.txt` 等 — 依赖版本、脚本命令
- `.env.example` / `appsettings.json` 等 — 配置模式
- `Dockerfile` / `docker-compose.yml` — 部署模式

**门禁脚本执行记录（如有）：**

- `forge/scripts/` 下脚本的输出日志或结果














### 2. 知识提取与分类

从所有采集的数据中提取以下类别的知识：

**A. Bug 与质量知识：**

- Bug 统计（总数、按类型/严重度/角色/Phase 分布）
- Top 高频标签、回退次数及原因
- 需求覆盖度（stories 验收标准 vs reviews 验证结果）

**B. 架构与技术知识：**

- ADR 中的决策是否在实践中验证有效
- 技术栈选型的优劣（从实际开发中总结）
- 值得复用的架构模式或代码模式

**C. 流程与 Workflow 知识：**

- 哪些 workflow 步骤执行顺畅，哪些有阻塞
- 本地 workflow 是否有临时修改（说明中央版本需要改进）
- 各角色的实际耗时和返工情况
- 门禁脚本的有效性（是否拦截了真实问题，是否有误报）















### 3. 本项目关键发现与改进建议

综合所有知识，输出具体的改进建议：

- **Bug 模式改进** — 新增哪些模式、优化哪些 regex
- **Workflow 改进** — 每个 workflow 的具体修改建议（补充步骤、优化描述、调整顺序）
- **门禁脚本改进** — 脚本逻辑是否需要调整
- **流程改进** — 角色流转、批量模式等是否需要优化














### 4. 生成本项目回顾报告

产出文件：`docs/reviews/retro-{project}.md`

包含：项目概况、全量数据统计、知识提取结果、每个类别的具体改进建议。














### Part A 检查点

确认以下产出已完成后再进入 Part B：

- [ ] 本地回顾报告 `docs/reviews/retro-{project}.md` 已生成
- [ ] 改进建议已列出（Bug 模式/Workflow/脚本/流程）

---














## Part B: 融合更新中央知识库

**目标：** 将 Part A 提取的知识去重融合到中央，确保中央是最新最全的知识库。














### 7. 更新中央 Bug 模式库

读取中央 `{centralforge}/data/patterns.json`，结合 Part A 步骤 3 的建议：

- **新增模式** — 出现 ≥3 次的 `type + tags` 组合，追加条目（`needs_review: true`）
- **优化已有模式** — 更新不够精确的 regex/fix/severity
- **去重** — 按 `id` 去重，同 id 保留更完整的版本














### 8. 更新中央检查清单

读取中央 `{centralforge}/data/checklists.json`：

- **新增检查项** — 基于本项目高频 Bug 追加到 `backend[]` 或 `frontend[]`
- **优化已有检查项** — 描述不清或 `verify` 类型需调整的，直接优化
- **清理无效检查项** — 在 ≥3 个项目中从未触发 → `"status": "dormant"`
- **去重** — 按 `id` 去重，语义相同的合并为一条














### 9. 更新中央历史教训（⚠️ 必须在步骤 10 之前完成）

**此步骤必须先于步骤 10（Workflow 更新），因为 Workflow 中引用了 lessons.md 的内容，后续步骤依赖本步骤的产出。**

**9a. 更新 `lessons.jsonl`（结构化数据源）：**

读取中央 `{centralforge}/data/lessons.jsonl` 和 `{centralforge}/data/reviews.jsonl`：

- **新增教训** — 本项目发现的新高频问题，追加 JSON 行到 `.jsonl`
- **优化已有条目** — 描述不清或修复建议不具体的，直接更新对应 JSON 行
- **更新统计** — 刷新 `occurrences`、补充 `source` 中的项目名
- **去重** — 同 `category` + 语义相同的 `title` 合并为一条

**9b. 从 `.jsonl` 重生成 `lessons.md`（可读版本）：**

基于更新后的 `lessons.jsonl`，按角色分节重新生成 `{centralforge}/workflows/lessons.md`。

**⚠️ 不要直接编辑 `lessons.md`。** 所有变更必须先写入 `.jsonl`，再重生成 `.md`，确保两者始终一致。














### 10. 融合改进中央 Workflow 模板

这是核心步骤。逐个对比本地 workflow 与中央 workflow，融合改进：

**10a. 对比分析：**

逐个读取中央 `{centralforge}/workflows/` 下的 `.md` 文件，与本地 `.windsurf/workflows/` 对应文件对比：

- 本地有修改的部分 → 分析修改原因，判断是否应合并到中央
- 本地执行中发现的问题 → 对应到中央 workflow 的具体步骤

**10b. 融合改进：**

基于 Part A 步骤 3 的 workflow 改进建议，更新中央 workflow：

- **补充遗漏步骤** — 本项目实践中发现缺少的关键步骤
- **优化步骤描述** — 不够清晰或执行效果不好的步骤
- **优化门禁命令** — 如果脚本参数或路径有变化
- **⚠️ 不改变 workflow 的核心结构和流转逻辑**，只优化细节和内容

**10c. 改进门禁脚本（如需）：**

如果 Part A 发现门禁脚本有问题（误报、漏报、路径错误等），直接修改中央 `{centralforge}/scripts/*.ps1`。














### 11. 生成中央回顾报告

产出文件：`docs/reports/retro-{project}.md`

包含：跨项目对比、本次更新的完整变更清单：

- bug-patterns 变更（新增/修改/删除）
- workflows 变更（每个文件的具体修改点）
- scripts 变更（如有）














### Part B 检查点

确认以下中央更新已完成后再进入 Part C：

- [ ] reviews.jsonl 已融合
- [ ] patterns.json 已更新（新增/优化/hitCount）
- [ ] checklists.json 已更新（如需）
- [ ] lessons.jsonl + lessons.md 已更新
- [ ] workflows 已融合改进
- [ ] 中央回顾报告已生成

---














## Part C: 同步中央最新数据到本地

**目标：** 中央更新完成后，将最新数据同步回当前项目，确保本地始终是最新的。














### 12. 分析 global-rules 并重生成 `.windsurfrules`

在同步前，先读取中央 `{centralforge}/workflows/global-rules.md`，确认强制规则和默认技术栈无遗漏，然后基于最新内容重生成中央 `.windsurfrules`：

// turbo
```powershell
pwsh forge/scripts/gen-rules.ps1
```














### 13. 同步中央最新文件到本地

将中央更新后的 workflows、scripts 与 `.windsurfrules` 同步回本项目。workflow 同步时需先分析差异并执行合并，若同名章节冲突则以中央为准：

// turbo
```powershell
pwsh forge/scripts/sync.ps1 -SyncBack
```














### 14. 验证同步结果

确认本地 workflows、scripts 与 `.windsurfrules` 和中央完全一致：

// turbo
```powershell
pwsh forge/scripts/sync.ps1 -Verify
```














### Part C 检查点

- [ ] .windsurfrules 已重生成
- [ ] 本地 workflows/scripts 与中央一致
- [ ] sync -Verify 通过

---














### 16. patterns 生命周期管理

扫描中央 `patterns.json`，根据 `hitCount` 和项目数更新 `lifecycle` 字段：

| 条件 | 动作 |
|------|------|
| `hitCount = 0` 且经过 ≥3 个项目 | `lifecycle` → `"dormant"` |
| `lifecycle = "dormant"` 且经过 ≥6 个项目 | `lifecycle` → `"deprecated"` |
| `lifecycle = "deprecated"` | 移入 `patterns.archive.json` |
| `hitCount > 0` | 保持 `lifecycle: "active"` |

- 缺失 `lifecycle` 字段的条目视为 `"active"`，首次维护时自动补全
- "经过 N 个项目"= `projects.json` 中项目数 - pattern 创建时的项目数（通过 `source` 字段中的项目名推算）

输出：`🔄 模式库: N 条 dormant，M 条 deprecated，K 条归档`














### 17. lessons 跨项目合并

扫描中央 `lessons.jsonl`，执行跨项目维护（步骤 9 已完成本项目的新增/更新，此步骤处理跨项目累积的清理）：

- **覆盖标记**：已被 `patterns.json` 中某条模式覆盖的 `pitfall` → 添加 `"covered_by": "<pattern-id>"`
- **过期清理**：`occurrences = 1` 且超过 6 个项目未再触发 → 标记 `"status": "dormant"`

**⚠️ 不重生成 `lessons.md`。** 步骤 9b 已完成重生成，此步骤仅操作 `.jsonl` 元数据字段，不影响 `.md` 内容。如确实修改了教训正文，则重新执行 9b。














### 18. 创建/更新归档文件

确保以下归档文件存在（不存在则创建空文件）：
- `forge/data/reviews.archive.jsonl`
- `forge/data/patterns.archive.json`

归档文件为只读参考，不参与日常扫描和匹配。














### Part D 检查点

- [ ] reviews 压缩完成（重复合并 + 过期归档）
- [ ] patterns 生命周期已更新
- [ ] lessons 跨项目合并已完成
- [ ] 归档文件已创建/更新

---














### 19. 输出变更摘要

```text
📋 本次 /learn 变更摘要：
  知识提取:
    - 扫描文件: N 个
    - 提取知识点: M 条
  中央更新:
    - reviews: +A 条新记录，更新 B 条
    - patterns: +C 条新模式，优化 D 条
    - lessons: 更新了 [列出修改的角色章节]
    - workflows: 更新了 [列出文件名及修改点]
    - scripts: 更新了 [列出文件名及修改点]
  本地同步:
    - 已同步 H 个文件到本地
```

