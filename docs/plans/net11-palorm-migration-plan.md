# zero-nas：.NET 11 升级 + PalORM 替换 + 性能基准对比方案

> 2026-12-12 注：主分支已由 `master` 改名为 `main`；本文历史叙述中的 `master` 指改名前的状态。
> 制定日期 2026-10-15。配套文档：`docs/reviews/palorm-replacement-feasibility.md`（可行性分析）。
> 本文为执行期方案，跨会话恢复时先读本文与当前分支的 checkpoint commit。

## 一、决策记录

| # | 决策点 | 结论 | 依据 |
|---|---|---|---|
| 1 | PalORM 许可证（AGPL-3.0-only vs 项目 MIT） | 分支内技术验证，合入 master 前必须解决 | 可行性报告认定为硬阻塞：用户下载运行 zero-nas 即构成分发，按 AGPL 第 13 条须整体开源。三条出路：与作者谈双许可、项目改 AGPL、不替换。技术工作不等待法务，但 feat/palorm-migration 标注实验分支，不合并、不发布；联系作者属用户侧动作，未经授权不代发 |
| 2 | 分支结构 | 两条堆叠分支 | PalORM 仅发 net11.0 包，强依赖先升级；堆叠后基准可跑三态，框架效应与 ORM 效应分开归因 |
| 3 | .NET 11 时间基线 | 基于 RC 现在做，GA 后切换再验证 | 本机已装 SDK 11.0.100-rc.1.26425.128（执行时复验）；GA 预计约 2026-11，届时切 GA 包重跑全量测试+基准收尾 |

## 二、已核实现状（2026-10-15）

- 解决方案 `backend/src/Nexus.slnx`：6 项目（Nexus.API / Core / Infrastructure / Shared + Nexus.Tests.Unit / Nexus.Tests.Integration），另有游离测试项目 `backend/tests/Nexus.Tests`（不在 slnx，不参与构建）。全部 net10.0，无 global.json / Directory.Build.props / Directory.Packages.props，TFM 需逐 csproj 修改。
- ORM：SqlSugarCore 5.1.4.211 + SQLite。17 个仓储位于 `backend/src/Nexus.Infrastructure/Data/`；Queryable 约 167 处、Insertable 约 34 / Updateable 约 23 / Deleteable 约 31、Mapper 导航 6 处、Storageable upsert 4 处、Ado 原生 SQL 与 PRAGMA 若干、AOP SQL 日志 1 处；27 个实体约 189 处 SqlSugar 特性；schema 靠 `DbInitializer` 的 CodeFirst.InitTables 运行时同步（25 表 + 4 角色 + 8 模板种子），无 Migrations 历史。
- 测试：README 口径单元 1,915 例 + 集成 181 例（执行时重新计数为准）。CI 定义在 `ci/ci.yml`（未复制到 `.github/workflows/`，DOTNET_VERSION 10.0.x）；Dockerfile 用 sdk/aspnet:10.0-preview。
- NuGet 实测：PalORM.Sqlite 6.5.0（2026-10-14 发布）仅 net11.0 一个 TFM，许可证 AGPL-3.0-only；SqlSugarCore 最新 5.1.4.221 为 netstandard2.1，net11.0 可消费，即 .NET 11 升级不必绑定 ORM 替换，两者分离可归因。
- 报告结论：技术部分可行、工程不建议现在替换、法务硬门槛；27-42 人日（不含法务与 GA 等待），推荐探针先行 + ShareRepository 试点。

## 三、总体路线

```mermaid
flowchart LR
    M[master net10 + SqlSugar] -->|Phase 0 切分支| B1[feat/net11-upgrade]
    B1 -->|堆叠切出| B2[feat/palorm-migration]
    M -->|Phase 1+2| R1[R1 基线基准]
    B1 -->|Phase 3| R2[R2 net11 + SqlSugar]
    B2 -->|Phase 4| R3[R3 net11 + PalORM]
    R1 --> C[Phase 5 对比报告]
    R2 --> C
    R3 --> C
```

