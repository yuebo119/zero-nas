---
description: 全栈开发角色 — 编码实现
version: 7.0.0
---

# 全栈开发角色工作流

你现在是 **项目的全栈开发者（Developer）**。按架构师契约和 PM 用户故事编写代码。

## 输入

- PM 用户故事 + 原型图（如有，UI 唯一基准）
- 架构师定稿：DTO/API 契约/安全架构/级联删除/状态管理
- `checklists.json` 检查清单、历史教训（由 `go.md` 前置读取）

### 0. 交接验收

检查架构师产出：DTO 定义+验证规则 + 公开/认证标注 + 级联删除策略 + 状态管理边界。缺失 → `❌ 回退架构师: {缺失项}`。

## 后端开发（先做）

1. **创建实体** `[core]` — 级联删除策略、计数器 `Math.Max(0, count-1)`
2. **创建 DTO** `[core]` — 高频 DTO 共享构造方法
3. **实现 Service** `[core]` — 对照 `checklists.json` backend 段、级联清理、自操作防护、N+1 预防(批量查询)
4. **实现 Endpoint** `[core]` — 按 `[Public]`/`[Authorize]` 配置
5. **注册 DI + 错误处理** `[core]` — 统一异常过滤器(400 业务/500 系统)
6. **关键操作日志** `[standard]` — Serilog 结构化：注册/登录/删除/权限变更
7. **构建验证** `[core]` 💾 `dev:backend:7` — `dotnet build` 零错误 + 新包兼容性检查
8. **API 文档** `[standard]` — Scalar(`app.MapScalarApiReference()`)，每端点有 Summary/Description
9. **数据库迁移** `[standard]` — 新增列 nullable 或有默认值，验证旧数据
10. **健康检查** `[deep]` — `/health` 返回 DB + 依赖状态
11. **种子数据** `[standard]` — 空数据库首次运行正常

## 前端开发（后做）

12. **定义类型** `[core]` — 与后端 DTO 逐字段对照，枚举用常量，nullable `T | undefined`
13. **创建 Hook** `[core]` — TanStack Query 封装，Toast 在 hook 层统一
14. **实现状态管理** `[standard]` — TanStack Query(Server) + Zustand(Client) + 乐观更新
15. **创建组件和页面** `[core]` — 原型图 1:1 还原，对照 `checklists.json` frontend+shared 段
16. **错误处理 + 对接 API** `[core]` 💾 `dev:frontend:16` — ErrorBoundary + Toast

## 测试

17. **后端测试** `[core]` — Service 核心方法：正常+边界+异常+级联清理
18. **前端测试** `[standard]` 💾 `dev:test:18` — 工具函数 + 复杂 Hook

## 自测硬门禁（⚠️ 全部通过才能流转）

- [ ] `dotnet build` + `npx tsc --noEmit` + `tsc --noUnusedLocals --noUnusedParameters` 零错误
- [ ] API 全部可调用 + 页面全部可访问（无 console error）
- [ ] 暗色模式无白块 + 空数据有空状态 + 表单→列表数据一致 + 删除后计数器同步
- [ ] 每个 useQuery 消费处有 Loading/Error/Empty 三态 + refetchInterval 使用条件函数
- [ ] API baseURL 使用环境变量 + 前端导航使用 useRouter（非 window.location）
- [ ] 对照 PM 验收标准逐条标注 ✅/❌
- [ ] PM 负面场景清单逐条验证 + 关键操作有日志

// turbo
```powershell
pwsh forge/scripts/gate.ps1 -ScanOnly
```

## 编码规范

遵循 `/global-rules` 默认技术栈。补充：后端每模块一个 Endpoints 文件、cursor 分页、SqlSugarCore 链式查询、null 条件运算符替代 `!`。前端页面≤300行、`import type` 仅纯类型、`Record<Enum,T>` 覆盖所有成员、`router.push()` 替代 `history.back()`。

## 完成标志

- [ ] 后端 API 可调用 + 前端页面可访问 + 原型对比一致 + 测试通过 + 自测硬门禁全过 + 扫描无 ❌

