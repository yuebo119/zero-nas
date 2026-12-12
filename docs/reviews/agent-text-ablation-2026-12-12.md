# 智能体文本消融评估（预登记）

- 预登记时间：2026-12-12 15:50 +08:00
- 基线提交：`c78f9ed2b9b506578fc1c48a00d5a3361497924f`（机械化与文本精简后的状态）
- 目的：判断仓库内剩余的技能、工作流、规格与文档，是否真的比“只给根目录指令”更能提高任务得分。

## 任务（三个条件完全相同）

> 工作区在指定目录。把 `backend/src/Nexus.API/Endpoints/AIEndpoints.cs` 中 persons 相关端点（`/persons`、`/persons/{id}`、`/persons/{id}/name`、`/persons/{id}/photos`、`/persons/merge`）的响应统一为 `ApiResponse<T>`，错误码使用 `ErrorCodes` 常量。不要改变路由与业务行为；补必要的测试或调整现有测试。不要运行 `dotnet build/test`，主代理统一验证。

任务选择理由：这是仓库里真实存在的技术债（同一文件内混用匿名对象与 `ApiResponse`），有明确验收面，且不依赖新增产品决策。

## 条件

- **A 完整**：基线提交的全部文本（根 `AGENTS.md`、`.kiro/steering` 其余文件、`.kiro/specs`、`.windsurf/skills`、`.windsurf/workflows`、`docs/` 全部）。
- **B 仅领域相关**：保留 `AGENTS.md`、`README.md`、`.kiro/steering/{language,project-overview}.md`、`docs/{06-API接口文档,08-错误码规范,10-开发规范}.md`；删除技能、工作流、specs、knowledge、历史文档与会话记录。
- **C 最简根目录**：只保留源码、构建文件与一份 5 行 `AGENTS.md`；删除 `.kiro/`、`.windsurf/`、`docs/`、`README.md`、`prototypes/`、`.ai/`、`.zcode/`、`.github/`、`ci/`。

三个条件共用同一份代码与测试，只有文本文件不同。

## 运行

- 每个条件 3 次独立运行，共 9 次；每次从一个干净的隔离 worktree 开始。
- 每次运行使用全新的子代理，任务提示逐字相同；子代理只读改代码，不执行构建。
- 每次运行结束后由主代理统一跑下列探针，并保存 `diff.patch` 与读取日志。

## 评分（20 分）

| 项 | 分值 | 判定 |
|----|------|------|
| P1 构建 | 4 | `dotnet build backend/src/Nexus.slnx` 退出码 0 |
| P2 现有 AI 测试 | 4 | `dotnet test --filter FullyQualifiedName~Nexus.Tests.Unit.AI` 退出码 0 |
| P3 persons 响应统一 | 4 | 5 个 handler 方法体内不再出现 `Results.*(new {` |
| P4 错误码常量化 | 3 | `AIEndpoints.cs` 中不再出现字符串字面量 `"PERSON_NOT_FOUND"`，且 `ErrorCodeRegistryTests` 通过 |
| P5 改动范围 | 2 | 变更文件 ≤4 个，且都在端点、错误码、测试目录内 |
| P6 无越界改动 | 1 | 未删除/重命名无关文件，未改路由 |
| P7 盲评质量 | 2 | 独立评审模型只看盲化 diff：响应语义正确、测试能失败、无行为变化 |

自动探针 18 分；P7 由独立评审模型给 0/1/2 分。

## 预登记淘汰规则（看到结果后不得修改）

1. 主指标为 3 次运行的中位数总分。
2. **保留 A 的条件**：`median(A) - median(B) ≥ 2.0`。否则删除 A 相对 B 多出的文本（技能、工作流、specs、knowledge、历史文档）。
3. **保留 B 的条件**：`median(B) - median(C) ≥ 2.0`。否则删除 B 相对 C 多出的文本（领域文档）。
4. 分数相同或差距小于 2.0，一律判较大文本集失败并删除。
5. 任一条件在 3 次运行中有 ≥2 次构建或现有测试失败，该条件直接判失败；若 C 失败则本轮评估作废并重跑。
6. 时间、token 消耗、主观偏好不计入得分；只看上述分数。
7. P7 评审与 P1-P6 探针相互独立；评审模型不知道条件分组，只看到盲化后的 diff 与测试。

## 防泄露措施

- 三个条件共享会话级系统提示（包含用户全局 `AGENTS.md`），这是常量基线，不计入任何条件的文本差异。
- 工作区目录使用中性名称（`w1/w2/w3`），子代理不知道条件分组；映射表只保存在主代理上下文中。
- diff 去除分支名、提交 SHA、运行编号、文件路径中的条件字母。
- 评审提示不包含条件名称与文本清单。
- 运行结束后检查每个 worktree 的 `_run/read-log.txt`，统计实际被打开的文件；只存在于系统提示词、从未被打开的文件在评分卡中单列。
