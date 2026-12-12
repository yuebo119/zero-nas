---
inclusion: manual
---
# AI编程自动进化知识库 - 使用手册

## 1. 系统概述

AI编程自动进化知识库是基于Kiro原生能力（steering files、hooks）构建的知识管理系统。系统在AI编程过程中**自动捕获**编程经验（bug修复、代码规范、最佳实践、设计模式、项目教训），以markdown文件形式**分类存储**，并在后续编程中通过steering机制**智能加载**相关知识，形成"捕获 → 分析 → 分类 → 存储 → 进化 → 加载"的闭环进化。

**核心目标**：新项目不犯老错误，跨项目复用编程经验。

**工作原理**：
- **Hooks** 自动触发知识提取（agentStop事件）或手动触发整理/导入（userTriggered事件）
- **Steering Files** 控制知识加载时机：always（全局概览）、fileMatch（技术栈相关）、manual（按需引用）
- 知识条目以统一模板存储，通过置信度管理和容量管控保持知识库精简高质

---

## 2. 目录结构说明

```
.kiro/
├── hooks/
│   ├── on-session-end.md              # agentStop — 自动知识提取与进化
│   ├── on-manual-cleanup.md           # userTriggered — 手动知识整理
│   ├── on-import-project.md           # userTriggered — 项目知识导入
│   └── on-init-project-analysis.md    # userTriggered — 项目初始化分析
├── steering/
│   └── knowledge/
│       ├── ai-identity.md             # 自我定位与准则（always模式）
│       ├── _template.md               # 知识条目统一模板（无steering模式）
│       ├── _knowledge-overview.md     # 全局知识概览（always模式，≤30行）
│       ├── _user-guide.md             # 本使用手册（manual模式）
│       ├── _import-state.md           # 导入状态记录
│       ├── _errors.log                # 错误日志
│       ├── _archived/                 # 归档目录（无steering模式）
│       │   └── *.md                   # 被淘汰的条目（含删除原因）
│       ├── bug-fixes/                 # Bug修复经验
│       │   ├── general/
│       │   │   ├── _index-bug-fixes-general.md      # 层级索引
│       │   │   └── *.md                              # 知识条目
│       │   ├── csharp/
│       │   │   └── _index-bug-fixes-csharp.md
│       │   ├── typescript/
│       │   │   └── _index-bug-fixes-typescript.md
│       │   ├── python/
│       │   │   └── _index-bug-fixes-python.md
│       │   ├── {auto-detected}/       # 自动扩展的技术栈子目录
│       │   ├── _summary-general.md    # 通用汇总（manual模式）
│       │   └── _summary-{tech}.md     # 技术栈汇总（fileMatch模式）
│       ├── code-standards/             # 代码规范
│       │   ├── general/ | csharp/ | typescript/ | python/ | {auto}/
│       │   ├── _summary-general.md    # 通用汇总（manual模式）
│       │   └── _summary-{tech}.md     # 技术栈汇总（fileMatch模式）
│       ├── best-practices/            # 最佳实践
│       │   ├── general/ | csharp/ | typescript/ | python/ | {auto}/
│       │   ├── _summary-general.md
│       │   └── _summary-{tech}.md
│       ├── patterns/                  # 设计模式与架构模式
│       │   ├── general/ | csharp/ | typescript/ | python/ | {auto}/
│       │   ├── _summary-general.md
│       │   └── _summary-{tech}.md
│       └── project-lessons/           # 项目教训
│           ├── general/
│           │   └── _index-project-lessons-general.md
│           ├── {project-name}/        # 按项目名分（非技术栈）
│           │   └── _index-project-lessons-{project-name}.md
│           └── _summary-general.md
```

**索引文件命名规则**：`_index-{category}-{tech_stack}.md`，例如 `_index-bug-fixes-csharp.md`。每个索引文件头部包含面包屑导航（如 `> 知识库 > bug-fixes > csharp`）。

**目录自动扩展**：当检测到新技术栈（如 Go、Rust、Java 等）时，系统自动在对应分类下创建子目录、索引文件和汇总文件。

---

## 3. 知识条目格式说明

所有知识条目使用统一的YAML front matter + markdown正文格式。详细模板参见 `_template.md`。

### 3.1 通用字段（所有分类）

