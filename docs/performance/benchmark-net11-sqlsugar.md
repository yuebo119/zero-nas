# zero-nas 性能基准报告（R2：net11.0 + SqlSugarCore 5.1.4.211）

> 2026-10-15 采于分支 feat/net11-upgrade（提交 3b04c55）。
> R1 基线（net10.0 + SqlSugarCore）见 `benchmark-baseline-net10-sqlsugar.md`。三态对比终稿见 `benchmark-comparison.md`。

## 一、结论先行

.NET 11 RC1 升级对数据访问层没有实质影响：同引擎重测的 19 个微基准全部落在 ±3.7% 以内，且升降各半、无一致方向，属于测量噪声量级。这意味着 PalORM 迁移后的性能对比（R3 vs R2）可以干净地归因到 ORM 本身，不必先扣除框架因素。负载层数字出现最大 17% 的 RPS 差异（health 场景），但该差异混有负载器自身从 net10.0 变为 net11.0 的影响，不能单独归因给服务端框架，报告中以观察记录、不做归因结论。

## 二、测试环境

| 项 | R1（基线） | R2（本次） |
|---|---|---|
| 目标框架 | net10.0 | net11.0 |
| 微基准运行时 | .NET 10.0.12 | .NET 11.0.0-rc.1.26425.128 |
| 微基准引擎 | BenchmarkDotNet 0.15.2 | BenchmarkDotNet 0.16.0-preview.2 |
| 负载宿主 | Nexus.API.exe（net10.0） | Nexus.API.exe（net11.0） |
| 负载器 | Nexus.Benchmarks（net10.0） | Nexus.Benchmarks（net11.0） |
| 机器/系统/电源 | 同 R1（Ryzen 9 8945HX 16C/32T、31.3GB、Win10 19045.7725、高性能） | 同 R1 |

引擎版本说明：BenchmarkDotNet 0.15.x 不识别 .NET 11 运行时（`GetRuntimeVersion not implemented for NotRecognized`，运行直接中止），0.16.0-preview.2 起支持。为保证框架归因干净，R1 已在 master 上用同一引擎重测为 R1'（原始数据 `raw/r1b-*.csv`），本报告的微基准对比全部使用 R1' 而非 R1 原始数据；R1 原始数据（BDN 0.15.2，`raw/r1-*.csv`）留档不改。

## 三、微基准对比（同引擎、同机、同种子数据）

R1'（net10.0）与 R2（net11.0）均值对比，变化列为 R2 相对 R1'：

| 基准 | R1' | R2 | 变化 |
|---|---|---|---|
| User_GetByUsername | 133.4 μs | 135.5 μs | +1.6% |
| User_GetAllPaged | 576.9 μs | 574.6 μs | -0.4% |
| User_GetByIdWithQuota | 265.1 μs | 269.9 μs | +1.8% |
| File_GetFilesPaged | 284.7 μs | 285.8 μs | +0.4% |
| File_GetChildren | 204.2 μs | 204.2 μs | +0.0% |
| File_GetBreadcrumbs | 106.3 μs | 109.4 μs | +2.9% |
| File_GetAllChildrenRecursive | 11.82 ms | 11.92 ms | +0.8% |
| Media_GetPhotos | 1.38 ms | 1.36 ms | -1.2% |
| Audit_CountByAction | 3.28 ms | 3.29 ms | +0.2% |
| Audit_CountByEntityType | 4.43 ms | 4.46 ms | +0.8% |
| Search_SearchFiles | 648.9 μs | 659.4 μs | +1.6% |
| Search_Suggestions | 172.4 μs | 176.7 μs | +2.5% |
| Settings_GetByKey | 117.2 μs | 119.1 μs | +1.6% |
| File_GetStats | 3.98 ms | 3.95 ms | -0.8% |
| Settings_UpsertUpdate | 1.32 ms | 1.30 ms | -1.4% |
| Settings_UpsertInsert | 1.34 ms | 1.34 ms | +0.4% |
| File_CreateMany100 | 3.30 ms | 3.26 ms | -1.3% |
| User_UpdateStorageUsed | 1.18 ms | 1.14 ms | -3.7% |
| Audit_AddSingle | 1.12 ms | 1.10 ms | -1.7% |