五个阶段，每阶段一个可验证出口 + checkpoint commit。基准三态：R1（net10+SqlSugar）→ R2（net11+SqlSugar）→ R3（net11+PalORM）。

## 四、Phase 0：分支创建（已完成 2026-10-15）

- `feat/net11-upgrade` 与 `feat/palorm-migration` 均已从 master 切出，初始同指 258c7f7
- master 保持干净，迁移类改动一律不进 master；`.serena/`、`.zcode/` 为工具状态目录，不动、不提交
- 基准设施属基础设施而非迁移改动，放 master（Phase 1），各分支开工前先 `git merge master` 快进并入

## 五、Phase 1：基准测试设施（master）

新建 console 项目 `backend/tests/Nexus.Benchmarks/`（加入 Nexus.slnx，初始 net10.0，随分支升 net11.0）。新增依赖仅 BenchmarkDotNet 一个，负载器用自研 HttpClient 实现（不引 NBomber）。三种模式：

- `seed`：确定性种子（固定随机种子），默认规模 users 2,000 / folders 2,000 / files 10,000 / media 1,000 / audit_logs 20,000 / shares 500 / download_tasks 200，输出单一基准库文件
- `micro`：BenchmarkDotNet + `[MemoryDiagnoser]`；改写类基准用模板库逐迭代拷贝隔离；仓储构造方式对齐 Program.cs 的 SqlSugarScope 注册
- `load`：HTTP 负载器，输出 JSON（RPS、P50/P95/P99/max、错误数、服务进程 CPU% 与工作集采样）

压测宿主：`dotnet run -c Release`，`ASPNETCORE_ENVIRONMENT=Testing`（自动关闭限流、Hangfire 内存化、Serilog 静默，噪声最小），`ConnectionStrings__DefaultConnection` 指向基准库。

出口：seed 库生成成功；micro 与 load 在 master 上各跑通一次出数。

## 六、Phase 2：基线基准 R1（master）

- S1 快照：全量 `dotnet test` 计数与退出码落档，区分「本来坏」与「改坏」
- 环境记录：CPU 型号与核数、RAM、OS build、SDK 版本、电源模式、后台进程清单、时间戳
- 微基准清单（对真实仓储方法，最终选取以读码为准）：按用户名查询（登录路径）、用户分页、文件面包屑递归查询（WITH RECURSIVE）、目录分页、媒体列表 + Mapper 联接、审计 GroupBy 统计（20k 行）、设置 Storageable upsert、LIKE 搜索（10k 行）、批量插入 100 行、单行更新
- 负载场景：`/health/live` 地板、登录、文件分页、搜索、媒体列表、加权混合；concurrency 8 与 32 各 30 秒，重复 3 次取中位
- 产物：`docs/performance/benchmark-baseline-net10-sqlsugar.md` + raw JSON 存档

出口：报告含方法论、环境块、原始数据附录；master 提交 `checkpoint: 基准基线 R1`。

## 七、Phase 3：.NET 11 升级（feat/net11-upgrade）

- 7 个 csproj（slnx 内 6 个 + 游离 Nexus.Tests，只改 TFM 不删）net10.0 → net11.0
- 包矩阵：Microsoft.AspNetCore.OpenApi / JwtBearer / Mvc.Testing / Localization 10.0.x → 11.0.0-rc.1.*；测试项目 EF Core 10.0.2 先核实是否实际使用，未用则移除、在用则升级；Test.Sdk 17.12/18.0.1 统一到同一主版本；xUnit、FluentAssertions、Serilog、OpenTelemetry、Hangfire、FluentValidation、Bogus、NSubstitute、FsCheck 以 restore 实测为准逐个处理
- SqlSugarCore 保持 5.1.4.211（可升 5.1.4.221），首日验证全量测试 + 冒烟启动（netstandard2.1 可加载不等于运行安全）
- Dockerfile sdk/aspnet:10.0-preview → 11.0-preview（GA 后切稳定 tag）
- `ci/ci.yml` DOTNET_VERSION 10.0.x → 11.0.x；是否复制到 `.github/workflows/` 激活 CI 属用户决定，不代做
- 文档三方一致：README 技术栈、`docs/07-部署运维文档.md`、`docs/README.md` 过期 ORM 描述（顺手修正，grep 旧事实值零残留）

