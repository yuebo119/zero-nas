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

- [ ] `dotnet build` + `npx tsc --noEmit` + `tsc --noUnusedLocals --noUnusedParameters` 零错误（预存 TS 错误需标注为 `tech-debt`，不阻塞流转，但须记录到 reviews）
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


