# 已退役的 steering 文件

这些文件原先位于 `.kiro/steering/`，会按 fileMatch 自动进入智能体上下文。2026-12-12 的文本审计把它们移出指令面，原因是内容已被代码、类型、测试或 `AGENTS.md` 替代；原文保留在此备查。

| 文件 | 退役原因 | 替代载体 |
|------|----------|----------|
| `api-design.md` | 响应示例、路由表、接口清单与代码重复且已漂移 | `ApiResponse<T>`、`ApiContractTests`、`docs/06`、`SourceConventionTests` |
| `backend-dotnet.md` | 代码骨架与命名示例是训练数据常识；async/日志规则可扫描 | `SourceConventionTests`、`docs/10` |
| `database.md` | 表结构、索引、PalORM 用法与实体/仓储代码重复 | `backend/src/Nexus.Core/Entities`、`backend/src/Nexus.Infrastructure/Data`、schema 契约测试 |
| `error-handling.md` | 错误码表与真实注册表漂移严重 | `ErrorCodes.cs`、`ErrorCodeRegistryTests`、`docs/08` |
| `file-operations.md` | 路径转换、回收站、流式复制代码与实现重复 | `PathHelper`、`IRecycledStorage`、`StreamingService` 及其测试 |
| `frontend-react.md` | 目录树、组件模板、版本号与 package.json 重复且过期 | `frontend/package.json`、`frontend/src`、`npm run verify` |
| `git-workflow.md` | 与 `docs/10` 重复 | `docs/10-开发规范.md` |
| `logging.md` | JSON 样例与 Serilog 配置代码重复 | `docs/09`、`Program.cs` 日志配置 |
| `testing.md` | 测试示例与现有测试重复 | `docs/04`、`backend/tests`、`frontend/src/__tests__` |
| `theme-system.md` | 主题色值与 CSS 变量重复 | 主题 CSS、`prototypes/`、`themeStore` |

新增规则时先写测试或 lint；确实无法机械化的判断写进根目录 `AGENTS.md` 或对应 `docs/` 的极简说明，不要恢复按文件自动加载的长文。