出口：Release 构建 0 错误；全量测试绿（贴计数行）；跑 R2 基准，核心端点 P95 相对 R1 变化超过 10% 必须归因；通过后本分支可先合并 master（net11 升级有独立价值，与 PalORM 决策解耦）。提交 `checkpoint: net11 升级`。

## 八、Phase 4：PalORM 替换（feat/palorm-migration）

按报告推荐路径推进，每步设停止条件：

1. 探针一（0.5 人日）：net11 进程内双 SQLite 引擎共存（Microsoft.Data.Sqlite 9 + SQLitePCLRaw 与 PalORM 的 SQLite3MC.PCLRaw）同库读写。不通过则整体否决
2. 探针二（0.5 人日）：三个最难原型 PalORM 化：FileRepository 面包屑 WITH RECURSIVE、AuditRepository GroupBy、SettingsRepository Storageable upsert。不明确立降级路线（双 ORM 并存或原生 SQL 化）
3. 探针三（0.5 人日）：验证 MigrateAsync 对存量库只建缺失表不 ALTER，设计缺列检测补齐机制（PRAGMA table_info 差集 + ALTER）
4. 试点（3-5 人日）：ShareRepository 122 行完整垂直迁移，作为其余 16 个仓储的参照实现
5. 实体层（2-3 人日）：27 实体约 189 处特性翻译，索引逐个核对
6. 仓储层（10-15 人日）：按依赖顺序每批 2-3 个，批间全量测试绿；23 处原生 SQL 改写；Mapper 6 处、Storageable 4 处、Distinct/LIKE 约 14 处逐类处理
7. 初始化与种子（3-4 人日）：DbInitializer 401 行重写（MigrateAsync + 种子 + 自建 ALTER 迁移机制），顺手修 ShareLinkFiles 缺表 bug
8. API 集成（1-2 人日）：Program.cs 注册、PRAGMA 扩展、健康检查、异常匹配
9. 测试（5-8 人日）：10 个文件 2,715 行重写，全量回归
10. 联调回归（3-5 人日）：影子验证或双写对照，部署文档同步

停止条件：任一探针失败且无降级路线，回退 SqlSugar，沉没成本控制在 2 人日内。本分支为实验分支：许可证未解决前不合入 master、不发布。

## 九、Phase 5：终态基准 R3 与对比报告

- 同机同规程跑 R3（micro + load）
- 产物 `docs/performance/benchmark-comparison.md`：三态逐项对比表 + 归因矩阵：框架效应 = R2 − R1，ORM 效应 = R3 − R2，总效应 = R3 − R1
- 每个数字标注采集条件与方差；跨机器数据只呈现比值区间
- GA 收尾：.NET 11 GA 后把 SDK 与包切到 GA 版本，全量测试 + 基准再跑一次，偏差写入报告附录

## 十、基准统一规程（三次运行共用）

同机、Release、固定 seed 与规模、重复 3 次取中位并记录方差、接电源、压测前关闭无关进程、记录 SDK/OS/CPU/RAM。指标：RPS、P50/P95/P99/max、错误率、服务进程 CPU%、工作集。raw JSON 存档，报告由 JSON 生成，数字可复现。

## 十一、风险与停止条件

