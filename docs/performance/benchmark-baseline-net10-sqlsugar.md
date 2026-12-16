# zero-nas 性能基准基线报告（R1：net10.0 + SqlSugarCore 5.1.4.211）

> 2026-10-15 采于 master（3753133 之后，含基准设施与三项缺陷修复，提交 dc88e81/9baa335）。
> 本报告是 .NET 11 升级与 PalORM 替换三态对比的第一态。方案见 `docs/plans/net11-palorm-migration-plan.md`。
> 后续态：R2（feat/net11-upgrade，net11.0 + SqlSugar）、R3（feat/palorm-migration，net11.0 + PalORM），终态对比见 `benchmark-comparison.md`。

## 一、结论先行

R1 基线确立了三类可复现的数字：仓储层 19 个微基准（读 135 μs 到 11.1 ms，写 1.2 到 3.9 ms）、API 层 6 组负载场景（health 27.5k RPS 到 search 768 RPS，全部零错误）、全量测试 2,117 条全绿。基线建立过程本身暴露并修复了三个生产缺陷（见第五节），测试计数因此从 172 修正为 202。search 场景 P99 长尾（316 ms）与混合场景随并发恶化的长尾（c8 158 ms 到 c32 470 ms）是本次基线最值得关注的性能特征，成因推断为写路径竞争，待迁移后对比验证。

## 二、测试环境

| 项 | 值 |
|---|---|
| 机器 | AMD Ryzen 9 8945HX，16 物理核 / 32 逻辑核，RAM 31.3 GB |
| 操作系统 | Windows 10 专业工作站版 Build 19045.7725 |
| 电源方案 | 高性能（powercfg 已确认） |
| SDK | 11.0.100-rc.1.26425.128（构建用） |
| 运行时 | .NET 10.0.12（10.0.1226.42308），X64 RyuJIT |
| 构建配置 | Release，解决方案 `backend/src/Nexus.slnx` |
| 采集时间 | 2026-10-15 08:50 至 09:20（微基准与负载分开采集） |

说明：微基准的宿主进程由 BenchmarkDotNet 自动生成，运行时与主解决方案一致（.NET 10.0.12）。负载宿主为 Nexus.API.exe 独立进程，`ASPNETCORE_ENVIRONMENT=Testing`（关闭限流、Hangfire 内存化、Serilog 静默），与 R2/R3 采集方式保持相同。

## 三、S1 测试快照

| 测试项目 | 用例数 | 结果 |
|---|---|---|
| Nexus.Tests.Unit | 1,915 | 全部通过 |
| Nexus.Tests.Integration | 202 | 全部通过 |
| 合计 | 2,117 | 失败 0，跳过 0 |

快照建立前的历史状态：集成测试宿主在 Windows 上随机崩溃（EventLog 日志器与宿主释放竞态），三次运行分别只完成 7、97、172 条即中止，基线提交 258c7f7 复现同样崩溃，确认与本次改动无关。修复后连续三次 198/198 稳定通过，加上新增回归测试后为 202。README 的集成测试计数已从 181 修正为 202。

## 四、基准方法

### 4.1 种子数据

`dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- seed`，确定性种子 20261015，全部 Id 与时间戳固定，R1/R2/R3 三态数据完全一致。规模：用户 2,001、文件项 13,020（2,520 文件夹 + 10,500 文件）、媒体元数据 1,060、审计日志 20,000、分享链接 500、下载任务 200、系统设置 100。压测账号 benchload（密码 bench-pass-123）独占 500 文件与 60 张照片。模板库存放于 `%TEMP%/nexus-bench/`，不进入仓库。

### 4.2 微基准

BenchmarkDotNet 0.15.2，DefaultJob，`[MemoryDiagnoser]`。读路径（ReadBenchmarks）对模板库只读，全局初始化一次；写路径（WriteBenchmarks）每轮迭代从模板库恢复，写操作互不污染。仓储构造方式（SqlSugarScope + DbType.Sqlite + IsAutoCloseConnection + InitKeyType.Attribute）与 SQLite PRAGMA 七项设置均对齐 `Nexus.API/Program.cs` 与 `DatabaseMigrationExtensions`。基准方法全部调用真实仓储接口，无模拟数据访问。

BDN 的 JIT 优化校验器被显式关闭：SqlSugarCore 5.1.4.211 包体带禁用优化的 DebuggableAttribute，触发校验会使运行静默中止（退出码 0 且无产物）。三态基准使用同一份依赖，对比公平性不受影响。

### 4.3 负载测试

