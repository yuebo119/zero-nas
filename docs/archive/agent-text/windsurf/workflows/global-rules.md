# 项目技术栈与验证入口

技术栈以 `backend/src/*/*.csproj`、`frontend/package.json`、`backend/.editorconfig` 为准，本文件不写版本号，避免随升级漂移。

- 后端：ASP.NET Core Minimal API、PalORM + SQLite、Serilog、Hangfire、SignalR。
- 前端：Next.js App Router、React、TypeScript、Tailwind、Zustand、TanStack Query。
- 数据库只有 SQLite；PostgreSQL 适配已放弃，不要再按双数据库设计。
- 结构是 `backend/` + `frontend/`，不是 `web/` + `server/`。

## 仍然需要人工判断的安全项

- 输入前后端双重校验；SQL 一律参数化（PalORM 的 `FormattableString` 已从编译期挡住拼接）。
- API 默认要求认证授权，公开端点必须显式标注。
- CORS 生产环境禁止 `*`；敏感数据禁止进入日志与响应。
- 依赖用最新稳定版；必须降级或使用预览版时在项目文件里注释原因。

## 验证

- 一键：`.\test-all.ps1`
- 后端：`dotnet test backend/src/Nexus.slnx`
- 前端：`cd frontend && npm run verify`
- 统一响应、错误码、源码禁令、i18n 键一致性都已由测试或脚本强制，见根目录 `AGENTS.md`。
