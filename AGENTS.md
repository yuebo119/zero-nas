# Zero-NAS 开发说明（唯一常驻指令）

## 语言

对话、注释、文档、提交说明用简体中文；代码标识符与第三方 API 名保持英文。

## 先读代码，再做最小改动

- 改行为前先读目标文件与相邻测试；能在现有模块内解决就不新增抽象。
- 只改与目标相关的文件；无关问题单独记录，不顺手修。
- 不确定就问；不要凭记忆引用 API、包版本或路径。

## 验证（提交前必须跑）

- 后端：`dotnet test backend/src/Nexus.slnx --filter 'FullyQualifiedName~<目标>'`
- 后端全量：`dotnet test backend/src/Nexus.slnx`
- 前端：`cd frontend && npm run verify`
- 一键：`.\test-all.ps1`
- 验证失败就停下报告，不带病提交。

## 已机械化的规则（不要在此重复，也不要靠记忆遵守）

- 统一响应与错误码：`ApiResponse<T>`、`ErrorCodes`；契约测试在 `backend/tests/Nexus.Tests.Unit/Architecture/`。
- `async void`、`.Result/.Wait()`、字符串插值日志、`ProcessStartInfo.Arguments`、路由前缀：由 `SourceConventionTests` 扫描源码。
- i18n 中英键一致：`frontend/scripts/check-i18n-keys.js`，入口 `npm run check:i18n`。
- 新增约定时：先写测试或 lint，再删掉对应说明文字。

## 领域不变量（代码看不出取舍时看这里）

- 文件是真实文件：数据库只存元数据，删除进系统回收站，路径必须限制在用户根目录内。
- 所有 AI 推理本地完成；模型不可用时功能降级，不阻塞主流程。
- 三套主题共享同一套组件，不按主题复制页面。

## 文档

- 产品与架构：`README.md`、`docs/02-设计方案文档.md`
- 运维与许可：`docs/07-部署运维文档.md`
- 历史规格与批次记录只作参考；与代码冲突时以代码和测试为准。