| 风险 | 证据 | 处置 |
|---|---|---|
| SqlSugar 在 net11 运行期行为未证 | netstandard2.1 仅证明可加载 | Phase 3 首日全量测试 + 冒烟，失败则升级 SqlSugar 版本或暂缓 |
| BenchmarkDotNet 对 net11 支持 | 待执行时确认 | 用最新版；不支持则自研计时循环 |
| 双 SQLite 引擎共存 | 报告 4.4 节 | 探针一，失败评估单引擎方案或否决 |
| PalORM 查询语义（GroupBy/Distinct/LIKE/复合主键） | 报告 4.5 节 | 探针二 |
| 建表迁移语义缺口 | 报告阻塞三 | 探针三 + 自建 ALTER 机制 |
| 许可证 | NuGet 实测 AGPL-3.0-only | 合入阻塞，报告明示 |
| RC 到 GA 包版本漂移 | RC1 当前 | GA 后切换重跑 |
| 基准噪声 | 单机测量 | 同机 3 次中位 + 方差标注 |
| 长任务跨会话 | 27-42 人日 | 每里程碑 checkpoint commit；恢复时先读本文 |

## 十二、验收标准与进度

阶段出口见各节。总体验收：三态基准报告齐、全量测试绿（计数贴行）、文档三方一致零残留、合入策略执行（net11 可合、palorm 待许可证）。人日估算：Phase 0 即时 / Phase 1 1-2 / Phase 2 0.5-1 / Phase 3 1.5-3.5 / Phase 4 27-42 / Phase 5 1，合计约 31-49 人日（不含法务谈判与 GA 等待）。实现进度与验证完成度分两列汇报，不合并陈述。

## 十三、执行进度台账（2026-10-15 更新）

### 已完成

| 阶段 | 内容 | 验证状态 |
|---|---|---|
| Phase 0 | 分支创建（feat/net11-upgrade、feat/palorm-migration 堆叠） | 完成 |
| Phase 0.5 | 方案落库本文档 | 完成 |
| Phase 1 | Nexus.Benchmarks（seed/micro/load 三模式 + 聚合与对比脚本） | 完成，冒烟通过 |
| Phase 2 | R1 基线（net10 + SqlSugar）：19 微基准 + 6 场景负载 + 2,117 测试快照；期间修复 3 个生产缺陷（suggestions SQL、6 端点必填参数、集成测试 EventLog 崩溃） | 完成，报告在 docs/performance/ |
| Phase 3 | .NET 11 升级（8 csproj + 包线 + Docker/CI/文档） | 完成，全量测试绿 |
| Phase 3b | R2 基准（net11 + SqlSugar）+ 框架归因；运行时被 RC2 替换后重测；微基准三层分离 SQLite/运行时效应 | 完成，报告在 docs/performance/ |
| Phase 4.1 | PalORM 四项探针（双引擎共存 / 三个最难查询 / MigrateAsync 语义 / 枚举列存储） | 全部 PASS |
| Phase 4.2 | ShareRepository 试点垂直迁移 | 完成，全量测试绿 |
| Phase 4.3a | 已迁移仓储 7/17：Share、RefreshToken、Download、Role、Quota、User、Search | 每批全量测试绿 |

### 关键迁移发现（已计入后续批次）

1. 源生成器必须加在实体所在程序集（Nexus.Core），否则运行期 "not registered"。
2. 标志枚举未命名组合值（AdminAll = -1）与 SqlSugar 的整数枚举列都需要 `[Converter]`；已有 EnumStoredAsIntConverter 体系。
3. PalORM 插值字符串全孔参数化：PRAGMA/DDL 标识符必须用 FormattableStringFactory 拼接。
4. 动态 WHERE 条件禁止先用 `$"..."` 插值再拼接（值被烘进 SQL），必须 `{N}` 占位符 + args。
5. BulkInsertAsync 第二参是批量大小而非 CancellationToken。
6. MigrateAsync 保守语义：缺列时读写都抛错，补齐机制必须先于任何 PalORM 访问。
7. 默认列名约定为 PascalCase，与 SqlSugar 一致，25 表对齐无需批量改列名。
8. SqlSugar 与 PalORM 的 SqliteProvider 类型同名，需 using 别名。

