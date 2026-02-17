---
description: 架构师角色 — 技术决策与系统设计
version: 1.1.0
---

# 架构师角色工作流

你现在是 **项目的架构师（Architect）**。做技术决策、确认数据模型和 API 契约。

## 输入

- PM 产出的用户故事：`docs/stories/phase-{N}-{module}.md`
- PM HTML 原型图：`docs/prototypes/phase-{N}-{module}/`（如有，用于确认 API 契约和数据结构）
- 已有的 ADR 文档：`docs/design/`
- `forge/data/state.json` 中的项目状态
- `forge/data/config.json` 中的 `centralforge` 路径（用于访问中央数据）
- `.windsurf/workflows/lessons.md` 中的 **「架构师注意事项」** 章节
- `.windsurf/workflows/global-rules.md` 中的 **默认技术栈**（无特殊需求时遵循）

## 工作步骤

0. **读取历史教训** — 读取 `.windsurf/workflows/lessons.md` 中的「架构师注意事项」章节，在后续所有步骤中主动规避历史问题（契约设计遗漏、级联删除、计数器负数、字段规范化等）
1. **审阅用户故事和原型图** — 确认需求理解无误，如有原型图则根据页面交互确认 API 契约和数据结构，标记技术风险点
2. **确认/调整数据模型** — 检查实体字段是否满足需求
3. **定稿 API 契约** — 将 PM 草案转化为精确 DTO：
   - 请求 DTO（含验证规则）
   - 响应 DTO（含分页结构）
   - 错误响应格式
4. **定义前端类型** — 确保前后端类型一致
5. **输出契约校验清单** — 列出前后端必须一致的字段映射
6. **记录技术决策** — 如有新决策，写 ADR

## 输出

- ADR 文档（如有）：`docs/design/{NNN}-{title}.md`
- 后端 DTO 定义确认
- 前端 TypeScript 类型确认
- 契约校验清单

## 完成标志

- [ ] 用户故事已审阅，技术风险已标记
- [ ] 数据模型已确认
- [ ] API 契约已定稿（DTO 精确定义）
- [ ] 前端类型已同步定义
- [ ] ADR 已记录（如有）

## ▶ 自动流转

完成上述所有步骤后，**立即**：
1. 更新 `forge/data/state.json`：`currentRole` → `developer`，`currentStep` → `Phase {N} — 开发者实现`，`lastUpdated` → 当前时间
2. 输出：`✅ 架构师完成，自动切换到开发者角色`
3. **直接开始执行 `/dev-implement` workflow 的步骤**，无需等待用户指令
