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

**A. 中央仓库** — 同 workspace 有 `forge/workflows/`，直接读取 workflows + patterns + .windsurfrules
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


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

## 触发方式

| 命令 | 说明 |
|------|------|
| `/init` | 交互式初始化（询问模板和项目信息） |
| `/init fullstack` | 全栈项目（Next.js + ASP.NET Core） |
| `/init api-only` | 纯 API 项目 |
| `/init spa` | 纯前端 SPA 项目 |














## 核心原则

初始化后的项目**不依赖任何外部资源**即可运行完整 `/go` 流程：
- 所有 workflow 文件自包含
- patterns.json 有本地副本
- 脚本不存在时 Cascade 执行等效操作（见 `go.md` 第 9 节「脚本降级规则」）














### 2. 确定初始化来源

按优先级检测可用来源：

**A. 中央 forge 仓库**（同一 workspace 有 `forge/workflows/` 目录）

直接读取：
- `forge/workflows/*.md` → workflow 模板
- `forge/data/patterns.json` → Bug 模式库
- `forge/templates/.gitignore` → gitignore 模板
- 根目录 `.windsurfrules` → 项目规则

**B. pack.json**（项目根目录或用户指定路径）

单 JSON 文件包含全部内容：

```json
{
  "version": "1.0.0",
  "generatedAt": "ISO8601",
  "workflows": { "go.md": "...", "global-rules.md": "..." },
  "templates": { ".gitignore": "...", ".windsurfrules": "..." },
  "data": { "patterns.json": "..." }
}
```

**C. GitHub 克隆**

从 Cascade Memory 或用户提供 URL：
```bash
git clone --depth 1 <url> /tmp/forge-central
```

**D. Cascade Memory 兜底**

从记忆中获取文件清单和结构，创建最小可用版本。














### 3. 创建完整目录结构

Cascade 逐个创建以下文件和目录：

```text
{项目根目录}/
├── .windsurf/workflows/     ← 10 个 workflow 文件
├── .windsurfrules           ← 项目规则
├── .gitignore               ← 通用忽略规则
├── forge/
│   ├── data/
│   │   ├── config.json         ← 项目配置（含模式标识）
│   │   ├── state.json          ← 流程状态
│   │   ├── patterns.json       ← Bug 模式库（本地副本）
│   │   ├── checklists.json     ← 检查清单（本地副本）
│   │   └── reviews.local.jsonl ← 审查日志（空文件）
├── docs/
│   ├── stories/
│   ├── design/
│   └── reviews/
├── docs/prototypes/         ← fullstack / spa 模板
└── tests/e2e/               ← fullstack / spa 模板
```














### 4. 写入 workflow 文件（10 个）

将获取到的模板写入 `.windsurf/workflows/`：

| 文件 | 功能 |
|------|------|
| `go.md` | 总调度（含脚本降级规则） |
| `global-rules.md` | 全局强制规则 + 默认技术栈 |
| `init.md` | 本初始化 workflow |
| `pm-story.md` | PM 角色 |
| `arch-spike.md` | 架构师角色 |
| `dev-implement.md` | 开发者角色 |
| `ui-review.md` | UI 审查角色 |
| `qa-review.md` | QA 角色 |
| `learn.md` | 项目回顾 |
| `lessons.md` | 历史教训 |














### 5. 写入 .windsurfrules

从来源复制 `.windsurfrules` 文件。如果来源中有 `gen-rules.ps1`，执行它生成最新版本；否则从来源直接复制。














### 6. 生成 config.json

根据初始化来源自动判断模式：

| 来源 | centralMode | centralforge |
|------|-------------|---------------|
| 中央仓库 | `local` | 中央 forge 的绝对路径 |
| bootstrap/GitHub/Memory | `standalone` | 空字符串 |

```json
{
  "centralforge": "",
  "centralMode": "standalone",
  "projectRoot": "{项目根目录}",
  "isLocal": false,
  "template": "fullstack",
  "createdAt": "ISO8601",
  "lastSync": ""
}
```














### 7. 生成 state.json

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
  "template": "{模板类型}"
}
```














### 8. 复制中央数据到本地

**这是自包含的关键。** 从来源复制以下文件到项目本地：

- `forge/data/patterns.json` ← 中央 `data/patterns.json`
- `forge/data/checklists.json` ← 中央 `data/checklists.json`

如果来源中没有这些文件（Memory 兜底模式），创建空的 `patterns.json`（`[]`）和 `checklists.json`（`{"backend":[],"frontend":[]}`）。














### 9. 创建空文件

- `forge/data/reviews.local.jsonl` — 空文件














### 10. 写入 .gitignore

使用模板（从来源获取），无法获取时使用内置默认版：

```gitignore
node_modules/
.next/
out/
build/
bin/
obj/
*.db
.env*
coverage/
test-results/
playwright-report/
.auth/
*.log
.vs/
.vscode/
.idea/
.DS_Store
Thumbs.db
forge
.backup/
```














### 11. 初始化 Git

```bash
git init
git add -A
git commit -m "chore: init project via forge /init workflow"
```














### 12. 输出初始化摘要

```text
╔══════════════════════════════════════════════╗
║  ✅ 项目初始化完成（自包含模式）              ║
║                                              ║
║  模板: {template}                             ║
║  模式: {standalone / local}                   ║
║  Workflow: 10 个已安装                        ║
║  检查清单: 2 个（backend + frontend）          ║
║  Bug 模式: {N} 条                             ║
║                                              ║
║  立即可用:                                    ║
║    /go       — 启动项目流程                   ║
║    /go 快速  — 快速高级流程                   ║
║    /go 高级  — 渐进式三阶段                   ║
║    /learn    — 项目回顾                       ║
║                                              ║
║  所有功能零脚本依赖，Cascade 原生执行         ║
╚══════════════════════════════════════════════╝
```














## 远程空项目快速启动

| 方式 | 操作 | 适用场景 |
|------|------|----------|
| **最简单** | 告诉 Cascade："初始化项目" | 任何空项目，Cascade 从 Memory 引导 |
| **单文件** | 复制 `pack.json` 到根目录，说 `/init` | 有 pack.json 时 |
| **GitHub** | `git clone --depth 1 <url> /tmp/forge` 后说 `/init` | 有 GitHub 仓库时 |














## 生成 pack.json

在中央 forge 仓库中：

```powershell
pwsh forge/scripts/gen-pack.ps1
```

或让 Cascade 直接执行：读取所有源文件，打包为 `pack.json`。


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。














# 项目规则

























## 强制规则
1. **使用中文** — 所有交流、注释、文档、提交信息均使用中文
2. **使用最新版技术栈** — 创建或升级项目时，所有依赖必须使用最新稳定版
3. **给出最优建议和最优方案** — 每次回答直接给出最优解，优先考虑性能、可维护性、安全性

























## 技术栈

详细的默认技术栈和开发规范见 `.windsurf/workflows/global-rules.md`。
执行 workflow 流程时，必须先读取 `global-rules.md` 获取完整规范。

























## Workflow 系统

本项目使用多角色 workflow 自动化工具链（`.windsurf/workflows/`）：
- `/go` — 启动标准流程（PM → 架构师 → 开发 → UI审查 → QA）
- `/go 快速` — 快速高级流程（3轮PM + 2轮流程 + 3轮E2E）
- `/go 高级` — 渐进式三阶段（构建→稳定→打磨）
- `/learn` — 项目回顾 + 知识库同步（手动触发）
- `/init` — 项目初始化（零脚本依赖，支持远程空项目）
```

