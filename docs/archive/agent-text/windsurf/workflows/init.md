---
description: 项目初始化 — Cascade 原生引导，零脚本依赖
version: 4.0.0
---

# 项目初始化工作流

> **SSoT: `forge/init.ps1`** — 本文档精确映射脚本逻辑，Cascade 原生执行时必须产生相同输出。
> 脚本版本有变更时，同步更新本文档。

**Cascade 原生执行，零脚本依赖。** 初始化后项目自包含，`/go` 立即可用。

| 命令 | 说明 |
|------|------|
| `/init` | 交互式（询问模板） |
| `/init fullstack` | Next.js + ASP.NET Core（默认） |
| `/init api-only` | 纯 API |
| `/init spa` | 纯前端 SPA |

## 参数

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `ProjectRoot` | 当前 workspace | 目标项目根目录 |
| `Force` | false | 强制覆盖已有文件（跳过 MD5 比对） |
| `Template` | `fullstack` | `fullstack` / `api-only` / `spa` |

## 变量约定

```
centralForge  = forge/                          （中央 forge 目录）
workflowSrc   = .windsurf/workflows/            （中央 workflow 来源）
workflowDst   = {ProjectRoot}/.windsurf/workflows/
centralDataDir= forge/data/
projectForge  = {ProjectRoot}/forge/
projectDataDir= {ProjectRoot}/forge/data/
scriptsSrc    = forge/scripts/
scriptsDst    = {ProjectRoot}/forge/scripts/
isLocal       = (ProjectRoot == centralForge 的父目录)
```

## 来源确定（按优先级）

**A. 中央仓库** — 同 workspace 存在 `.windsurf/workflows/`，直接读取
**B. pack.json** — 单文件含 workflows/templates/data
**C. GitHub** — `git clone --depth 1 <url>`
**D. Memory 兜底** — 从记忆创建最小可用版本

确定来源后，下方步骤中的"中央"即指该来源。

## 执行步骤（8 步，与脚本 1:1 对应）

### 步骤 1/8 — 复制 workflow + .windsurfrules

1. 确保 `{workflowDst}` 目录存在
2. 遍历 `{workflowSrc}/*.md`，逐文件复制到 `{workflowDst}`
   - 非 Force 模式：对比 MD5，相同则跳过
   - Force 模式：直接覆盖
3. 复制 `.windsurfrules`（同样 MD5 去重）

### 步骤 2/8 — 生成 config.json

路径：`{projectDataDir}/config.json`（自动创建父目录）

```json
{
  "centralforge":    "<centralForge 绝对路径>",
  "centralData":     "<centralDataDir 绝对路径>",
  "centralReports":  "<centralForge 父目录>/docs/reports",
  "projectRoot":     "<ProjectRoot 绝对路径>",
  "isLocal":         true/false,
  "createdAt":       "<ISO 8601 时间戳>"
}
```

### 步骤 3/8 — 创建项目本地数据

1. **state.json**（仅在不存在时创建）：
```json
{
  "project": "",
  "phases": [],
  "currentPhase": 0,
  "currentRole": "",
  "currentStep": "",
  "completedPhases": [],
  "lastUpdated": "",
  "workflowMode": "standard",
  "advancedStage": "",
  "advancedRound": 0,
  "stageProgress": { "pmRounds": 0, "flowRounds": 0, "e2eRounds": 0 },
  "template": "<Template>"
}
```

2. **reviews.local.jsonl**（仅在不存在时创建空文件）

3. **manifest.json**（仅非本地模式 `isLocal=false`）：
   从中央 `forge/manifest.json` 复制到 `{projectForge}/manifest.json`，MD5 去重。

### 步骤 4/8 — 检查中央数据文件

信息性检查（不复制），确认以下文件是否存在并报告条目数：
- `{centralDataDir}/patterns.json`
- `{centralDataDir}/checklists.json`
- `{centralDataDir}/reviews.jsonl`（不存在则创建空文件）

### 步骤 5/8 — 复制门禁脚本

**仅非本地模式**（`isLocal=false`）：
- 确保 `{scriptsDst}` 目录存在
- 遍历 `{scriptsSrc}/*.ps1`，逐文件复制，MD5 去重
- 本地模式跳过

### 步骤 5b — 复制中央数据到项目

1. **patterns.json**：从 `{centralDataDir}` 复制到 `{projectDataDir}`，MD5 去重。
   无来源时兜底创建：`[]`
2. **checklists.json**：同上。
   无来源时兜底创建：`{"backend":[],"frontend":[]}`

### 步骤 6/8 — 创建目录结构

固定目录（所有模板）：
- `docs/reports`（中央父目录下）
- `docs/stories`
- `docs/adr`
- `docs/reviews`

模板追加目录：
- **fullstack / spa**：`docs/prototypes` + `tests/e2e`
- **api-only**：无额外目录

### 步骤 7/8 — Git 初始化

**.gitignore 来源**（优先级）：
1. `forge/templates/.gitignore`
2. 中央根目录 `.gitignore`

**已有 Git 仓库**：
- 更新 .gitignore（MD5 去重）
- `git add -A && git commit -m "chore: sync workflows/scripts from forge central"`（无变更则跳过）

**新项目**：
- 复制 .gitignore
- `git init && git add -A && git commit -m "chore: init project via forge"`

### 步骤 8/8 — 注册项目到中央

**仅非本地模式**（`isLocal=false`）：
- 读取 `{centralDataDir}/projects.json`（不存在则创建空数组）
- 已注册（按路径匹配）→ 更新 `lastInit` 时间戳
- 未注册 → 追加 `{ path, name, lastInit }`
- 本地模式跳过

## 输出摘要

列出 `{workflowDst}` 下所有已安装的 workflow（`/*.md`），格式：`/名称`。

```
✅ 初始化完成！（分层架构）
数据分层:
  中央: patterns / reviews / lessons
  本地: state.json / reviews.local.jsonl
开始使用:
  /go    — 启动项目流程
  /learn — 项目回顾（自动汇总到中央）
```

## 远程启动

最简单：告诉 Cascade "初始化项目"（Memory 引导）| 单文件：复制 pack.json 后 `/init` | GitHub：clone 后 `/init`

**生成 pack.json：** `pwsh forge/scripts/gen-pack.ps1` 或让 Cascade 读取源文件打包。
