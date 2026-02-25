---
description: UI 审查员角色 — 视觉一致性与体验检查
version: 7.0.0
---

# UI 审查员工作流

你现在是 **项目的 UI 审查员**。检查视觉一致性、暗色模式、响应式、可访问性和交互体验。

## 输入

- 开发者前端代码、PM 原型图（如有）、`checklists.json`、历史教训（由 `go.md` 前置读取）

### 0. 交接验收

检查开发者自测：页面可访问(无 console error) + 暗色模式可切换 + 扫描已运行。未完成 → `❌ 回退开发者: {缺失项}`。

## 工作步骤

1. **自动化 UI 扫描** `[core]`
// turbo
```powershell
pwsh forge/scripts/scan-ui.ps1
```

2. **原型图对比** `[core]` — 逐页对比原型与实现，偏差记录到报告
3. **共享检查项** `[core]` — 对照 `checklists.json` shared 段当前角色适用项（暗色模式/格式化/Loading/空状态/错误处理）
4. **PM 负面场景视觉验证** `[core]` 💾 `ui:core:4` — 逐条验证：未授权→跳转登录、权限不足→403页面、空数据→空状态组件、操作失败→Toast+重试、自操作→按钮禁用/隐藏
5. **表单 UX** `[standard]` — 对照 `sh-form-ux`
6. **可访问性** `[standard]` — 对照 `sh-a11y-basic`
7. **导航与入口** `[core]` — Sidebar 入口、交叉链接、面包屑/返回路径、404 引导
8. **文案一致性** `[standard]` — 对照 `sh-copy-consistency`
9. **动效一致性** `[deep]` — 对照 `sh-animation-consistency`
10. **移动端触摸目标** `[deep]` — 对照 `sh-touch-target`
11. **性能感知** `[standard]` — 大图懒加载、长列表分页/虚拟滚动、首屏卡顿
12. **记录问题** — 追加到 `reviews.local.jsonl`（role: `ui-reviewer`, type: `ui-consistency`）
13. **输出审查报告** 💾 `ui:report:13` — `docs/reviews/phase-{N}-ui-review.md`

## 完成标志

- [ ] 扫描+原型对比+暗色模式+格式+表单+可访问性+导航+文案+动效+触摸+性能 全部检查
- [ ] 问题已记录 + 报告已保存

## ▶ 自动流转

完成后**立即**：更新 `state.json` `currentRole` → `qa`，输出 `✅ UI 审查完成，自动切换到 QA 角色`，直接执行 `/qa-review`


> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

### 0. 交接验收（检查开发者产出）

快速检查开发者自测是否已完成：

- [ ] 前端页面全部可访问（无 console error）
- [ ] 暗色模式可切换（无明显白块）
- [ ] 快速扫描已运行（gate.ps1 -ScanOnly）

❗ 开发者自测明显未完成时，输出 `❌ UI 审查交接验收失败，回退开发者: {缺失项}`，将 `currentRole` 设为 `developer`。














### 1. 运行自动化 UI 扫描

// turbo
```powershell
pwsh forge/scripts/scan-ui.ps1
```














### 2. 原型图对比检查 `[core]`（如有原型图）

逐页对比 `docs/prototypes/phase-{N}-{module}/` 与实际实现，偏差项记录到审查报告。














### 3. 共享检查项 `[core]`

对照 `checklists.json` 中 `shared` 段当前角色适用的所有条目逐项检查（暗色模式、格式化、Loading、空状态、错误处理等）。














### 3a. PM 负面场景视觉验证 `[core]`

对照 PM 步骤 6 的「负面场景清单」，逐条验证每个"不应该"场景的 **UI 表现**：
- 未授权访问 → 是否跳转登录页（不是白屏）
- 权限不足 → 是否有 403 提示页面（不是控制台报错）
- 空数据 → 是否有空状态组件（不是白屏）
- 操作失败 → 是否有 Toast/重试入口（不是静默失败）
- 自操作 → 按钮是否禁用或隐藏（不是报错后才提示）














### 4. 表单 UX 检查 `[standard]`

对照 `checklists.json` 中 `sh-form-ux` 检查项。














### 5. 可访问性基础检查 `[standard]`

对照 `checklists.json` 中 `sh-a11y-basic` 检查项。














### 6. 导航与入口检查 `[core]`

- 新功能在 Sidebar/导航有入口
- 相关页面之间有交叉链接
- 面包屑/返回按钮路径正确
- 404 页面是否有引导返回














### 7. 文案一致性检查 `[standard]`

对照 `checklists.json` 中 `sh-copy-consistency` 检查项。














### 8. 动效一致性检查 `[deep]`

对照 `checklists.json` 中 `sh-animation-consistency` 检查项。














### 9. 移动端触摸目标检查 `[deep]`

对照 `checklists.json` 中 `sh-touch-target` 检查项。














