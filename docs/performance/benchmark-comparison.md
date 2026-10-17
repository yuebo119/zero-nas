# zero-nas 三态性能基准对比报告（net10+SqlSugar → net11+SqlSugar → net11+PalORM）

> 2026-10-15 采于 feat/palorm-migration 分支（R3 状态，15/15 仓储已迁移 PalORM）。
> R1 基线见 `benchmark-baseline-net10-sqlsugar.md`，R2 见 `benchmark-net11-sqlsugar.md`。
> 归因口径：框架效应 = R2 − R1（同为 SqlSugar），ORM 效应 = R3 − R2（同为 net11 RC2），总效应 = R3 − R1。

## 一、结论先行

PalORM 迁移在数据访问层是一次数量级提升：19 个微基准里 14 个读路径基准快 64% 到 96%；写路径经基准 harness 修复（迭代内预热会话池，消除 PalORM 一次性连接初始化被 BDN 摊销的假象）后复测，4 项比 SqlSugar 快 4.7 到 11 倍（Settings upsert 165-169 μs 对 1.30-1.38 ms，User UPDATE 99 μs 对 1.10 ms，Audit INSERT 232 μs 对 1.08 ms），仅批量插入 100 行慢 72%（5.3 ms 对 3.1 ms，探针九实证为 PalORM 插入路径固有差距，多行 VALUES 无法改善）。负载层 mixed 场景吞吐从 R1 的 1,551 提升到 4,791 RPS（+209%），media 场景 +136%，search +208%。mixed c32 扩展性悬崖已定位并修复：根因是 SQLite 在 Windows 高连接数下的并发天花板（原生 ADO 对照实验复现，非 ORM 缺陷），用请求并发闸门（默认 16）把过载行为从延迟劣化变为有界排队，c32 吞吐 1,988 提升到约 4,900 RPS、P50 从 14.3 ms 降到 4.0 ms、零错误。剩余必须正视的问题：net11 RC 运行时的 HTTP 管线回归（health 场景 R3 为 R1 的 71%，GA 后必须复测）。

## 二、测试环境（三态同机同规程）

| 项 | R1 | R2 | R3 |
|---|---|---|---|
| 目标框架 | net10.0 | net11.0 RC2 | net11.0 RC2 |
| ORM | SqlSugarCore 5.1.4.211 | 同 R1 | PalORM 6.5.0（15/15 仓储） |
| 微基准引擎 | BDN 0.16.0-preview.2（R1 原始 0.15.2） | 同左 | 同左 |
| SQLite 原生库 | e_sqlite3 2.1.10（R1'' 2.1.14） | e_sqlite3 2.1.14 | SQLite3MC 2.6.1（PalORM 栈） |
| 机器/系统/电源 | 同 R1（Ryzen 9 8945HX 16C/32T、31.3GB、Win10 19045.7725、高性能） | 同左 | 同左 |

微基准与负载的种子数据、规模、规程完全一致（确定性种子 20261015，负载 30s × 3 次取中位）。原始数据：`raw/r1b-*`、`raw/r1b2-*`、`raw/r2-*`、`raw/r2rc1-*`、`raw/r3-*`。

> **复现链路注记（2026-10-17 迁移收尾）**：R1/R2/R3 三轮数据采于当时模板库（SqlSugar InitTables 建表）。迁移收尾删除了 SqlSugar 依赖，模板库改由 `SeedData`（DbInitializerPalorm + BulkInsertAsync + ANALYZE）生成；新旧模板库已逐项比对一致（表 28=28、索引 53=53、唯一索引 10=10、enum 存储均为整数、行数相同）。未来复跑三态用新模板库，与归档数据可比。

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

写路径（5 项；R3 列为基准 harness 预热修复后的复测值，原始冷池读数见本节附注）：

| 基准 | R1' | R2 | R3（热池复测） | R3 vs R2 | R3 vs R1 |
|---|---|---|---|---|---|
| Settings_UpsertUpdate | 1.32 ms | 1.30 ms | 169.0 μs | -87.0% | -87.2% |
| Settings_UpsertInsert | 1.34 ms | 1.38 ms | 165.2 μs | -88.0% | -87.7% |
| User_UpdateStorageUsed | 1.18 ms | 1.10 ms | 99.2 μs | -91.0% | -91.6% |
| Audit_AddSingle | 1.12 ms | 1.08 ms | 232.1 μs | -78.5% | -79.3% |
| File_CreateMany100 | 3.30 ms | 3.09 ms | 5.33 ms | +72.5% | +61.5% |

附注（写路径读数修正过程）：R3 首轮写基准报 3.19-3.46 ms，比 SqlSugar 慢 150% 到 200%。定位发现这是基准假象：写基准的 IterationSetup 每迭代新建会话池，PalORM 连接初始化包含一次性 PRAGMA optimize（在 16MB 基准库上即一次 ANALYZE，实测约 15 ms），该成本被 BDN 摊进当轮前几次调用；读基准用 GlobalSetup 热池所以没有此问题。探针八用全局热池重测同操作：UPDATE 19.8 μs、INSERT 41.3 μs，与 3.2 ms 差 160 倍，证实假象。harness 修复（迭代内预热池）后复测得上表。File_CreateMany100 的 +72% 是真实差距：探针九在同等工作量下对比四种插入策略（BulkInsertAsync 5.9 ms、多行 VALUES 50 行/批 5.9 ms、单条 100 行大语句 10.9 ms、单行循环 7.1 ms），PalORM 侧无更优路径，属库实现差异；NAS 批量创建场景（批量上传/拷贝）量级可接受，登记为已知差异。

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
| ORM 效应（R3−R2，写路径为 harness 修复后复测值） | SqlSugar → PalORM | 读 -64% 到 -96%；写 4 项快 78% 到 91%、批量插入 +72%；mixed c8 吞吐 +231% |
| 总效应（R3−R1） | 两者叠加 | mixed c8 +209%；health -29%（框架回归被 ORM 收益部分抵消） |

