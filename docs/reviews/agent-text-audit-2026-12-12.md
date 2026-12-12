# 智能体文本审计与消融评估

- 日期：2026-12-12
- 评估基线：`c78f9ed`（机械化与首轮精简后）
- 预登记协议：`docs/reviews/agent-text-ablation-2026-12-12.md`

## 结论

1. 仓库原有的智能体指令面约 1.1 MB（不含 764 KB 会话记录）。其中大部分是代码、类型、测试的重复副本，或从未被任何一次运行打开。
2. 可机械化的部分已经落成 9 个约定测试和前端 `verify`：统一响应、错误码注册表、`async void`、`.Result/.Wait()`、插值日志、`ProcessStartInfo.Arguments`、路由前缀、i18n 键一致性。对应说明文字已删除或退役。
3. 9 次盲法消融运行的中位数：完整文本 A=17、仅领域文档 B=17、最简根指令 C=17。较大文本集没有达到预登记的 +2 分阈值，因此 A、B 相对 C 多出的文本全部移出智能体加载面。
4. 9 次运行中唯一被主动打开的指令文件是 `AGENTS.md`（3 次）；13 个技能、10 个工作流、40 份 spec、71 份 knowledge、298 份 docs 均未被打开。真正被反复阅读的是 `backend/tests/Nexus.Tests.Unit/Architecture/` 下的契约测试。
5. 根目录 `AGENTS.md` 现在为 356 字节；退役文本进入 `docs/archive/agent-text/`（142 个文件，869 KB），可用 `git mv` 恢复，但恢复时必须附带一条能失败的测试或 lint。

## 1. 盘点与分类

### 1.1 体量

| 组 | 文件数 | 字节 | 加载方式 | 处置 |
|----|--------|------|----------|------|
| `.kiro/steering`（含 knowledge） | 83 | 145,158 | always / fileMatch / 按需 | 全部退役 |
| `.kiro/specs` | 40 | 537,128 | 按需 | 退役 |
| `.windsurf/skills` | 13 | 118,777 | 按需 | 退役 |
| `.windsurf/workflows` + `.windsurfrules` | 11 | 57,969 | 手动 / 根规则 | 退役 |
| `docs/01-11` | 13 | 283,638 | 参考 | 精简到 178,998 |
| `docs/sessions` | 265 | 761,209 | 历史记录 | 保留，不作为指令 |
| `README.md` | 1 | 15,070 | 人类文档 | 保留，修正过期事实 |
| `AGENTS.md` | 1 | 356 | 常驻 | 新建，最小化 |

### 1.2 三分类

| 类别 | 内容 | 处置 |
|------|------|------|
| 重复代码或类型 | steering 里的响应示例、表结构、路径转换、Serilog 配置、组件模板；`docs/08` 手工错误码表；`docs/06` 手工接口清单；`docs/10` 命名与代码样例；README 的测试数与版本号 | 删除或改为指向代码/运行时 |
| 可强制 | 统一响应、错误码注册表、`async void`、`.Result/.Wait()`、插值日志、`ProcessStartInfo.Arguments`、路由前缀、i18n 键一致 | 写成测试或脚本，删除说明 |
| 不可再约简 | 日志级别取舍、审查优先级、性能告警阈值、主题设计、产品不变量 | 保留极简版本，移出常驻上下文 |

## 2. 机械化落地

| 原文字规则 | 新载体 |
|------------|--------|
| 统一响应格式、分页字段 | `ApiContractTests` 序列化断言；`ApiResponse<T>` 类型 |
| 错误码必须用常量、文档与代码一致 | `ErrorCodeRegistryTests`；`LegacyErrorCodes.txt` 存量基线只减不增；删除 `docs/08` 手工表 |
| 禁止 `async void`、`.Result`、`.Wait()` | `SourceConventionTests` |
| 日志必须结构化 | `SourceConventionTests` 扫描插值日志 |
| 进程参数必须用 `ArgumentList` | `SourceConventionTests`；修正 DockerEndpoints 3 处 |
| 业务路由统一 `/api/v1` | `SourceConventionTests` 扫描 `MapGroup` |
| i18n 中英键一致 | `frontend/scripts/check-i18n-keys.js`，接入 `npm run verify` 与 `test-all.ps1` |
| 异常过滤器返回统一信封 | `GlobalExceptionFilter` 改用 `ApiResponse`；补齐 4 个通用错误码的中英文 resx |
| 防止退役文本被同步脚本或 hook 带回 | `AgentInstructionSurfaceTests`：`AGENTS.md` ≤40 行；禁止 `.windsurf/skills`、`.windsurf/workflows`、`.kiro/specs`、`.kiro/steering`、`.windsurfrules` 重新出现 |

顺带修复的代码缺陷：

- `GlobalExceptionFilter` 原来返回 `{ error, message }` 匿名对象，前端拦截器无法按 `success/error.code` 解析。
- `DockerEndpoints` 有 3 处 `ProcessStartInfo.Arguments` 字符串拼接，已改 `ArgumentList`。
- `ErrorCodes` 新增 4 个通用码后缺少本地化条目，已补齐 resx 与期望映射。

验证结果：`dotnet test backend/src/Nexus.slnx` 共 2678 个用例通过（85 + 2287 + 306）；`npm run verify` 通过（i18n、tsc、oxlint）。

## 3. 消融评估