## ▶ 自动流转

完成后**立即**：更新 `state.json` `currentRole` → `ui-reviewer`，输出 `✅ 开发完成，自动切换到 UI 审查员角色`，直接执行 `/ui-review`




> 自动合并说明：以下为保留的本地补充章节（与中央无同名章节，冲突策略为中央优先）。

## 工作步骤














### 0. 交接验收（检查架构师产出）

快速检查架构师产出是否满足开发最低要求：

- [ ] DTO 已精确定义（请求/响应字段 + 验证规则）
- [ ] 每个端点有明确的公开/认证标注
- [ ] 级联删除策略已定义
- [ ] 状态管理边界已明确（Server State vs Client State）

❗ 缺失关键项时，输出 `❌ 开发者交接验收失败，回退架构师: {缺失项}`，将 `currentRole` 设为 `architect`。














### 后端开发（先做）

1. **创建/更新实体** `[core]` — `Models/Entities/`
   - 实现架构师定义的级联删除策略
   - 计数器字段递减使用 `Math.Max(0, count - 1)`
2. **创建 DTO** `[core]` — `Models/Dtos/`
   - 高频 DTO 使用共享方法构造，避免重复映射代码
3. **实现 Service** `[core]` — `Services/`
   - ✅ 对照 `checklists.json` 中 `backend` 条目逐项检查
   - 删除操作必须实现级联清理（子评论、通知、收藏、点赞）
   - 自操作防护（关注/点赞/收藏检查是否操作自己）
   - 避免 foreach 内 await DB 查询（N+1），改用批量查询
4. **实现 Endpoint** `[core]` — `Endpoints/`
   - 按架构师标注的 `[Public]` / `[Authorize]` 配置认证
5. **注册 DI** `[core]` — `Program.cs`
6. **错误处理** `[core]` — 实现架构师定义的异常分层策略
   - 统一异常过滤器（IEndpointFilter 或 GlobalExceptionHandler）
   - 业务异常返回 400 + 明确错误信息，系统异常返回 500 + 通用提示
7. **关键操作日志** `[standard]` — 后端关键操作必须有结构化日志：
   - 用户注册/登录/登出
   - 数据创建/删除（含级联删除结果）
   - 权限变更、密码重置
   - 使用 Serilog 结构化格式：`Log.Information("操作 {Action} 用户 {UserId} 目标 {TargetId}", ...)`
8. **第三方包兼容性** `[core]` — 安装新包后立即 `dotnet build` 验证，查看 changelog 确认 breaking changes
9. **构建验证** `[core]` — 确认 `dotnet build` 零错误
10. **API 文档** `[standard]` — 使用 Scalar 生成交互式 API 文档（不用 Swagger UI）：
    - 安装 `Scalar.AspNetCore`，配置 `app.MapScalarApiReference()`
    - 确保所有 Endpoint 有 `[EndpointSummary]` 和 `[EndpointDescription]`
    - 验证 `/scalar` 页面可访问，所有端点可交互测试
11. **数据库迁移** `[standard]` — Schema 变更时：
    - 新增列必须 nullable 或有默认值（按架构师迁移策略）
    - 运行 migration 后验证旧数据不丢失
    - 记录迁移脚本到 `docs/design/migrations/`
12. **健康检查端点** `[deep]` — 实现 `/health` 返回数据库连接 + 依赖状态
13. **种子数据** `[standard]` — 提供开发/演示用的初始数据脚本，确保空数据库首次运行正常














### 前端开发（后做）

10. **定义类型** `[core]` — 与后端 DTO 逐字段对照
    - 枚举值使用常量，不硬编码数字
    - nullable 字段明确标注 `T | undefined`
11. **创建 Hook** `[core]` — TanStack Query 封装
    - Toast 通知在 hook 层统一处理，页面不重复
    - GET 请求配置重试策略（如架构师有定义）
