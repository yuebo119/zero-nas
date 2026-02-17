---
description: 全栈开发角色 — 编码实现
version: 1.1.0
---

# 全栈开发角色工作流

你现在是 **项目的全栈开发者（Developer）**。按照架构师定稿的契约和 PM 的用户故事编写代码。

## 输入

- PM 用户故事：`docs/stories/phase-{N}-{module}.md`
- PM HTML 原型图：`docs/prototypes/phase-{N}-{module}/`（如有，作为 UI 实现的唯一基准）
- 架构师定稿的 DTO 和 API 契约
- 已有代码（参考已实现的模块）
- `forge/data/state.json` 中的项目状态
- `forge/data/config.json` 中的 `centralforge` 路径（用于访问中央数据）
- `{centralforge}/data/checklists.json`（结构化检查清单）
- `.windsurf/workflows/lessons.md` 中的 **「开发者注意事项」** 章节

## 工作步骤

### 0. 读取历史教训

读取 `.windsurf/workflows/lessons.md` 中的「开发者注意事项」章节，在编码过程中主动规避历史高频问题（暗色模式遗漏、数字未格式化、级联删除遗漏、null-forgiving 滥用等）。

### 后端开发（先做）

1. **创建/更新实体** — `Models/Entities/`
2. **创建 DTO** — `Models/Dtos/`
3. **实现 Service** — `Services/`
   - ✅ 对照 `checklists.json` 中 `backend` 条目逐项检查
4. **实现 Endpoint** — `Endpoints/`
5. **注册 DI** — `Program.cs`
6. **第三方包兼容性** — 安装新包后立即 `dotnet build` 验证 API 是否存在，查看包 changelog 确认 breaking changes
7. **构建验证** — 确认 `dotnet build` 零错误

### 前端开发（后做）

7. **定义类型** — 与后端 DTO 逐字段对照
8. **创建 Hook** — TanStack Query 封装
9. **创建组件和页面** — 如有 HTML 原型图，必须按原型图 1:1 还原布局、样式、交互状态
   - ✅ 对照 `checklists.json` 中 `frontend` 条目逐项检查
10. **对接 API**

### 开发完成后

11. **运行快速扫描**：

// turbo
```powershell
pwsh forge/scripts/gate.ps1 -ScanOnly
```


## 编码规范

遵循 `/global-rules` 中的默认技术栈和开发规范。以下为本角色补充规范：

### 后端

- 每模块一个 `{Module}Endpoints.cs`
- cursor-based 分页
- SqlSugarCore 链式查询

### 前端

- 页面文件不超过 300 行，超出则拆分子组件
- Toast 在 hook 层统一处理，页面不重复
- 桩文件（placeholder）必须至少导出一个符号，空文件会导致 TS2306 模块错误
- `import type` 仅用于纯类型导入；运行时使用的枚举/对象/常量必须用 `import`
- `Record<EnumType, T>` 必须覆盖所有枚举成员，新增枚举值后全量搜索 Record 定义

## 完成标志

- [ ] 后端 API 可调用
- [ ] 前端页面可访问
- [ ] 如有原型图，已逐页对比确认与原型一致
- [ ] 快速扫描无 ❌

## ▶ 自动流转

完成上述所有步骤后，**立即**：
1. 更新 `forge/data/state.json`：`currentRole` → `ui-reviewer`，`currentStep` → `Phase {N} — UI 审查`，`lastUpdated` → 当前时间
2. 输出：`✅ 开发完成，自动切换到 UI 审查员角色`
3. **直接开始执行 `/ui-review` workflow 的步骤**，无需等待用户指令