自研 HTTP 负载器（`load` 模式），每个场景 30 秒，重复 3 次取中位数。场景：health（/health/live 地板）、login（POST 登录，含 BCrypt 校验）、files、search、media、mixed（files 50% / search 25% / media 15% / health 10% 加权）。并发 8 与 32 两档。每组使用全新模板库副本与全新宿主进程，组内 3 次重复背靠背执行。指标：RPS、延迟分位、错误数、服务端进程 CPU 与工作集（500ms 采样）。原始结果曾存于 `docs/performance/raw/r1-*.json`（2026-12-16 已随历史产物清理），聚合用 `backend/tests/Nexus.Benchmarks/tools/aggregate-load.mjs`。

## 五、基线过程修复的生产缺陷

以下三个缺陷均由基准设施首次暴露，修复提交 dc88e81，每个缺陷都有先红后绿的锁定测试。

| # | 缺陷 | 证据 | 修复 |
|---|---|---|---|
| 1 | `SearchRepository.GetFileNameSuggestionsAsync` 生成的 SQL 为 `ORDER BY ASC`（无列名），suggestions 端点非空 query 必返 500 | 微基准栈：`SQLite Error 1: 'no such column: ASC'`，捕获到的完整 SQL 为 `SELECT DISTINCT Name FROM FileItems WHERE ... ORDER BY ASC LIMIT 0,10` | 排序移到 Select 投影之前；补 2 个仓储回归测试 |
| 2 | Search/Share/User/Quota 共 6 个端点的 page/pageSize/limit/includeDeleted/days 为非可空值类型且无默认值，.NET 8+ minimal API 判定必填，缺参即 400/500 | 开发宿主复现：`BadHttpRequestException: Required parameter "bool includeDeleted" was not provided`；handler 内的 `Math.Max(1, page)`、`pageSize == 0 ? 20` 等防御代码证明本意是默认值 | 六处补默认值（page=1、pageSize=20、limit=10、includeDeleted=false、days=30），服务参数前移；收紧旧测试的 `BeOneOf(OK, BadRequest)` 弱断言，补 2 个缺参测试 |
| 3 | 集成测试 testhost 随机崩溃，测试计数在 7/97/172 间漂移 | 基线提交 258c7f7 同样崩溃，确认环境性竞态：Windows 默认 EventLog 日志器与宿主释放竞争写已释放对象 | 工厂内按提供器别名过滤 EventLog，其余提供器不受影响 |

另有两处端点参数（BackupEndpoints.TogglePlan 的 enabled、QuotaEndpoints.PreCheckUpload 的 fileSize）同为无可空默认值，但 handler 无防御代码、语义上确为必填，判定为设计选择而非缺陷，未改动，在此登记备查。

## 六、微基准结果（R1）

读路径，均值（StdDev 均小于均值的 8%，除递归查询外分布稳定）：

| 基准 | 均值 | 分配 |
|---|---|---|
| User_GetByUsername | 135.0 μs | 79.41 KB |
| User_GetAllPaged | 567.7 μs | 192.9 KB |
| User_GetByIdWithQuota | 257.5 μs | 144.32 KB |
| File_GetFilesPaged | 276.9 μs | 125.68 KB |
| File_GetChildren | 202.7 μs | 91.97 KB |
| File_GetBreadcrumbs | 109.1 μs | 39.21 KB |
| File_GetAllChildrenRecursive | 11,145.0 μs | 66.37 KB |
| Media_GetPhotos | 1,364.0 μs | 153.58 KB |
| Audit_CountByAction | 3,244.8 μs | 105.2 KB |
| Audit_CountByEntityType | 4,343.0 μs | 84.29 KB |
| Search_SearchFiles | 674.1 μs | 251.61 KB |
| Search_Suggestions | 177.6 μs | 64.26 KB |
| Settings_GetByKey | 117.9 μs | 61.24 KB |
| File_GetStats | 4,201.5 μs | 31.68 KB |

写路径：

| 基准 | 均值 | StdDev | 分配 |
|---|---|---|---|
| Settings_UpsertUpdate | 1.369 ms | 0.067 ms | 124.48 KB |
| Settings_UpsertInsert | 1.389 ms | 0.065 ms | 121.56 KB |
| File_CreateMany100 | 3.944 ms | 0.476 ms | 1104.33 KB |
| User_UpdateStorageUsed | 1.328 ms | 0.086 ms | 116.23 KB |
| Audit_AddSingle | 1.182 ms | 0.088 ms | 56.21 KB |