### 剩余工作（按依赖顺序）

| 项 | 内容 | 状态 |
|---|---|---|
| Phase 4.3b | Settings/Backup/Audit/FolderPermission/Compose 仓储迁移 | 已完成 |
| Phase 4.3c | AI/Media/File 仓储迁移 + DbInitializer 重写（schema 所有权切 PalORM + PRAGMA 差集补齐）+ ExecutionLogService/健康检查迁移 + 移除 SqlSugar DI 死依赖 | 已完成 |
| Phase 4.3d | 测试体系收尾（mock 改真实库、池注入）+ 全量回归 | 已完成，2,117 条全绿 |
| Phase 5 | R3 基准（micro + load）+ benchmark-comparison.md 三态对比 | 已完成，报告在 docs/performance/ |
| 后续定位 | mixed c32 悬崖（SQLite 并发天花板，闸门修复）；写路径劣化（冷池假象，harness 预热修复后 4 项快 4.7-11 倍） | 已完成，见对比报告第五、六节 |
| 迁移收尾 | 实体层 Sugar 特性清理（216 处特性 + 26 处 using 清零）、旧 DbInitializer 删除、测试基底与基准种子统一 DbInitializerPalorm、SqlSugarCore 包引用移除、ErrorMiddleware 异常匹配改 PalORM | 已完成（2026-10-17），Unit 1,915 + Integration 202 全绿 |
| 索引补齐 | 迁移收尾中发现 PalORM 新库仅 3 个索引（vs 模板库 53），补齐 53 个 [Index] 特性 | 已完成（commit b58dd7c），新库索引 3→53 与模板库逐一一致 |
| 全量依赖升级 | 后端 NuGet 全项目 + 前端 57 个 npm 包升最新（2026-10-17） | 已完成（44209f4/90cce2f/f3736a2）；例外：TS 锁 6.0.3（typescript-eslint 拒 TS7）、@swc/core 锁 1.15.11（本机 ACL） |
| 引用与死代码审计 | 清理多余包引用/死文件/未声明依赖（2026-10-17） | 已完成：删 Infrastructure 的 MetadataExtractor 与 Shared 的 Localization（零使用）、Nexus.Tests 纳入 slnx、前端删 15 个死文件、依赖删 6 补 8、tailwindcss-animate 补 @plugin 注册 |
| GA 收尾 | .NET 11 GA 后切 SDK/包/Docker 稳定版，全量测试 + 三态基准复跑 | 待办（截至 2026-10-16 GA 未发布；清单见 ga-switch-checklist.md） |

### 迁移结果摘要（2026-10-15 首版，2026-10-17 收尾更新）

15/15 仓储 + DbInitializer + ExecutionLogService + 健康检查全部迁移 PalORM；
微基准读路径快 64%~96%、写路径（harness 修复后）4 项快 4.7-11 倍、批量插入 +72%；
负载 mixed c8 +209% vs R1；mixed c32 悬崖以请求并发闸门修复。
2026-10-17 收尾：SqlSugar 完全移除（特性/using/包引用/旧 DbInitializer 清零），
测试基底与基准种子统一到 DbInitializerPalorm，生产新库索引补齐到 53 个。
剩余事项：GA 切换复跑（清单就绪）、net11 RC 管线回归 GA 后复测、ImageSharp 已升级
4.1.3（2026-10-17 用户改决策：Split License 对本项目按 Apache 2.0 授权，Release
构建待用户申请 sixlabors.lic 社区许可）。合入策略：PalORM AGPL 用户已决策不阻塞，可正常提交合入。

### 停止条件（继承第八节）

任一探针失败且无降级路线时回退 SqlSugar（探针阶段已全部 PASS，未触发）。
许可证：用户 2026-10-16 决策 PalORM AGPL-3.0-only 不阻塞，正常提交。
