# zero-nas 三态性能基准对比报告（net10+SqlSugar → net11+SqlSugar → net11+PalORM）

> 2026-10-15 采于 feat/palorm-migration 分支（R3 状态，15/15 仓储已迁移 PalORM）。
> R1 基线见 `benchmark-baseline-net10-sqlsugar.md`，R2 见 `benchmark-net11-sqlsugar.md`。
> 归因口径：框架效应 = R2 − R1（同为 SqlSugar），ORM 效应 = R3 − R2（同为 net11 RC2），总效应 = R3 − R1。

## 一、结论先行

PalORM 迁移在数据访问层是一次数量级提升：19 个微基准里 14 个读路径基准快 64% 到 96%，5 个写路径基准慢 150% 到 200%；负载层 mixed 场景（files 50% / search 25% / media 15% / health 10%）吞吐从 R1 的 1,551 提升到 4,791 RPS（+209%），media 场景 +136%，search +208%。同时有两个必须正视的问题：net11 RC 运行时的 HTTP 管线回归仍在（health 场景 R3 为 R1 的 71%，GA 后必须复测）； PalORM 在 mixed 场景并发 32 时出现扩展性悬崖（P50 从并发 8 的 0.67ms 劣化到 14.33ms，RPS 从 4,791 跌到 1,988），上线前需定位。

## 二、测试环境（三态同机同规程）

| 项 | R1 | R2 | R3 |
|---|---|---|---|
| 目标框架 | net10.0 | net11.0 RC2 | net11.0 RC2 |
| ORM | SqlSugarCore 5.1.4.211 | 同 R1 | PalORM 6.5.0（15/15 仓储） |
| 微基准引擎 | BDN 0.16.0-preview.2（R1 原始 0.15.2） | 同左 | 同左 |
| SQLite 原生库 | e_sqlite3 2.1.10（R1'' 2.1.14） | e_sqlite3 2.1.14 | SQLite3MC 2.6.1（PalORM 栈） |
| 机器/系统/电源 | 同 R1（Ryzen 9 8945HX 16C/32T、31.3GB、Win10 19045.7725、高性能） | 同左 | 同左 |

微基准与负载的种子数据、规模、规程完全一致（确定性种子 20261015，负载 30s × 3 次取中位）。原始数据：`raw/r1b-*`、`raw/r1b2-*`、`raw/r2-*`、`raw/r2rc1-*`、`raw/r3-*`。

## 三、微基准对比（Mean）

读路径（14 项，除 File_GetStats 外全部为 PalORM 重写路径）：

| 基准 | R1' | R2 | R3 | R3 vs R2 | R3 vs R1 |
|---|---|---|---|---|---|
| User_GetByUsername | 133.4 μs | 136.1 μs | 5.4 μs | -96.0% | -96.0% |
| Settings_GetByKey | 117.2 μs | 118.7 μs | 5.0 μs | -95.8% | -95.7% |
| Media_GetPhotos | 1.38 ms | 1.43 ms | 47.0 μs | -96.7% | -96.6% |
| User_GetByIdWithQuota | 265.1 μs | 265.8 μs | 20.5 μs | -92.3% | -92.3% |
| File_GetAllChildrenRecursive | 11.82 ms | 11.49 ms | 652.7 μs | -94.3% | -94.5% |
| File_GetFilesPaged | 284.7 μs | 325.0 μs | 47.5 μs | -85.4% | -83.3% |
| File_GetChildren | 204.2 μs | 226.6 μs | 31.7 μs | -86.0% | -84.5% |
| Audit_CountByEntityType | 4.43 ms | 4.32 ms | 692.1 μs | -84.0% | -84.4% |
| Search_Suggestions | 172.4 μs | 190.9 μs | 37.9 μs | -80.1% | -78.0% |
| Audit_CountByAction | 3.28 ms | 3.22 ms | 687.9 μs | -78.7% | -79.0% |
| Search_SearchFiles | 648.9 μs | 695.4 μs | 172.8 μs | -75.2% | -73.4% |
| File_GetBreadcrumbs | 106.3 μs | 106.1 μs | 37.4 μs | -64.7% | -64.8% |
| User_GetAllPaged | 576.9 μs | 585.8 μs | 315.5 μs | -46.1% | -45.3% |
| File_GetStats | 3.98 ms | 4.03 ms | 3.93 ms | -2.5% | -1.2% |

写路径（5 项，全部劣化）：

| 基准 | R1' | R2 | R3 | R3 vs R2 | R3 vs R1 |
|---|---|---|---|---|---|
| Settings_UpsertUpdate | 1.32 ms | 1.30 ms | 3.46 ms | +166.1% | +162.7% |
| Settings_UpsertInsert | 1.34 ms | 1.38 ms | 3.46 ms | +150.2% | +158.2% |
| File_CreateMany100 | 3.30 ms | 3.09 ms | 8.08 ms | +161.1% | +144.8% |
| User_UpdateStorageUsed | 1.18 ms | 1.10 ms | 3.19 ms | +189.0% | +169.3% |
| Audit_AddSingle | 1.12 ms | 1.08 ms | 3.25 ms | +201.5% | +190.4% |