写路径首轮读数（+150% 到 +200%）经探针八证实为基准 harness 假象：写基准每迭代新建会话池，PalORM 一次性连接初始化（PRAGMA optimize 即 ANALYZE）被 BDN 摊进当轮调用；harness 增加迭代内预热后复测，写路径实际为 4.7 到 11 倍提升。唯一真实劣化项为批量插入（+72%），探针九对比四种插入策略确认无更优 PalORM 路径。

## 六、mixed c32 扩展性悬崖（已定位并修复）

**现象**：R3 mixed 场景并发 8 时 P50 0.67 ms、4,791 RPS，并发 32 时 P50 劣化到 14.33 ms、RPS 跌到 1,988；R1/R2（SqlSugar）同场景无此悬崖。

**定位过程**（探针六及系列对照实验，全部有原始数据）：
- 探针六绕过 HTTP 与 ASP.NET，直接测仓储层并发：并发 1 为 12,522 ops/s（0.08 ms/op），并发 8 为 10,035 ops/s，并发 32 跌到 3,697 ops/s（8.65 ms/op），悬崖在 PalORM 层复现
- 原生 Microsoft.Data.Sqlite 对照（完全绕过 PalORM）：并发 32 为 4,315 ops/s、7.41 ms/op，与 PalORM 同量级悬崖。**结论：悬崖是 SQLite 在 Windows 高连接数下的并发天花板，不是 ORM 层缺陷**（R1/R2 未触发的原因是其绝对吞吐低，从未接近该天花板）
- 会话池容量 16 提到 64、每 worker 单会话、每 worker 独立池三个变体悬崖一致，排除池与租约开销
- 移除 Cache=Shared 无效；Max Pool Size 不被 M.D.Sqlite 连接串支持
- Kestrel MaxConcurrentConnections=16 吞吐翻倍但 14% 连接重置错误，不可用

**修复**：中间件级信号量闸门（`Concurrency:MaxConcurrentRequests`，默认 16），放在异常处理之后、业务管道之前，过载从「延迟劣化/连接重置」变为「有界排队」。

**修复后验证**（模板库恢复后的复测，3 次重复中位）：

| 场景 | 修复前 | 修复后 |
|---|---|---|
| mixed c32 RPS | 1,988 | 约 4,900 |
| mixed c32 P50 | 14.33 ms | 4.0 ms |
| mixed c32 错误 | 0 | 0 |
| mixed c8 RPS | 4,791 | 约 5,010（无回退） |

## 七、仍需正视的问题

**net11 RC 管线回归**：health 场景（纯 HTTP 管线，不触库）net10 GA 为 27.5k RPS，RC2 为 19.6k。-29% 在 GA 后必须复测；若 GA 仍显著低于 net10，需单独立案（候选：Kestrel 配置差异、RC 未经发布级调优）。

## 八、遗留登记

| 事项 | 状态 |
|---|---|
| mixed c32 扩展性悬崖 | 已修复（请求并发闸门），验证数据见第六节 |
| 写路径劣化 | 已归因为基准 harness 冷池摊销假象；修复后 4 项快 4.7-11 倍，仅批量插入 +72%（PalORM 固有，探针九） |
| File_CreateMany100 比 SqlSugar 慢 72% | 已知差异，探针九证实无更优 PalORM 路径；NAS 批量场景量级可接受 |
| .NET 11 GA 后切 SDK/包/Docker 稳定版并复跑三态 | GA 收尾项（截至 2026-10-16 GA 未发布，NuGet/MCR 均无稳定 11.0.x） |
| BenchmarkDotNet 0.16.0-preview.2 → GA 稳定版 | GA 收尾项 |
| SixLabors.ImageSharp 漏洞 | 已升级 4.1.3（2026-10-17）：Split License 对 MIT 开源的 zero-nas 按 Apache 2.0 授权、无需购买；三个已知漏洞全部修复（高危 TIFF 仅 4.1.2+ 修）。代价：Release 构建需 sixlabors.lic 许可文件（开源免费申请，配置见部署运维文档） |
| PalORM AGPL-3.0-only 许可证 | 用户已决策：不阻塞，正常提交 |
| 实体层 Sugar 特性清理、旧 DbInitializer 与测试基底统一 | 已完成（2026-10-17）：216 处 Sugar 特性、26 处 using、2 个 csproj 包引用清零，SqlSugar 版 DbInitializer 删除，测试基底与基准种子统一到 DbInitializerPalorm |
| PalORM 生产新库索引补齐 | 已完成（commit b58dd7c）：迁移中发现新库仅 3 个索引（模板库 53 个的差距来自实体缺 [Index] 特性，R3 数据跑在带索引的种子库上不受影响）；53 个 [Index] 特性补齐后新库索引 3→53，与 SqlSugar 模板库逐一比对一致，10 个 UK_ 唯一索引实测生效 |
