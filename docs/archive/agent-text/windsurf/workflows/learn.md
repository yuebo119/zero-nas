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

写入**子项目本地** `docs/reviews/retro-{project}.md` — 概况+统计+知识+改进建议

此文件会在步骤 5 的 `sync.ps1` 中自动上传到中央 `docs/reports/{project}/`（skip-if-exists）。

**✅ 检查点：** 报告已生成 + 改进建议已列出

---

## Part B: 融合中央知识库

### 5. 融合审查日志

// turbo
```powershell
pwsh forge/scripts/sync.ps1
```

### 5b. 补充提取（从审查报告）

扫描子项目 `docs/reviews/phase-*.md`，提取未在 `reviews.local.jsonl` 中的发现：
1. **先追加到本地** `forge/data/reviews.local.jsonl`（保持本地数据完整）
2. **再追加到中央** `reviews.jsonl`（append-dedup，同 project+phase+title 去重）

此步骤确保即使 /go 流程漏写 reviews.local.jsonl，审查报告中的知识也不会丢失，且本地与中央保持一致。

### 6. 跨项目分析

读中央 `reviews.jsonl`：项目 Bug 对比、高频标签对(潜在新模式)、趋势分析

### 7. 更新中央 patterns.json

> **数据流：** 读各子项目本地 `forge/data/patterns.json` → 合并写入中央 `{config.centralData}/patterns.json`

**7a. 合并 hitCount：** 读中央 `{config.centralData}/../projects.json` 获取所有子项目路径，遍历各子项目的 `{path}/forge/data/patterns.json`。对每个 pattern id，计算**增量**（子项目 hitCount − 中央 hitCount），将所有子项目的增量累加到中央。公式：`central.hitCount += max(0, sub.hitCount - central.hitCount)`（逐项目取增量，避免重复计算）。`/go` 期间 gate.ps1 只写本地，此步骤将分散数据回写中央。

**7b. 内容更新：** 新增(≥3次出现→`needs_review:true`) + 优化(regex/fix/severity) + 去重(同 id 保留更完整)

**7c. QA 新增条目合并：** 子项目本地可能在 `/go` QA 反馈闭环中新增了 pattern 条目，此步骤将本地新增的条目（中央无对应 id）追加到中央。

### 8. 更新中央 checklists.json

> **数据流：** 读中央 `reviews.jsonl` + 本地分析结果 → 写入中央 `{config.centralData}/checklists.json`

新增(高频 Bug→backend/frontend) + 优化(描述/verify) + 清理(≥3项目未触发→dormant) + 去重

### 9. 更新 lessons（⚠️ 须在步骤 10 前完成）

**9a.** 更新 `lessons.jsonl`：新增教训 + 优化条目 + 刷新 occurrences + 去重(同 category+title)
**9b.** 从 `.jsonl` 重生成 `.windsurf/workflows/lessons.md`（按角色分节）。⚠️ 不直接编辑 `.md`，数据源唯一为 `.jsonl`

### 10. 更新中央 Workflow

**10a.** 基于 Part A 的改进建议，直接编辑中央 workflow（数据驱动，不参考本地文件差异）
**10b.** 补充步骤 + 优化描述 + 优化门禁命令。⚠️ 不改核心结构
**10c.** 改进门禁脚本（如需）

### 11. 中央回顾报告

读取 `config.json.centralReports` 路径，写入**中央** `{centralReports}/{project}/retro-{project}.md` — 跨项目对比 + patterns/workflows/scripts 变更清单

> 报告仅从子项目上传到中央，不从中央同步回子项目。已存在则跳过（skip-if-exists）。

**✅ 检查点：** reviews/patterns/checklists/lessons/workflows 全部更新 + 报告已生成

---

## Part C: 同步回本地

### 12-14. 重生成 + 强制同步 + 验证

步骤 7-9 已将本地数据合并到中央，`-Force` 绕过 `skipIfLocal` 保护，将中央最新版强制同步回本地（含其他项目贡献的新 patterns 等）。

// turbo
```powershell
pwsh forge/scripts/gen-rules.ps1
pwsh forge/scripts/sync.ps1 -SyncBack -Force
pwsh forge/scripts/sync.ps1 -Verify
```

**✅ 检查点：** .windsurfrules 已重生成 + 本地与中央一致 + Verify 通过

---

## Part D: 知识库维护

### 15. reviews 压缩 + 本地归档

**中央压缩：** 同 file+title ≥2次→合并(保留最新+occurrences)。low 且>6月→归档。high 不归档。

**本地归档：** 步骤 5 已将本地 `reviews.local.jsonl` 融合到中央，此时清空本地日志防止无限增长：将当前内容追加到 `forge/data/reviews.local.archive.jsonl`，然后清空 `reviews.local.jsonl`。

### 16. patterns 生命周期

`hitCount=0` 且≥3项目→dormant → ≥6项目→deprecated → 归档。`hitCount>0`→active。

### 17. lessons 清理

被 patterns 覆盖→`covered_by`。`occurrences=1` 且≥6项目未触发→dormant。⚠️ 不重生成 md（9b 已完成）。

### 18. 归档文件

确保 `reviews.archive.jsonl` + `patterns.archive.json` 存在。

---

## Part E: 收尾

### 19. 变更摘要

输出：扫描文件数+知识点数 + reviews/patterns/lessons/workflows/scripts 变更统计 + 同步文件数 + run-results 运行次数统计

### 20. 提醒人工确认

patterns.json `needs_review` 条目 + 修改的 workflows + lessons.md 更新 + 修改的 scripts + .windsurfrules