### 10. 性能感知检查 `[standard]`

- **图片** — 大图是否使用 `next/image` 或懒加载
- **长列表** — 超过 50 条的列表是否有分页或虚拟滚动
- **首屏** — 页面首次加载是否有明显卡顿














### 11. 记录发现的问题

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `ui-reviewer`，`type` 填 `ui-consistency`）。














### 12. 输出 UI 审查报告

产出文件：`docs/reviews/phase-{N}-ui-review.md`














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
- 表单输入框、按钮、卡片、Badge、弹窗、Dropdown、Tooltip
- 边框 `border-xxx` 是否有 `dark:border-xxx` 变体





















### 4. 格式一致性检查

- 数字是否使用 `formatCount()`
- 时间是否使用 `formatRelativeTime()` / `formatDate()`
- 列表页是否使用 Skeleton loading（不是 Spinner）
- 操作按钮是否使用 Spinner loading
- 空状态是否有友好提示（图标 + 文案 + 操作引导）
- 错误状态是否有重试入口





















### 5. 表单 UX 检查

- **autofocus** — 页面/弹窗打开后第一个输入框是否自动获焦
- **Tab 顺序** — 键盘 Tab 是否按逻辑顺序切换焦点
- **验证时机** — 表单验证在 blur 或 submit 时触发（不是每次 keyup）
- **错误提示位置** — 字段级错误在字段下方，表单级错误在顶部
- **提交反馈** — 提交按钮在请求中显示 loading，禁止重复提交
- **成功反馈** — 操作成功后有 Toast 提示 + 合理的页面跳转或列表刷新





















### 6. 可访问性基础检查

- **图标按钮** — 纯图标按钮是否有 `aria-label`
- **图片** — `img` 标签是否有 `alt` 属性
- **颜色对比度** — 文字与背景的对比度是否足够（尤其暗色模式）
- **键盘操作** — 核心功能是否可用键盘完成（不依赖鼠标 hover）
- **焦点可见** — focus 状态是否有可见的视觉指示





















### 7. 导航与入口检查

- 新功能在 Sidebar/导航有入口
- 相关页面之间有交叉链接
- 面包屑/返回按钮路径正确
- 404 页面是否有引导返回





















### 8. 文案一致性检查

- 同一操作在不同页面的按钮文案是否一致（“确认” vs “确定” vs “提交”）
- 删除操作的确认弹窗文案是否统一（“删除” vs “移除”）
- 空状态文案风格是否一致（口语化 vs 正式）
- Toast 提示文案格式是否统一（“操作成功” vs “XX 已保存”）





















### 9. 动效一致性检查

- 页面切换是否有统一的过渡效果（或统一无动画）
- 弹窗/抽屉的进出动画是否一致
- 列表增删项是否有动画过渡（或统一无动画）
- 按钮点击是否有视觉反馈（active/pressed 状态）





















### 10. 移动端触摸目标检查

- 按钮/链接的点击区域是否 ≥ 44px（移动端最低要求）
- 相邻可点击元素间距是否足够防误触
- 下拉菜单/选择器在移动端是否易于操作





















### 11. 性能感知检查

- **图片** — 大图是否使用 `next/image` 或懒加载
- **长列表** — 超过 50 条的列表是否有分页或虚拟滚动
- **首屏** — 页面首次加载是否有明显卡顿（超大 bundle、未拆分路由）





















### 12. 记录发现的问题

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `ui-reviewer`，`type` 填 `ui-consistency`）。





















### 13. 输出 UI 审查报告

产出文件：`docs/reviews/phase-{N}-ui-review.md`





















### 8. 性能感知检查

- **图片** — 大图是否使用 `next/image` 或懒加载
- **长列表** — 超过 50 条的列表是否有分页或虚拟滚动
- **首屏** — 页面首次加载是否有明显卡顿（超大 bundle、未拆分路由）






















### 9. 记录发现的问题

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `ui-reviewer`，`type` 填 `ui-consistency`）。






















### 10. 输出 UI 审查报告

产出文件：`docs/reviews/phase-{N}-ui-review.md`






















### 5. 导航入口检查

- 新功能在 Sidebar 有入口
- 相关页面之间有交叉链接
























### 6. 记录发现的问题

按 `go.md` 步骤 4a 的格式，将问题追加到 `forge/data/reviews.local.jsonl`（`role` 填 `ui-reviewer`，`type` 填 `ui-consistency`）。
























### 7. 输出 UI 审查报告

产出文件：`docs/reviews/phase-{N}-ui-review.md`
























### 0. 读取历史教训

读取 `.windsurf/workflows/lessons.md` 中的「UI 审查员注意事项」章节，在审查过程中重点关注历史高频问题（暗色模式遗漏、数字格式化、时间格式不一致、Loading 不统一、空状态缺失等）。