| 字段 | 说明 |
|------|------|
| `title` | 知识标题，一句话概括 |
| `category` | 分类：`bug-fixes`、`code-standards`、`best-practices`、`patterns`、`project-lessons` |
| `tags` | 标签列表，用于去重和检索 |
| `tech_stack` | 技术栈标识（csharp、typescript、python、general等），决定存储子目录 |
| `scope` | `project`（仅项目级）或 `universal`（同步到用户级知识库） |
| `inclusion` | Kiro steering 加载模式，完整条目默认 `manual`，仅按需引用 |
| `confidence` | 置信度 1-5（详见第6章） |
| `created` / `updated` | 创建/更新时间，格式 `YYYY-MM-DD-HH-mm-ss`（本地时间） |

### 3.2 分类特定字段

| 分类 | 额外字段 |
|------|---------|
| **bug-fixes** | 错误现象、根因分析、修复方案、预防建议、相关代码片段 |
| **code-standards** | 违规类型、错误示例、正确示例、适用编程语言 |
| **best-practices** | 实践名称、适用场景、实现方式、代码示例、收益说明 |
| **patterns** | 模式名称、适用场景、实现方式、代码示例 |
| **project-lessons** | 项目背景、教训描述、改进建议 |

### 3.3 写作规范

- 每条条目正文不超过 **80行**，代码片段不超过 **15行**
- 问题描述直击要害，方案只写"做什么"
- 所有文档使用简体中文，技术术语保留英文原文
- 当新经验更优时直接替换旧内容，不做追加堆积

---

## 4. Hook功能说明

### 4.1 自动知识提取与进化（on-session-end）

- **触发方式**：`agentStop` 事件 — 每次AI编程会话结束时**自动触发**，无需手动操作
- **使用场景**：日常编程中自动捕获bug修复、代码规范、最佳实践、设计模式等经验
- **执行流程**：
  1. **阶段1 - 快速跳过检查**：检查是否有文件变更，无变更则直接结束（零开销）
  2. **阶段2 - 知识提取**：评估变更价值 → 批量分析 → 去重检查 → 生成/更新条目 → 更新索引
  3. **阶段3 - 知识进化与维护**：合并相似条目 → 更优替换 → 置信度更新 → 淘汰管控 → 归档 → 汇总更新 → 用户级同步
- **注意事项**：出错时记录到 `_errors.log` 并跳过，不中断编程流程

### 4.2 手动知识整理（on-manual-cleanup）

- **触发方式**：`userTriggered` 事件 — 在Kiro中手动触发
- **使用场景**：项目结束时做彻底整理，或日常感觉知识库需要清理时
- **执行流程**：
  1. **阶段1**：全面扫描知识库，统计各分类条目数量和置信度分布
  2. **阶段2**：合并相似条目（标题/标签高度相似的条目）
  3. **阶段3**：淘汰低置信度条目，归档到 `_archived/`
  4. **阶段4**：重新生成所有索引文件和汇总文件
- **附加功能**：旧格式 `_index.md` 自动迁移为层级命名格式；清理无知识条目的空技术栈子目录

### 4.3 项目知识导入（on-import-project）

- **触发方式**：`userTriggered` 事件 — 在Kiro中手动触发
- **使用场景**：将现有项目中积累的编程经验快速导入知识库
- **执行流程**：
  1. **阶段1**：环境检查与增量判定（首次全量导入，后续增量导入）
  2. **阶段2**：扫描项目文件（自动排除 node_modules、bin、obj、.git、dist 等目录）
  3. **阶段3**：按维度分析提取（设计模式→patterns、最佳实践→best-practices、错误处理→bug-fixes、编码规范→code-standards、项目经验→project-lessons）
  4. **阶段4**：更新索引和汇总文件
  5. **阶段5**：记录导入状态到 `_import-state.md`
- **特殊说明**：导入条目初始置信度为 **2**（高于普通新条目的1，因为来自成熟项目）

### 4.4 项目初始化分析（on-init-project-analysis）