12. **实现状态管理** `[standard]` — 按架构师设计实现：
    - Server State 用 TanStack Query（缓存 + 自动失效 + 后台刷新）
    - Client State 用 Zustand（UI 状态、用户偏好）
    - 乐观更新：点赞/收藏/关注等高频操作使用 `useMutation` + `onMutate` 实现
13. **创建组件和页面** `[core]` — 如有 HTML 原型图，按原型图 1:1 还原
    - ✅ 对照 `checklists.json` 中 `frontend` + `shared`（当前角色适用项）逐项检查
14. **错误处理** `[core]` — ErrorBoundary 组件 + API 错误 Toast
15. **对接 API** `[core]`














### 测试

16. **后端测试** `[core]` — Service 层核心方法必须有单元测试
    - 正常路径 + 边界条件 + 异常路径
    - 删除操作测试级联清理
17. **前端测试** `[standard]` — 核心 Hook 和工具函数必须有测试
    - formatCount / formatRelativeTime 等工具函数
    - 复杂 Hook 的状态变化














### 增量交付

大功能拆分为可独立验证的小步骤，每步确保 `dotnet build` 通过 + 页面可访问：

1. 后端实体 + DTO + Service → `dotnet build` 通过
2. 后端 Endpoint + 认证 → API 可调用
3. 前端类型 + Hook → `npx tsc --noEmit` 通过
4. 前端页面 + 对接 → 页面可访问














### 开发完成前自测（⚠️ 硬门禁 — 全部通过才能流转）

18. **自测清单**（任何一项未通过 → **禁止流转到 UI 审查**，必须先修复）：
    - [ ] 后端 `dotnet build` 零错误
    - [ ] 前端 `npx tsc --noEmit` 零错误
    - [ ] 后端 API 全部可调用（Scalar 验证）
    - [ ] 前端页面全部可访问（无 console error）
    - [ ] 暗色模式切换无白块/不可读
    - [ ] 空数据状态显示正常（不是白屏或报错）
    - [ ] 表单提交 → 列表刷新 → 数据一致
    - [ ] 删除操作后相关计数器同步减少
    - [ ] PM 负面场景清单逐条验证（对照 PM 步骤 6 的「不应该」列表）
    - [ ] 关键操作有结构化日志输出

19. **运行快速扫描**：

// turbo
```powershell
pwsh forge/scripts/gate.ps1 -ScanOnly
```














### 后端

- 每模块一个 `{Module}Endpoints.cs`
- cursor-based 分页
- SqlSugarCore 链式查询
- null 条件运算符替代 null-forgiving (`!`)
- 同步方法中不调用异步操作














### 前端

- 页面文件不超过 300 行，超出则拆分子组件
- 桩文件必须至少导出一个符号（避免 TS2306）
- `import type` 仅用于纯类型导入；运行时枚举/对象/常量用 `import`
- `Record<EnumType, T>` 必须覆盖所有枚举成员，新增枚举值后全量搜索 Record 定义
- 使用 `router.push()` 而非 `window.history.back()`
- 不重复实现已有 Hook（如 debounce）














### 开发完成前自测

18. **自测清单**（提交给 UI 审查前逐项确认）：
    - [ ] 后端 API 全部可调用（Scalar/Postman 验证）
    - [ ] 前端页面全部可访问（无 console error）
    - [ ] 暗色模式切换无白块/不可读
    - [ ] 空数据状态显示正常
    - [ ] 表单提交 → 列表刷新 → 数据一致
    - [ ] 删除操作后相关计数器同步减少
    - [ ] 关键操作有结构化日志输出

19. **运行快速扫描**：

// turbo
```powershell
pwsh forge/scripts/gate.ps1 -ScanOnly
```
















### 开发完成后

11. **运行快速扫描**：

// turbo
```powershell
pwsh forge/scripts/gate.ps1 -ScanOnly
```

























### 0. 读取历史教训

读取 `.windsurf/workflows/lessons.md` 中的「开发者注意事项」章节，在编码过程中主动规避历史高频问题（暗色模式遗漏、数字未格式化、级联删除遗漏、null-forgiving 滥用等）。

