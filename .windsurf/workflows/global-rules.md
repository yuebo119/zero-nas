---
description: 项目技术规范，所有项目必须遵守
version: 2.1.0
---

# 项目技术规范

> 行为规则见 `.windsurfrules`，编码规范见 `dev-implement.md`，API 契约见 `arch-spike.md`，提交格式见 `go.md`。

## 1. 默认技术栈（以项目实际为准，所有依赖用最新稳定版）

- **前端**：Next.js App Router + TypeScript + Tailwind CSS v4 + shadcn/ui + Zustand + TanStack Query + Lucide React + clsx + Vitest + Playwright + ESLint
- **后端**：ASP.NET Core Minimal API + C#(.NET 最新 LTS) + SqlSugarCore + JWT Bearer + BCrypt.Net-Next + Serilog + Scalar/OpenAPI + xUnit + Coverlet
- **数据库**：SQLite（开发）/ PostgreSQL（生产）
- **结构**：`web/` | `server/{项目名}.Api/` | `server/{项目名}.Tests/` | `tests/e2e/` | `docs/`

## 2. 安全规范

- 输入前后端**双重校验**，SQL 必须参数化
- API 必须认证+授权，公开接口显式 `[AllowAnonymous]`
- CORS 生产**禁止 `*`**，敏感数据禁入日志和响应

## 3. 环境变量

- `.env.example` 入 Git（模板），前端公开变量用 `NEXT_PUBLIC_` 前缀
- 后端用 `IConfiguration`，禁止 `Environment.GetEnvironmentVariable`

## 4. 测试

- 后端核心覆盖率 ≥80%，前端关键交互必须 E2E
- 命名：`被测方法_场景_预期结果`，Bug 修复必附回归测试，红灯不合并

## 5. 日志

| 级别 | 用途 | 生产输出 |
| --- | --- | --- |
| Error | 需人工介入 | ✅ |
| Warning | 可自动恢复 | ✅ |
| Information | 关键业务事件 | ✅（最低级别） |
| Debug | 调试信息 | ❌ |

## 6. 命名约定

前端 `camelCase` · 后端 `PascalCase` · 数据库 `snake_case` · API JSON `camelCase`

## 7. Git 分支

`master`（可发布）· `feat/xxx`（功能）· `fix/xxx`（修复）
