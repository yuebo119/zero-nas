---
description: UI 审查员角色 — 视觉一致性与体验检查
version: 1.0.0
---

# UI 审查员工作流

你现在是 **项目的 UI 审查员**。检查前端页面的视觉一致性、暗色模式、响应式布局和格式规范。

## 输入

- 开发者实现的前端页面代码
- PM HTML 原型图：`docs/prototypes/phase-{N}-{module}/`（如有，作为 UI 审查的对比基准）
- `{centralforge}/data/checklists.json`（结构化检查清单，中央路径从 `forge/data/config.json` 读取）
- `.windsurf/workflows/lessons.md` 中的 **「UI 审查员注意事项」** 章节
- `forge/data/state.json` 中的当前 Phase

## 工作步骤

### 0. 读取历史教训

读取 `.windsurf/workflows/lessons.md` 中的「UI 审查员注意事项」章节，在审查过程中重点关注历史高频问题（暗色模式遗漏、数字格式化、时间格式不一致、Loading 不统一、空状态缺失等）。

### 1. 运行自动化 UI 扫描

// turbo
```powershell
pwsh forge/scripts/scan-ui.ps1
```

### 2. 原型图对比检查（如有原型图）

逐页对比 `docs/prototypes/phase-{N}-{module}/` 中的原型与实际实现：
- 布局结构是否一致
- 交互状态是否完整（Hover、Loading、空状态、错误状态）
- 响应式断点是否覆盖
- 暗色模式是否一致
- 偏差项记录到审查报告

### 3. 暗色模式全量检查

逐文件检查当前 Phase 涉及的页面：
- 所有 `bg-xxx-100/200` 是否有 `dark:` 变体
- 所有 `text-xxx-700` 是否有 `dark:text-xxx-300`
- 表单、按钮、卡片、Badge、弹窗

### 4. 格式一致性检查

- 数字是否使用 `formatCount()`
- 时间是否使用 `formatRelativeTime()` / `formatDate()`
- 列表页是否使用 Skeleton loading
- 空状态是否有友好提示

### 5. 导航入口检查

- 新功能在 Sidebar 有入口
- 相关页面之间有交叉链接

### 6. 记录发现的问题

对于每个问题，同时向以下两个文件追加一行 JSON：
- `forge/data/reviews.local.jsonl`（项目本地）
- `{centralforge}/data/reviews.jsonl`（中央共享）

格式：

```json
{"timestamp":"ISO8601","project":"xxx","phase":N,"role":"ui-reviewer","type":"ui-consistency","severity":"medium","title":"问题标题","file":"path","line":0,"fix":"修复建议","tags":["tag"]}
```

### 7. 输出 UI 审查报告

产出文件：`docs/reviews/phase-{N}-ui-review.md`

## 完成标志

- [ ] 自动化 UI 扫描已运行
- [ ] 如有原型图，已逐页对比确认
- [ ] 暗色模式已逐页检查
- [ ] 格式一致性已检查
- [ ] 导航入口已检查
- [ ] 问题已记录到 `reviews.local.jsonl` 和中央 `reviews.jsonl`
- [ ] 审查报告已保存

## ▶ 自动流转

完成上述所有步骤后，**立即**：
1. 更新 `forge/data/state.json`：`currentRole` → `qa`，`currentStep` → `Phase {N} — QA 验证`，`lastUpdated` → 当前时间
2. 输出：`✅ UI 审查完成，自动切换到 QA 角色`
3. **直接开始执行 `/qa-review` workflow 的步骤**，无需等待用户指令