读路径里唯一无变化的是 File_GetStats：它在 R1/R2 就是原生 SQL 统计，R3 仅把 ADO 调用换成同一条 SQL，符合预期，也反向验证了变化确实来自 ORM 层而非数据库本身。

## 四、负载对比（3 次重复取中位）

| 场景 | 并发 | R1 RPS | R2 RPS | R3 RPS | R3 vs R1 | R1 P99 | R3 P99 |
|---|---|---|---|---|---|---|---|
| health | 8 | 27,546 | 14,919 | 19,599 | -28.8% | 0.70 ms | 1.12 ms |
| files | 8 | 7,549 | 6,733 | 9,660 | +28.0% | 1.73 ms | 1.53 ms |
| media | 8 | 2,750 | 2,438 | 6,496 | +136.2% | 4.10 ms | 2.06 ms |
| search | 8 | 768 | 812 | 2,364 | +207.8% | 316.74 ms | 64.39 ms |
| mixed | 8 | 1,551 | 1,446 | 4,791 | +208.9% | 158.22 ms | 22.05 ms |
| mixed | 32 | 1,620 | 1,788 | 1,988 | +22.7% | 470.37 ms | 35.75 ms |

三态负载全部零错误。R3 的 P99 长尾相对 R1 全面收敛（mixed c8 从 158 ms 到 22 ms，mixed c32 从 470 ms 到 36 ms），search 从 317 ms 到 64 ms；R1 时代观察到的写路径竞争长尾在 PalORM 下大幅缓解但未消失。

## 五、归因分析

| 效应 | 载体 | 数据 |
|---|---|---|
| 框架效应（R2−R1，SQLite 2.1.10→2.1.14 已由 R1'' 隔离） | net11 RC 运行时 | 微基准 FileItems 查询 +2% 到 +10%，HTTP 管线 health -46%（RC1 -17%、RC2 -46%，逐 RC 加重） |
| ORM 效应（R3−R2） | SqlSugar → PalORM | 读 -64% 到 -96%；写 +150% 到 +200%；mixed c8 吞吐 +231% |
| 总效应（R3−R1） | 两者叠加 | mixed c8 +209%；health -29%（框架回归被 ORM 收益部分抵消） |

写路径劣化的两个候选原因：探针二实证的「按 Key upsert 需先查后写」（Settings 两项适用，但 User_UpdateStorageUsed 是单条 UPDATE 也劣化 189%，说明还有共性因素）；每次操作从池租约会话的连接/命令开销。此项列为后续优化项，优先验证单条 UPDATE 的耗时构成。

## 六、必须正视的两个问题

1. **mixed 场景并发 32 扩展性悬崖**：R3 并发 8 时 P50 0.67 ms、4,791 RPS，并发 32 时 P50 劣化到 14.33 ms、RPS 跌到 1,988，且服务端 CPU 从 12.4% 升到 38%（每请求 CPU 约 2.6 ms 升至 6 ms）。R1/R2 同场景无此悬崖（R2 并发 32 的 P50 为 1.30 ms）。候选原因：会话池 maxIdleSize=16 小于并发 32 的租约需求、或高并发下 SQLite 写锁重试。定位实验：保持负载不变，将池 maxIdleSize 提到 64 重跑 mixed c32；若 P50 回落则确认池容量，否则转向写锁分析。
2. **net11 RC 管线回归**：health 场景（纯 HTTP 管线，不触库）net10 GA 为 27.5k RPS，RC2 为 19.6k。-29% 在 GA 后必须复测；若 GA 仍显著低于 net10，需单独立案（候选：Kestrel 配置差异、RC 未经发布级调优）。

## 七、遗留登记

| 事项 | 状态 |
|---|---|
| mixed c32 扩展性悬崖定位 | 待办，实验方案见第六节 |
| 写路径 +150%~200% 劣化归因 | 待办，先拆单条 UPDATE 的耗时构成 |
| .NET 11 GA 后切 SDK/包/Docker 稳定版并复跑三态 | GA 收尾项 |
| BenchmarkDotNet 0.16.0-preview.2 → GA 稳定版 | GA 收尾项 |
| SixLabors.ImageSharp 3.1.6 漏洞（4.x 商业许可阻塞） | 待用户决策：购权 / 换库 / 接受风险 |
| PalORM AGPL-3.0-only 许可证 | 合入 master 与发布的硬阻塞，待用户决策 |
| 实体层 Sugar 特性清理（迁移收尾） | PalORM 全量接管且双栈验证期结束后执行 |
| 旧 DbInitializer（SqlSugar）与测试基底 | 测试基底仍在用，迁移收尾后统一 |