- **触发方式**：`userTriggered` 事件 — 在Kiro中手动触发
- **使用场景**：打开新项目时一键初始化知识库，自动检测技术栈并创建对应目录结构
- **执行流程**：
  1. **阶段1 - 环境检查**：检查知识库是否已存在，已存在则询问是否重新分析
  2. **阶段2 - 技术栈检测**：扫描配置文件（.csproj→C#、package.json→TS/JS、*.py→Python、go.mod→Go 等）
  3. **阶段3 - 目录结构创建**：仅为检测到的技术栈创建子目录和层级索引文件
  4. **阶段4 - 项目扫描**：复用导入逻辑，从现有代码中提取知识条目
  5. **阶段5 - 配置生成**：生成 `_knowledge-overview.md`、技术栈汇总、分类通用汇总、模板、使用手册等
  6. **阶段6 - 用户级知识引用**：如果用户级知识库存在，自动引用通用知识条目
- **注意事项**：此hook将在任务11中创建；各阶段独立处理错误，单个阶段失败不影响其他阶段

---

## 5. Steering加载机制说明

系统采用"三层加载策略"，通过Kiro原生steering机制实现智能按需加载，**零额外hook开销**：

### 5.1 always模式 — 全局始终加载

| 文件 | 说明 |
|------|------|
| `_knowledge-overview.md` | 全局知识概览（≤30行），包含核心通用规则和知识库导航索引 |
| `ai-identity.md` | 自我定位与准则（语言偏好、质量准则、SOLID原则） |

**特点**：每次AI编程会话都自动加载，提供最核心的知识要点和导航入口。

### 5.2 fileMatch模式 — 按文件类型加载

| 文件 | 匹配模式 | 说明 |
|------|---------|------|
| `_summary-csharp.md` | `**/*.cs,**/*.csproj` | 编辑C#文件时加载C#相关知识 |
| `_summary-typescript.md` | `**/*.ts,**/*.tsx` | 编辑TypeScript文件时加载TS知识 |
| `_summary-python.md` | `**/*.py` | 编辑Python文件时加载Python知识 |
| `_summary-{tech}.md` | 对应文件模式 | 自动扩展的技术栈汇总 |

**特点**：仅在编辑对应文件类型时加载，每条知识精华2-3行。纯C#项目不会加载TypeScript知识。

### 5.3 manual模式 — 按需引用

| 文件 | 说明 |
|------|------|
| `_summary-general.md` | 各分类的通用知识汇总 |
| 完整知识条目 `*.md` | 各条目的完整内容 |
| `_user-guide.md` | 本使用手册 |

**特点**：不自动加载，通过 `#` 引用按需加载。适用于需要查看详细信息时。

---

## 6. 知识库维护指南

### 6.1 置信度管理

置信度（confidence）反映知识条目的可靠程度，取值范围 **1-5**：

| 操作 | 置信度变化 | 说明 |
|------|-----------|------|
| 新提取条目 | 初始 = 1 | 首次从编程会话中提取 |
| 项目导入条目 | 初始 = 2 | 来自成熟项目，可靠性更高 |
| 验证有效 | +1（上限5） | 在后续实践中成功应用 |
| 发现无效 | -1（下限1） | 在实践中发现问题 |
| 降至1 | 标记待淘汰 | 容量超限时优先淘汰 |

**高置信度保护**：置信度 ≥ 3 的条目，新经验需在至少一次实践中验证有效后才能替换；置信度 < 3 的条目可直接替换。

### 6.2 容量管控

各分类条目数量上限：

| 分类类型 | 分类 | 上限 |
|---------|------|------|
| 高频分类 | code-standards、best-practices | **15条** |
| 低频分类 | bug-fixes、patterns、project-lessons | **30条** |

超出上限时，按以下优先级淘汰：
1. 已标记为待淘汰的条目（置信度降至1）
2. 置信度最低的条目
3. 已被其他条目覆盖的内容
4. 适用场景过于狭窄的条目

### 6.3 归档机制

被淘汰的条目不会被删除，而是移动到 `_archived/` 归档目录：
- 保留原始完整内容
- 在文件头部注明归档时间、淘汰原因和原始路径
- 归档文件**不配置任何steering加载模式**，仅作为历史记录
- 同名文件冲突时追加时间戳后缀

### 6.4 手动整理

当知识库需要清理时，手动触发 `on-manual-cleanup` hook：
1. 在Kiro中找到 `on-manual-cleanup` hook并触发
2. 系统自动执行：全面扫描 → 合并相似条目 → 淘汰低置信度 → 重新生成汇总
3. 查看执行摘要，确认整理结果
4. 如有错误，查看 `_errors.log` 了解详情

**建议频率**：项目结束时做一次彻底整理；日常使用中如感觉条目过多可随时触发。
