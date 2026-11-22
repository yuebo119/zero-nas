# zero-nas 性能基准报告（R2：net11.0 + SqlSugarCore 5.1.4.211）

> 2026-10-15 采于分支 feat/net11-upgrade（提交 cac627f）。
> R1 基线（net10.0 + SqlSugarCore）见 `benchmark-baseline-net10-sqlsugar.md`。三态对比终稿见 `benchmark-comparison.md`。
> 环境变更记录：R2 首次测量时本机为 .NET 11 RC1（SDK/运行时 11.0.100-rc.1.26425.128）；测量后本机被替换为 RC2（11.0.100-rc.2.26504.105），RC1 已不可用。本报告数据为 RC2 重测结果，RC1 数据归档为 `raw/r2rc1-*` 不再作为对比基线。

## 一、结论先行

.NET 11 对数据访问层的影响需要分两个因素看：微基准显示 ORM 调用路径整体退化 2% 到 10%，其中 e_sqlite3 原生库从 2.1.10 升到 2.1.14 贡献约一半（部分查询变慢如 File_GetChildren +8.9%，部分变快如递归 CTE -11.7%），RC2 运行时贡献另一半（+2% 到 +10%）。这意味着 PalORM 迁移的对比（R3 vs R2）必须把 ORM 与原生 SQLite 引擎视为一个整体来评估，无法单独拆出 ORM 代码的因素。负载层的回归比 RC1 时更严重：health 场景（纯 HTTP 管线，不碰数据库）吞吐从 net10 的 27.5k 跌到 RC2 的 14.9k，累计 -46%，且 RC1 时已有 -17%，说明每个 RC 都在恶化，GA 后必须复测。

## 二、测试环境

| 项 | R1（基线） | R2（本次） |
|---|---|---|
| 目标框架 | net10.0 | net11.0 |
| 微基准运行时 | .NET 10.0.12 | .NET 11.0.0-rc.2.26504.105 |
| 微基准引擎 | BenchmarkDotNet 0.16.0-preview.2（R1 原始 0.15.2） | 同 R1'（0.16.0-preview.2） |
| SQLite 原生库 | e_sqlite3 2.1.10（R1'）/ 2.1.14（R1''） | e_sqlite3 2.1.14 |
| 负载宿主 | Nexus.API.exe（net10.0） | Nexus.API.exe（net11.0） |
| 负载器 | Nexus.Benchmarks（net10.0） | Nexus.Benchmarks（net11.0） |
| 机器/系统/电源 | 同 R1（Ryzen 9 8945HX 16C/32T、31.3GB、Win10 19045.7725、高性能） | 同 R1 |

包线说明：本次 R2 前完成了包对齐（Microsoft 11.0.0-rc.2、OpenTelemetry 1.19.x、IdentityModel 8.23.0、e_sqlite3 2.1.14）。其中 e_sqlite3 的升级夹在 R1' 与 R2 之间，构成第三个变量，因此补做了 R1'' 隔离运行（master、net10.0、e_sqlite3 2.1.14）把原生库效应与运行时效应分开。

## 三、微基准三方对比（R1' / R1'' / R2，同引擎同机同种子）

R1' = net10.0 + e_sqlite3 2.1.10；R1'' = net10.0 + e_sqlite3 2.1.14；R2 = net11.0 RC2 + e_sqlite3 2.1.14。「SQLite 效应」= R1'' 相对 R1'，「运行时效应」= R2 相对 R1''。

| 基准 | R1' | R1'' | R2 | SQLite 效应 | 运行时效应 |
|---|---|---|---|---|---|
| User_GetByUsername | 133.4 μs | 133.9 μs | 136.1 μs | +0.4% | +1.6% |
| User_GetAllPaged | 576.9 μs | 566.5 μs | 585.8 μs | -1.8% | +3.4% |
| User_GetByIdWithQuota | 265.1 μs | 270.3 μs | 265.8 μs | +2.0% | -1.7% |
| File_GetFilesPaged | 284.7 μs | 300.3 μs | 325.0 μs | +5.5% | +8.2% |
| File_GetChildren | 204.2 μs | 222.3 μs | 226.6 μs | +8.9% | +1.9% |
| File_GetBreadcrumbs | 106.3 μs | 104.1 μs | 106.1 μs | -2.1% | +1.9% |
| File_GetAllChildrenRecursive | 11.82 ms | 10.44 ms | 11.49 ms | -11.7% | +10.1% |
| Media_GetPhotos | 1.38 ms | 1.38 ms | 1.43 ms | -0.1% | +3.5% |
| Audit_CountByAction | 3.28 ms | 3.13 ms | 3.22 ms | -4.7% | +3.2% |
| Audit_CountByEntityType | 4.43 ms | 4.07 ms | 4.32 ms | -8.0% | +6.2% |
| Search_SearchFiles | 648.9 μs | 684.0 μs | 695.4 μs | +5.4% | +1.7% |
| Search_Suggestions | 172.4 μs | 181.0 μs | 190.9 μs | +5.0% | +5.5% |
| Settings_GetByKey | 117.2 μs | 120.8 μs | 118.7 μs | +3.1% | -1.7% |
| File_GetStats | 3.98 ms | 4.02 ms | 4.03 ms | +0.9% | +0.4% |