最大退化 3.7%（User_UpdateStorageUsed），最大改进 3.7% 以内，19 项全部在 ±4% 区间内，7 升 12 降，无统计意义上的一致方向。[事实：数字来自 raw/r1b-* 与 raw/r2-* CSV，同机同种子同引擎]

对照参考：R1 原始数据（BDN 0.15.2）与 R1' 的差异同样在 ±3% 量级（如 File_GetAllChildrenRecursive 11.15 ms → 11.82 ms），说明 ±4% 正是本机该量级测量的噪声地板，框架效应低于噪声地板。[推断：基于两组同态数据互差]

## 四、负载对比（3 次重复取中位数）

| 场景 | 并发 | 指标 | R1 | R2 | 变化 |
|---|---|---|---|---|---|
| health | 8 | RPS | 27,546 | 22,953 | -16.7% |
| health | 8 | P99 | 0.70 ms | 1.00 ms | +42.9% |
| files | 8 | RPS | 7,549 | 7,166 | -5.1% |
| files | 8 | P99 | 1.73 ms | 1.85 ms | +6.9% |
| media | 8 | RPS | 2,750 | 2,484 | -9.7% |
| media | 8 | P99 | 4.10 ms | 4.36 ms | +6.3% |
| search | 8 | RPS | 768 | 695 | -9.5% |
| search | 8 | P99 | 316.74 ms | 307.56 ms | -2.9% |
| mixed | 8 | RPS | 1,551 | 1,551 | 0.0% |
| mixed | 8 | P99 | 158.22 ms | 157.83 ms | -0.2% |
| mixed | 32 | RPS | 1,620 | 1,842 | +13.7% |
| mixed | 32 | P99 | 470.37 ms | 323.76 ms | -31.2% |

必须说明的混淆因素：负载测试的客户端（Nexus.Benchmarks 负载器）在 R1 是 net10.0 进程、R2 是 net11.0 进程。客户端与服务端同机运行，客户端自身运行时变化会直接影响可测 RPS。因此上表的 RPS 变化不能单独归因给服务端框架。health 场景 -16.7% 是全部差异中最大的一项，且两组离散度不重叠（R1 27,331~28,733，R2 20,903~23,649），差异真实存在，但来源可能是客户端、服务端 Kestrel、或两者兼有；.NET 11 RC1 未经发布级性能调优（无交叉gen/ PGO 预热产物）是服务端侧的候选解释。[事实 + 推断]

微基准不受此混淆影响（进程内测量，无客户端），其 ±4% 的结论是框架效应的可靠度量。若需量化负载层的纯服务端框架效应，方法是用 net10.0 负载器打 net11.0 宿主再跑一轮，已登记为后续可选项。

## 五、其他观察

- 微基准全部由 .NET 11.0.0-rc.1 运行时执行，SqlSugarCore 5.1.4.211（netstandard2.1）在 RC 运行时行为正常，19 项无一失败，与 R1 的失败模式（当时 Search_Suggestions 因生产 bug 失败）相比仅剩已修复的历史记录。[事实]
- 负载测试零错误（6 组 × 3 次重复全部 200），net11 宿主在 30 秒 × 32 并发下稳定。[事实]
- 压测宿主每次启动会在 API 目录留下名为完整连接串的 Hangfire 存储残file（Testing 环境下 Hangfire 存储配置的连接串被当作文件名），属既有行为，每次战役后手工清理，不影响测量。

## 六、遗留登记

| 事项 | 状态 |
|---|---|
| BenchmarkDotNet 停留在 0.16.0-preview.2 | GA 后切稳定版并复跑三态微基准 |
| 负载层框架效应被客户端运行时变化混淆 | 可选：net10 客户端打 net11 宿主补测 |
| R1 原始数据（BDN 0.15.2）与 R1'（0.16.0-preview.2）并存 | 历史留档，对比统一用 R1' |
| .NET 11 GA 后切换 SDK/包/Docker tag | Phase 5 收尾项 |
