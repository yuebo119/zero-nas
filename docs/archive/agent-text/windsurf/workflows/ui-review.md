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

2. **原型图对比** `[core]` — 逐页对比原型与实现，偏差记录到报告。**纯后端/优化 Phase** 无 UI 变更时标注「范围缩减」，仅审查新增前端组件
3. **共享检查项** `[core]` — 对照 `checklists.json` shared 段当前角色适用项（暗色模式/格式化/Loading/空状态/错误处理）
4. **PM 负面场景视觉验证** `[core]` 💾 `ui:core:4` — 逐条验证：未授权→跳转登录、权限不足→403页面、空数据→空状态组件、操作失败→Toast+重试、自操作→按钮禁用/隐藏
5. **表单 UX** `[standard]` — 对照 `sh-form-ux`
6. **可访问性** `[standard]` — 对照 `sh-a11y-basic`
7. **导航与入口** `[core]` — Sidebar 入口、交叉链接、面包屑/返回路径、404 引导
8. **文案一致性** `[standard]` — 对照 `sh-copy-consistency`
9. **动效一致性** `[deep]` — 对照 `sh-animation-consistency`
10. **移动端触摸目标** `[deep]` — 对照 `sh-touch-target`
11. **性能感知** `[standard]` — 大图懒加载、长列表分页/虚拟滚动、首屏卡顿
12. **记录问题** — 发现的 UI 问题用编辑工具追加到 `forge/data/reviews.local.jsonl`（role: `ui-reviewer`, type: `ui-consistency`）。无特别发现时可跳过，`/learn` 5b 会从审查报告中补充提取
13. **输出审查报告** 💾 `ui:report:13` — `docs/reviews/phase-{N}-ui-review.md`

## 完成标志

- [ ] 扫描+原型对比+暗色模式+格式+表单+可访问性+导航+文案+动效+触摸+性能 全部检查
- [ ] 问题已记录 + 报告已保存

## ▶ 自动流转

完成后**立即**：更新 `state.json` `currentRole` → `qa`，输出 `✅ UI 审查完成，自动切换到 QA 角色`，直接执行 `/qa-review`