写路径（R1' → R2，写基准不受 SQLite 规划变化影响，直接用两态对比）：Settings_UpsertUpdate -1.3%、Settings_UpsertInsert +3.2%、File_CreateMany100 -6.2%、User_UpdateStorageUsed -6.8%、Audit_AddSingle -3.7%。

观察：FileItems 相关查询（GetFilesPaged、GetChildren、SearchFiles、Suggestions）在 SQLite 效应与运行时效应上双双为正，累计 +7% 到 +15%；聚合类查询（两个 Audit GroupBy、File_GetStats）在 SQLite 效应上为负（新原生库计划更优）但被运行时效应部分抵消。原始数据：`raw/r1b-*`、`raw/r1b2-*`、`raw/r2-*`。

## 四、负载对比（3 次重复取中位数）

| 场景 | 并发 | R1（net10 GA） | R2 RC1（归档） | R2 RC2（本次） | RC2 vs net10 |
|---|---|---|---|---|---|
| health | 8 | 27,546 | 22,953 | 14,919 | -45.8% |
| files | 8 | 7,549 | 7,166 | 6,733 | -10.8% |
| media | 8 | 2,750 | 2,484 | 2,438 | -11.3% |
| search | 8 | 768 | 695 | 812 | +5.7% |
| mixed | 8 | 1,551 | 1,551 | 1,446 | -6.8% |
| mixed | 32 | 1,620 | 1,842 | 1,788 | +10.4% |

health 场景不访问数据库（/health/live 只做进程存活检查），其 -46% 是纯 HTTP 管线回归，与 SQLite 原生库变更无关；且从 RC1 的 -17% 恶化到 RC2 的 -46%，方向一致、逐 RC 加重。files/media 的 -11% 含管线回归与 FileItems 查询退化两部分。search/mixed 的长尾特征与 R1 一致（P99 约 158 到 325 ms），未因框架升级改变。

RC1 时期的对照实验（R2nc：net10 客户端打 RC1 宿主）已证明回归在服务端而非客户端，该结论对 RC2 同样适用（客户端与宿主同属 net11.0，混淆方向一致）。

## 五、其他观察

- 全部 19 个微基准由 .NET 11.0.0-rc.2 运行时执行，SqlSugarCore 5.1.4.211 在 RC2 行为正常，无一失败。[事实]
- 负载测试 6 组 × 3 次重复零错误。[事实]
- 压测宿主每次启动会在 API 目录留下名为完整连接串的 Hangfire 存储残file（Testing 环境下 Hangfire 存储配置被当作文件名），既有行为，已加入 .gitignore，每次战役后清理。

## 六、遗留登记

| 事项 | 状态 |
|---|---|
| .NET 11 RC 各版本的 HTTP 管线回归（RC1 -17%、RC2 -46%） | GA 后必须复测；若 GA 仍显著低于 net10，需单独立案 |
| 微基准三层数据（R1'/R1''/R2）已分离 SQLite 与运行时效应 | R3 对比时以 R2（rc.2 + 2.1.14）为基线，ORM 与引擎作整体评估 |
| BenchmarkDotNet 停留在 0.16.0-preview.2 | GA 后切稳定版并复跑三态 |
| SixLabors.ImageSharp 3.1.6 带已知漏洞且无法升级（4.x/3.1.7+ 商业许可） | 已解决（2026-10-17）：升级 4.1.3，Split License 对本 MIT 开源项目按 Apache 2.0 授权无需购买，NuGet 报的 7 个漏洞全部修复；Release 构建需 sixlabors.lic（免费申请，见部署运维文档） |
| .NET 11 GA 后切换 SDK/包/Docker tag | Phase 5 收尾项 |
