---
inclusion: manual
---
# 知识条目统一模板

> 此文件为知识条目的参考模板，供AI创建新知识条目时使用。此文件本身不是知识条目，不配置steering inclusion模式。

---

## 标准模板

```markdown
---
title: "[知识标题 - 一句话概括]"
category: "bug-fixes | code-standards | best-practices | patterns | project-lessons"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 问题
[1-3句话描述问题核心，不要冗余背景]

## 方案
[精简的解决方案，只写关键步骤]

## 代码
[只保留最关键的代码片段，不超过15行]

## 适用场景
[1-2句话说明何时适用]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

---

## 字段说明

### YAML Front Matter 字段

| 字段 | 说明 |
|------|------|
| `title` | 知识标题，一句话概括核心内容 |
| `category` | 分类：`bug-fixes`、`code-standards`、`best-practices`、`patterns`、`project-lessons` |
| `tags` | 标签列表，用于去重比较和检索 |
| `tech_stack` | 技术栈标识，决定存储到哪个二级子目录：`csharp`、`typescript`、`python`、`general` 等 |
| `scope` | 作用域：`project`（仅项目级）或 `universal`（同步到用户级知识库） |
| `inclusion` | Kiro steering 加载模式，完整条目默认为 `manual`，仅在需要详细信息时按需引用 |
| `file_match` | 仅 `fileMatch` 模式需要填写，如 `**/*.cs,**/*.csproj` |
| `confidence` | 置信度 1-5（详见下方置信度规则） |
| `created` | 创建时间，格式 `YYYY-MM-DD-HH-mm-ss`（本地时间） |
| `updated` | 最后更新时间，格式 `YYYY-MM-DD-HH-mm-ss`（本地时间） |

### 置信度（confidence）规则

- 新提取的条目：初始值为 **1**
- 从现有项目导入的条目：初始值为 **2**（来自成熟项目，可靠性更高）
- 经验证有效：**+1**（上限 5）
- 发现无效或导致问题：**-1**（下限 1）
- 降至 **1** 时：标记为待淘汰，容量超限时优先淘汰

### 替换原则

- 当新经验更优时，**直接替换**旧内容，而非简单追加
- "更优"判断标准：（a）新方案更贴合需求、能更好实现需求；（b）新方案bug更少或能彻底消灭bug
- **高置信度保护**：置信度 >= 3 的条目，需新经验在至少一次实践中验证有效后才能替换
- 置信度 < 3 的条目，可直接替换

---

## 分类特定模板

### Bug修复条目（category: bug-fixes）

```markdown
---
title: "[Bug标题 - 一句话概括]"
category: "bug-fixes"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 错误现象
[1-2句话描述错误的外在表现]

## 根因分析
[1-3句话说明根本原因]

## 修复方案
[精简的修复步骤]

## 代码
[修复前后的关键代码对比，不超过15行]

## 预防建议
[1-2句话说明如何避免再次发生]

## 适用场景
[1-2句话说明何时适用]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

### 代码规范条目（category: code-standards）

```markdown
---
title: "[规范标题 - 一句话概括]"
category: "code-standards"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 违规类型
[说明违反了什么规范]

## 错误示例
[错误的代码写法，不超过15行]

## 正确示例
[正确的代码写法，不超过15行]

## 适用编程语言
[列出适用的编程语言]

## 适用场景
[1-2句话说明何时适用]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

### 最佳实践条目（category: best-practices）

```markdown
---
title: "[实践标题 - 一句话概括]"
category: "best-practices"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 实践名称
[最佳实践的名称]

## 适用场景
[1-2句话说明何时使用此实践]

## 实现方式
[精简的实现步骤]

## 代码
[关键代码示例，不超过15行]

## 收益说明
[1-2句话说明采用此实践的收益]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

### 设计模式条目（category: patterns）

```markdown
---
title: "[模式标题 - 一句话概括]"
category: "patterns"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 模式名称
[设计模式或架构模式的名称]

## 适用场景
[1-2句话说明何时使用此模式]

## 实现方式
[精简的实现步骤]

## 代码
[关键代码示例，不超过15行]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

### 项目教训条目（category: project-lessons）

```markdown
---
title: "[教训标题 - 一句话概括]"
category: "project-lessons"
tags: ["标签1", "标签2"]
tech_stack: "csharp | typescript | python | general"
scope: "project | universal"
inclusion: "manual"
file_match: ""
confidence: 1
created: "YYYY-MM-DD-HH-mm-ss"
updated: "YYYY-MM-DD-HH-mm-ss"
---

## 项目背景
[1-2句话描述项目背景]

## 教训描述
[精简描述遇到的问题和教训]

## 改进建议
[具体的改进措施]

## 适用场景
[1-2句话说明何时适用]

## 更新历史
- YYYY-MM-DD-HH-mm-ss: 初始创建
```

---

## 写作规范

<!-- 以下规则适用于所有知识条目的创建和更新 -->

1. **篇幅限制**：每条条目正文不超过 **80行**，代码片段不超过 **15行**
2. **问题描述**：直击要害，不写无关背景
3. **解决方案**：只写"做什么"，不写"为什么这样做"的长篇论述
4. **代码示例**：只保留最核心的片段，完整代码用注释指向源文件
5. **语言要求**：所有文档使用简体中文，技术术语保留英文原文
6. **替换优先**：当新经验更优时直接替换旧内容，不做追加堆积