值得注意的三个点。递归查询 GetAllChildrenAsync 11.1 ms 是全部读基准中最慢的一项，且 StdDev 926 μs 明显高于其他项，与 AuditRepository 的两个 GroupBy 统计（3.2/4.3 ms）、File_GetStats（4.2 ms）同属重查询，三者将是 PalORM 迁移后最需要对比的项。每次查询的分配在 40 KB 到 250 KB 之间，其中 Search_SearchFiles（251.61 KB）与 User_GetAllPaged（192.9 KB）最高，主要为实体物化与 Mapper 导航填充开销，属于 SqlSugar 实现细节，迁移后预期变化明显。

## 七、负载测试结果（R1）

三次重复取中位数，括号内为该组 RPS 的 min~max：

| 场景 | 并发 | RPS | P50 | P95 | P99 | 错误 | 服务端 CPU |
|---|---|---|---|---|---|---|---|
| health | 8 | 27,546 (27,331~28,733) | 0.26 ms | 0.49 ms | 0.70 ms | 0 | 24.4% |
| files | 8 | 7,549 (7,191~7,627) | 1.03 ms | 1.37 ms | 1.73 ms | 0 | 23.8% |
| media | 8 | 2,750 (2,693~2,785) | 2.77 ms | 3.58 ms | 4.10 ms | 0 | 25.9% |
| search | 8 | 768 (706~797) | 2.00 ms | 2.99 ms | 316.74 ms | 0 | 4.4% |
| mixed | 8 | 1,551 (1,330~1,597) | 0.96 ms | 5.30 ms | 158.22 ms | 0 | 7.8% |
| mixed | 32 | 1,620 (1,530~1,767) | 1.07 ms | 6.85 ms | 470.37 ms | 0 | 9.7% |

观察与推断（标注依据等级）：

- 纯读场景（files、media）延迟分布紧、无长尾，P99 在 2 到 4 ms 量级。[事实]
- search 与 mixed 出现百毫秒级 P99 长尾，且服务端 CPU 仅 4% 到 10%，与 RPS 乘延迟的 CPU 当量相符，说明服务端不是 CPU 饱和而是大量时间花在等待上。[事实：数字来自原始 JSON] 成因推断为写路径竞争：search 每次请求执行 SaveSearchHistoryAsync（INSERT 或 UPDATE 加 LIMIT 子查询 DELETE），mixed 按 25% 权重包含 search；files/media 为纯读无此路径。WAL 自动检查点造成的读停顿是另一候选原因。[推断]
- mixed 从并发 8 到 32，RPS 仅从 1,551 升至 1,620（+4%），P99 从 158 ms 恶化到 470 ms，吞吐不随并发扩展，与写锁串行化特征一致。[事实 + 推断]
- 审计中间件对 GET 请求默认不记录（AuditMiddleware.ShouldAudit 排除 GET），因此 files/media 无审计写；search 的写路径是其与 files 的主要差异。[事实：代码可见]

后续动作：search 长尾成因在 R3（PalORM 写路径重写）后对比，若长尾消失或显著收敛，可佐证竞争推断；若仍在，需单独立案排查（候选：WAL 检查点策略、busy_timeout、索引缺失）。

## 八、复现方式

```bash
# 1. 生成基准库（确定性种子）
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- seed

# 2. 微基准（约 6 分钟，产物在 backend/BenchmarkDotNet.Artifacts/results/）
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- micro --filter '*'

# 3. 启动负载宿主（Testing 环境）
cd backend/src/Nexus.API
ASPNETCORE_ENVIRONMENT=Testing \
ConnectionStrings__DefaultConnection="Data Source=$TEMP/nexus-bench/nexus-bench-template.db" \
./bin/Release/net10.0/Nexus.API.exe

# 4. 负载测试（另一终端，每组前用全新库副本重启宿主）
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- load \
  --base http://localhost:5000 --duration 30 --concurrency 8 --scenario mixed \
  --out docs/performance/raw/r1-mixed-c8-rep1.json

# 5. 聚合
node backend/tests/Nexus.Benchmarks/tools/aggregate-load.mjs docs/performance/raw
```

原始数据（`docs/performance/raw/r1-*.json` 与 `docs/performance/raw/Nexus.Benchmarks.*-report.csv`，共 20 个文件）已于 2026-12-16 清理；本报告保留汇总结果。

## 九、遗留登记

| 事项 | 状态 |
|---|---|
| search/mixed 写路径长尾（P99 158~470 ms） | 待 R3 对比后定性，必要时单独排查 |
| 负载器与服务端同机争用 CPU | 三态同法采集，对比公平；跨机器数据只呈现比值 |
| mixed-c8 三次重复 RPS 离散度约 17% | 高于其他组（<3%），该组数字以区间解读 |
| .NET 11 GA 后切换 SDK 与包版本重跑 | Phase 5 收尾项 |