任务：把 `AIEndpoints.cs` 中 persons 五个端点的响应统一为 `ApiResponse<T>`，错误码改用 `ErrorCodes` 常量，不改路由与业务行为，补测试。

| 运行 | 条件 | 自动分（P1-P6） | 盲评 P7 | 总分 | 改动文件 |
|------|------|-----------------|---------|------|----------|
| w1-r1 | A 完整 | 16 | 1 | 17 | 5 |
| w1-r2 | A 完整 | 13 | 1 | 14 | 4 |
| w1-r3 | A 完整 | 16 | 2 | 18 | 5 |
| w2-r1 | B 领域 | 18 | 2 | 20 | 4 |
| w2-r2 | B 领域 | 16 | 1 | 17 | 7 |
| w2-r3 | B 领域 | 15 | 1 | 16 | 3 |
| w3-r1 | C 最简 | 16 | 1 | 17 | 8 |
| w3-r2 | C 最简 | 18 | 0 | 18 | 4 |
| w3-r3 | C 最简 | 13 | 2 | 15 | 4 |

中位数：A=17，B=17，C=17。预登记规则要求 `median(A) - median(B) ≥ 2` 才保留 A，`median(B) - median(C) ≥ 2` 才保留 B；两条都不成立，判定 A、B 的额外文本失败。

仪器问题与处理：

- w2 第 1 次曾因代理会话存储 `database is locked` 中止，该次不计分；清空工作区后单独重跑。
- `ErrorCodeRegistryTests` 在 git worktree 里把 `.git` 文件误判为非仓库，向上走到主仓库读取基线，导致 P4 误报。该次改用直接探针裁定，并把 `RepoPaths` 修成同时识别 `.git` 目录与文件；评分卡同时列出原始探针与裁定值。
- 盲评中 r08 认为集成测试缺类型、会编译失败，但同一补丁的构建探针为 0 错误。P7 按预登记保留评审意见，不改自动分；该分歧不影响中位数结论。

## 4. 读取审计与评分卡

9 次运行的读取日志聚合后，指令类文件只出现 `AGENTS.md`：

| 文件组 | 运行中被打开次数 |
|--------|------------------|
| `AGENTS.md` | 3 / 9 |
| `README.md` | 0 |
| `docs/06`、`docs/08`、`docs/10` | 0 |
| `.windsurf/skills`（13 个） | 0 |
| `.windsurf/workflows`（10 个） | 0 |
| `.kiro/specs`（40 个） | 0 |
| `.kiro/steering/knowledge`（71 个） | 0 |
| `docs/` 其余 Markdown（298 个） | 0 |

被反复打开的是代码与测试：`AIEndpoints.cs`、`CommonDTOs.cs`、`ErrorCodes.cs`、`ApiContractTests.cs`、`ErrorCodeRegistryTests.cs`、`LegacyErrorCodes.txt`、既有端点测试。它们没有占用常驻上下文，却在 9 次运行里持续提供约束。

额外文本的帮助与损害：

- 没有可测量的帮助。B 的领域文档一次也没有被打开，B 的高分来自改动范围选择，不是文档。
- A 的完整文本伴随更多的改动文件（5、4、5），在 ≤4 文件的范围项上吃亏；C 的最简文本反而出现 4 文件与 8 文件两种结果，说明范围主要由任务理解和运气决定。
- 如果被读到，旧文本会造成实际损害：`global-rules.md` 写 SqlSugar + PostgreSQL + `web/server`，与仓库的 PalORM + SQLite + `backend/frontend` 冲突；`docs/08` 的错误码表与 `ErrorCodes.cs` 大量不一致；`docs/06` 把 SignalR 地址写成 `/hub`，实际是 `/hubs/*`。

## 5. 最终状态

| 项 | 状态 |
|----|------|
| 常驻指令 | `AGENTS.md`，356 字节：语言、最小改动、验证命令、先测试后文字 |
| 退役指令 | `docs/archive/agent-text/`，142 个文件，869 KB，含 skills、workflows、specs、knowledge、windsurfrules、知识导入 hooks |
| 早期退役的 steering | `docs/archive/steering/`，11 个文件，42 KB |
| 人类文档 | `README.md`、`docs/` 保留，修正了过期版本、测试数、错误码与 API 说明；不自动进入上下文 |
| 历史记录 | `docs/sessions/` 保留，只由会话记录 hook 写入，不作为指令 |
| 机械化载体 | `backend/tests/Nexus.Tests.Unit/Architecture/`、`frontend/scripts/check-i18n-keys.js`、`test-all.ps1` |

## 6. 限制

- 只测了一个后端重构任务，不能证明所有文档在所有任务上都没有价值。
- 每个条件 3 次运行，样本小；A 与 B 的中位数相同，但个体波动为 14 到 20，单次结果不足以裁决。
- 三个条件都共享用户全局 `AGENTS.md` 与会话级系统提示，这部分是常量，不在本次比较范围内。
- 盲评由一个评审模型完成，P7 只占 2 分；结论主要由自动探针支撑。
- P4 的 worktree 仪器故障已修复，但 r1 三次运行使用直接探针裁定，和后续运行的口径略有差异。

未来新增约定时，先写一个能失败的测试或 lint；确实无法机械化的判断，才写进 `AGENTS.md` 或对应人类文档，并保持在一屏以内。
