---
description: 项目初始化 — Cascade 原生引导，零脚本依赖
version: 3.0.0
---

# 项目初始化工作流

**Cascade 原生执行，零脚本依赖。** 初始化后项目自包含，`/go` 立即可用。

| 命令 | 说明 |
|------|------|
| `/init` | 交互式（询问模板） |
| `/init fullstack` | Next.js + ASP.NET Core |
| `/init api-only` | 纯 API |
| `/init spa` | 纯前端 SPA |

## 执行步骤

### 1. 确认项目信息

询问：项目根目录（默认当前 workspace）+ 模板（`fullstack` 默认 / `api-only` / `spa`）

### 2. 确定来源（按优先级）

**A. 中央仓库** — 同 workspace 有 `.windsurf/workflows/`，直接读取 workflows + patterns + .windsurfrules
**B. pack.json** — 单文件含 workflows/templates/data
**C. GitHub** — `git clone --depth 1 <url>`
**D. Memory 兜底** — 从记忆创建最小可用版本

### 3-4. 创建目录 + 写入 10 个 workflow

创建：`.windsurf/workflows/`(10个md) + `.windsurfrules` + `.gitignore` + `forge/data/`(config.json + state.json + patterns.json + checklists.json + reviews.local.jsonl) + `docs/`(stories/design/reviews) + `docs/prototypes/`(fullstack/spa) + `tests/e2e/`(fullstack/spa)

### 5. .windsurfrules

有 `gen-rules.ps1` → 执行生成；否则从来源复制。

### 6. config.json

中央仓库来源→`centralMode:"local"` + 绝对路径；其他→`standalone` + 空路径。字段：centralforge/centralMode/projectRoot/isLocal/template/createdAt/lastSync

### 7. state.json

空初始化：project/phases/currentPhase(0)/currentRole/currentStep/completedPhases/lastUpdated/workflowMode("standard")/advancedStage/advancedRound(0)/stageProgress/template

### 8. 复制中央数据

patterns.json + checklists.json → 本地副本。无来源时创建空版本(`[]` / `{"backend":[],"frontend":[]}`)

### 9-10. 空文件 + .gitignore

reviews.local.jsonl(空) + .gitignore(从来源或内置默认：node_modules/.next/bin/obj/*.db/.env*/coverage/forge/.backup/ 等)

### 11. Git 初始化

`git init && git add -A && git commit -m "chore: init project via forge /init"`

### 12. 输出摘要

`✅ 初始化完成 | 模板: {template} | 模式: {mode} | Workflow: 10个 | Bug模式: {N}条 | /go /go快速 /go高级 /learn 立即可用`

## 远程启动

最简单：告诉 Cascade "初始化项目"（Memory 引导）| 单文件：复制 pack.json 后 `/init` | GitHub：clone 后 `/init`

**生成 pack.json：** `pwsh forge/scripts/gen-pack.ps1` 或让 Cascade 读取源文件打包。
