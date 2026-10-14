# zero-nas ORM 替换为 PalORM 可行性分析报告

- 分析日期：2026-10-14
- 分析对象：PalORM 6.5.0（GitHub `yuebo119/PalORM`，NuGet `PalORM.*`）
- 替换目标：zero-nas 后端（Nexus 解决方案，当前 ORM 为 SqlSugarCore 5.1.4.211，数据库为 SQLite）
- 事实等级标注约定：[事实] 可复现查证；[推断] 基于事实的推理；[猜测] 未经证实

---

## 0. 结论摘要

**总体判断：技术层面部分可行，工程层面不建议现在替换，法务层面存在硬门槛。**

三个独立成立的阻塞项，任一未解决都不应启动替换：

1. **许可证冲突（阻塞级）**。PalORM 全系包为 `AGPL-3.0-only`（NuGet nuspec 实测），zero-nas 为 MIT License。MIT 应用链接 AGPL 库并在用户侧分发（NAS 产品必然分发），按 AGPL 第 13 条要求整体组合作品需以 AGPL 发布并提供全部源码。在拿到作者双许可或商业授权之前，这一条无法绕开。[事实]
2. **框架版本硬绑定**。PalORM 全系（含 4.0.0 旧线）仅发布 `net11.0` 单一目标框架，zero-nas 全解决方案为 `net10.0`。替换意味着整套解决方案升级到 .NET 11，而 .NET 11 当前处于 RC1（本机 SDK 为 11.0.100-rc.1.26425.128），GA 尚需约一个月（按 .NET 年度发布节奏推断）。[事实]+[推断]
3. **建表迁移语义缺口**。zero-nas 的 schema 演进完全依赖 SqlSugar `CodeFirst.InitTables` 的差异同步（代码注释明示"已有表不会重建，只会差异同步新增列/表"）。PalORM 的 `MigrateAsync` 是幂等新建语义，文档原话"已建表不补齐"，即不加列、不改列。零迁移文件的现有升级模式无法平移。[事实]

此外还有四个需要 spike 验证的中高风险项（SQLite 引擎并存、GroupBy 聚合投影、复合主键 API、Distinct/LIKE 等查询语义缺失），详见第 4 节。

**建议**：现阶段保持 SqlSugar。若替换动因是 AOT 或性能，需先核对动因真实性（zero-nas 非 AOT 发布，SQLite 单机负载下 ORM 不在瓶颈路径）。若确有替换必要，按第 6 节先做四个探针，并优先解决许可证问题。

---

## 1. PalORM 是什么

### 1.1 身份与发布状态

| 项目 | 事实 | 来源 |
|---|---|---|
| 仓库 | `github.com/yuebo119/PalORM`，公开，创建于 2026-07-26，最后推送 2026-10-14 | GitHub API |
| NuGet 包 | `PalORM.Core` / `PalORM.SourceGen` / `PalORM.Sqlite` / `PalORM.PostgreSql` / `PalORM.MySql`，均为 6.5.0 | NuGet flat container |
| 作者 | PalDDD，未认证 | NuGet 搜索 API |
| 许可证 | `AGPL-3.0-only`（全系包一致） | 6.5.0 nuspec 实测 |
| 目标框架 | 仅 `net11.0`（Directory.Build.props 全局单 TFM；旧线 4.0.0 同为 net11.0） | 仓库文件实测 |
| 社区热度 | 1 star、0 fork、0 open issue；Core 累计下载约 1,333，PostgreSql 约 1,396，MySql 约 1,438（2026-10-14 快照） | GitHub/NuGet |
| SQLite 包状态 | `PalORM.Sqlite 6.5.0` 存在于 flat container（可安装），但 NuGet 搜索不可见（unlisted 状态）；可搜索到的是旧线 `PalDDD.PalORM.Sqlite 4.0.0`（761 次下载，描述含"FTS5/JSON1 扩展待迁移"） | NuGet API 对比实测 |
| 依赖 | Core 零依赖（仅 BCL + ADO.NET）；Sqlite 包依赖 `Microsoft.Data.Sqlite.Core 11.0.0-rc.1` + `SQLite3MC.PCLRaw.bundle 2.6.1` | 6.5.0 nuspec |

### 1.2 能力画像

定位为面向 Native AOT 的 .NET 11 微 ORM：Roslyn 源生成器在编译期产出 SQL 构造、参数绑定、对象映射与 DDL，运行时零反射，配 45 条编译期诊断（42 分析器 + 3 生成器）。核心能力：

- 21 个编译期注解（`[Table]`/`[Key]`/`[Column]`/`[Index]`/`[Unique]`/`[NotMapped]`/`[Required]`/`[ForeignKey]`/`[SoftDelete]`/`[TenantAware]`/`[ConcurrencyCheck]` 等）
- `DataSession<TProvider>` 门面：CRUD、聚合（Count/Sum/Max/Min/Avg）、`FormattableString` 插值原生 SQL（编译期参数化）、keyset 分页、流式读取、批量（按方言自动选最快路径）
- `struct QueryBuilder<T>` 链式查询：Where/OrWhere、WhereIn（自动分批）、OrderBy 族、Take/Skip、GroupBy/Having、InnerJoin/LeftJoin/RightJoin、Include/ThenInclude、`With` CTE、`Raw` 逃生舱、ForUpdate/ForShare、缓存、追踪、DryRun
- 横切：多租户、软删除、乐观锁、读写分离、重试与熔断（零 Polly 依赖）、OpenTelemetry、拦截器脱敏、`DataSessionPool` 会话池
- 三方言（PG 14+/MySQL 8.0+/SQLite 3.54+），均宣称通过 AOT 发布验证

硬边界（功能特性文档原文口径）：

| 边界 | 内容 |
|---|---|
| 嵌套事务 | 重复 `BeginTransactionAsync` 直接抛错 |
| 增量迁移 | `MigrateAsync` 幂等新建，不做 ALTER |
| 集合运算 | 不支持 UNION / INTERSECT |
| 写入重试 | 只重试连接建立与只读查询，写入与事务内查询不自动重试 |
| 投影实体化 | `Select()` 投影不能作为实体执行，仅 DryRun/ToSql 可用 |
| Schema/Database 注解 | 编译期拒绝（PALORM011） |
| SQLite 批量 | Insert 走多值 INSERT（无二进制路径）；Update 按 100 条/往返分批逐条执行；Delete 用 IN 占位 |
| SQLite 参数上限 | 999（泛型口径 65535）；`WhereIn` 自动分批钳制 |
| SQLite 外键 | 需连接级 `PRAGMA foreign_keys=ON`，每会话重设 |

### 1.3 性能数据（README 基准表，SQLite 档，对比 Dapper）

| 操作 | Dapper | PalORM | P/Dapper |
|---|---:|---:|---:|
| GetByKey (2K 行) | 6.8 µs | 6.2 µs | 0.91 |
| GetByKey (20K 行) | 15.8 µs | 21.9 µs | 1.39 |
| QueryAll (20K 行) | 13.51 ms | 9.81 ms | 0.73 |
| Insert (2K) | 21.1 µs | 17.2 µs | 0.82 |
| BulkInsert (20K) | 1043.71 ms | 152.23 ms | 0.15 |
| BulkUpdate (20K) | 249.50 ms | 25.38 ms | 0.10 |
| TxHundredInserts (2K) | 235 µs | 235 µs | 1.00 |

另一份 2026-09-19 性能报告（Ryzen 9 8945HX，.NET 11 RC1）口径为相对 ADO.NET 地板：单操作耗时约为地板的 1.2 至 1.4 倍，单行族分配高 26% 至 45%（已知"分配税"）。该报告原数据被 gitignore，外部无法复核原始数据；耗时"只作量级参考（同机漂移可达 43%）"。

对 zero-nas 的含义：性能不是替换的理由，也不是替换的障碍。zero-nas 是 SQLite 单机、低并发的 NAS 场景，批量操作几乎不用（SqlSugar 侧仅 4 处 `Storageable`、无 BulkCopy），PalORM 的批量优势在此场景无从发挥；其主打的 AOT 收益对 zero-nas（常规 JIT 发布的 ASP.NET 应用）同样不适用。[推断]

### 1.4 成熟度评估

积极信号：迭代极快（今天发布 6.5.0，版本线 5.0.0 至 6.5.0 约 20 个版本）；测试规模大（6.5.0 时 Core 612/612、SourceGen 236/236、真库集成 292/292）；缺陷记录透明（每个缺陷带根因与验证）；6.0.0 之后基本向后兼容。

风险信号：star 数 1、issue 数为 0（可能是新项目无人问津，也可能是未经过真实用户群检验）；下载量千次级；单人项目（作者 PalDDD）；SQLite provider 在 NuGet 搜索中不可见；文档自述"FTS5/JSON1 扩展待迁移"（旧线描述）。对生产系统而言，这属于早期采用阶段的开源项目。[推断]

---

## 2. zero-nas 当前 ORM 使用画像

### 2.1 规模统计 [事实]

| 维度 | 数量 |
|---|---|
| 引用 SqlSugar 的文件 | 53 个（52 个含 `using SqlSugar;`） |
| 涉及代码行数 | 约 10,093 行（实体 1,964 + 仓储 3,657 + DbInitializer 401 + API 集成 1,356 + 测试 2,715） |
| 实体 | 26 个实体类（23 个实体文件），主键全部为 string GUID（仅 AlbumPhoto 为 AlbumId+PhotoId 复合主键） |
| 仓储 | 15 个 Repository 类 + 接口，全部 Scoped，统一注入 `ISqlSugarClient`（Singleton SqlSugarScope） |
| 测试 | 1,340 个 xUnit 测试方法；10 个测试文件直接依赖 SqlSugar（2,715 行） |
| 注册点 | Program.cs 单例注册 + Aop 日志（仅开发环境）；RepositoryServiceExtensions 15 行 Scoped 注册 |

### 2.2 用法特征：重 CRUD，轻高级特性 [事实]

逐文件扫描 129 处引用后的 API 分布（src 与 tests 合计）：

| 用法 | 数量 | 迁移难度 |
|---|---:|---|
| `Queryable<T>()` 链式查询（Where/OrderBy/First/ToList/Count/Any） | 213 | 低，一对一映射 |
| `Insertable` / `Updateable` / `Deleteable` | 79 / 25 / 37 | 低，但 Updateable 的 `SetColumns` 部分列更新需改写（见 4.5） |
| 原生 SQL（`Ado.ExecuteCommandAsync` / `Ado.SqlQueryAsync` + `SugarParameter`） | 23 处 / 33 个参数 | 中，需逐条改写为 `FormattableString` |
| `InnerJoin` | 9 | 低 |
| `Skip/Take` 分页 + `ToPageListAsync` | 15 + 1 | 中，ToPageListAsync 的 total 回填需拆成 Count + Skip/Take |
| `SqlFunc`（AggregateCount×3、MappingColumn CAST×4） | 7 | 中 |
| `Storageable` 原子 Upsert | 4 | 中，对应 BulkMergeAsync/SaveAsync，语义需验证 |
| `GroupBy`（真翻译成 SQL 的 3 处） | 3 | 高，见 4.5 |
| 递归 CTE（`WITH RECURSIVE`） | 2 | 中，走原生 SQL 可保留 |
| `OrderBy(string)` 动态排序 | 1 | 低，白名单列名可改表达式 switch |
| 事务（UseTran/BeginTran） | **0** | 无迁移成本（也意味着当前多步写入无原子性，可作为改造契机） |
| `[Navigate]` 导航属性 / Includes / QueryCache / FilterTable / 多租户 / 存储过程 / MiniProfiler | **0** | 无 |

关键结构性事实：

- 导航属性全部 `[SugarColumn(IsIgnore = true)]`（52 处），关联数据靠仓储层手工批量查询回填，不依赖 ORM 关系加载。这把迁移中最难的部分（关系映射）降维成了普通查询。
- 无迁移文件，schema 唯一来源是 `DbInitializer.CodeFirst.InitTables` + 25 个实体类型的硬编码数组。
- `ExecutionLogs` 表完全绕开 ORM（自建 DDL + 全原生 SQL），与 ORM 替换基本无关。
- Hangfire 用独立 SQLite 文件（hangfire.db），不受影响。
- `ErrorMiddleware` 用类型名字符串匹配捕获 SqlSugar 异常（弱耦合），替换时改一处即可。

已知潜在 bug（迁移时可顺势修复）：`ShareLinkFile` 实体存在于 ShareLink.cs（第 92 行起），但不在 `DbInitializer.EntityTypes` 的 25 个类型中，即 `ShareLinkFiles` 表当前不会被 InitTables 创建。迁移到 PalORM 后 `MigrateAsync` 会在启动时补齐该表（幂等新建语义反而修掉了这个 bug）。

### 2.3 历史背景：团队已经完整迁移过一次 ORM [事实]

2026-02-24 提交 `b32963d`「全面迁移 ORM 从 EF Core 到 SqlSugarCore 5.1.4.211」：60 个文件，+1,438 / −12,260 行，随后 `364dd55` 修 CodeFirst 可空约束、`c78f301` 清理残留、`043cf0e` 移除 Dapper。2026-02-05 的选型讨论文档（docs/sessions/2026-02-05-11-30）当时的结论是"保持 EF Core + Dapper"，团队最终仍执行了全量替换。这说明团队具备 ORM 全量迁移的实操经验，本次估算的工作量可参照该次节奏。

---

## 3. 能力对比矩阵

zero-nas 实际用到的 SqlSugar 能力逐项对照 PalORM：

| zero-nas 用法（位置） | SqlSugar 形态 | PalORM 对应物 | 差距评估 |
|---|---|---|---|
| 实体表映射 `[SugarTable("Users")]`（26 处） | 特性 | `[Table("Users")]` | 直接对应，但实体类须加 `partial`（源生成前提） |
| 主键 `[SugarColumn(IsPrimaryKey=true, Length=36)]`（26 处） | 特性 | `[Key(AutoIncrement=false)]` + `[Column(Length=36)]` | 直接对应；应用侧赋值 GUID 不受 PALORM034（SaveAsync 恒走 Update）影响，因项目不用 SaveAsync |
| 复合主键 AlbumPhoto（AlbumId+PhotoId） | 两个 IsPrimaryKey | 两个 `[Key]` | **传参格式未文档化**（GetAsync/DeleteAsync 复合键形参），需查源码验证。实际代码仅按 AlbumId 单列查询，暂不阻塞 |
| 索引 `[SugarIndex(...)]` 45 个（含 9 唯一索引） | 特性 | `[Index(Unique=...)]`（类级可多次）+ 单列 `[Unique]` | 对应物存在，具体签名需验证；复合索引 4 处需逐一声明 |
| 可空 `[SugarColumn(IsNullable=false)]` | 特性 | `[Required]` | 直接对应；364dd55 修过的 NOT NULL 问题需回归验证 |
| 忽略列 `[SugarColumn(IsIgnore=true)]` 52 处 | 特性 | `[NotMapped]` | 直接对应 |
| 简单查询 Queryable 链（213 处） | ISugarQueryable | `From<T>()` QueryBuilder | 直接对应；Where 用 `FormattableString` 插值而非表达式树，写法不同 |
| `Name.Contains(search)` / `MimeType.StartsWith("image/")` | 表达式自动翻 LIKE | **无对应操作符**，文档仅示例手写 `$"email LIKE {"%@example.com%"}"` | 约 10 处需手写 FormattableString LIKE，参数化由编译期保证 |
| `Select+Distinct`（Audit/Search/AI 仓储 4 处） | 链式 | **无 Distinct 操作符** | 改原生 SQL 或物化后去重，逐点设计 |
| `OrderBy("Size desc")` 动态排序（FileRepository L133） | 字符串列名 | **无字符串排序 API** | 4 个白名单列改表达式 switch，低风险 |
| `ToPageListAsync` + `RefAsync<int>`（UserRepository 1 处） | 分页+总数 | `ToPageAsync` 为 keyset 语义，非 offset+total | 改 `CountAsync` + `Skip/Take` 两次查询，语义需产品确认 |
| `SetColumns` 部分列更新（RefreshToken/Download/Quota/File/Media 共约 8 处） | Updateable.SetColumns | `From<T>().Where(...).Set(expr,value).ExecuteNonQueryAsync()` | 对应物存在，逐处改写 |
| `Storageable` + `WhereColumns` 原子 Upsert（SettingsRepository 4 处） | Storageable | `BulkMergeAsync` / `SaveAsync` | 语义近似，**WhereColumns 多列条件 Upsert 是否支持需验证** |
| `GroupBy` + `SqlFunc.AggregateCount`（Audit 2 处、Search 1 处） | 服务端分组聚合 | `GroupBy(expr)` + `Having(...)` 存在，**分组结果聚合投影支持度未文档化** | 高风险项，可能需要原生 SQL 兜底 |
| `Ado.SqlQueryAsync<T>` 原生查询（8 处，含 2 个 WITH RECURSIVE） | 原生 SQL + SugarParameter | `QueryAsync<T>($"...{param}...")` | 直接对应，插值自动参数化；递归 CTE 走此路径可原样保留 |
| `Ado.ExecuteCommandAsync` 原生命令（23 处：级联 DELETE、计数增减、CAST UPDATE） | 原生 SQL | `ExecuteAsync(FormattableString)` | 直接对应 |
| `SqlFunc.MappingColumn<double>` CAST（QuotaRepository 4 处） | 表达式翻译裸 SQL | FormattableString/Raw 手写 | 改写 |
| `InnerJoin`（AI/Media 仓储 9 处） | 表达式 Join | `InnerJoin<T>()` | 直接对应；LeftJoin 亦有 |
| 建表 `CodeFirst.InitTables`（25 类型） | 差异同步（含加列） | `MigrateAsync` 幂等新建（**不加列**） | **语义缺口，见 4.3** |
| 种子 `Insertable(roles/templates)`（约 280 行 YAML 数据） | Insertable | `SeedAsync` | 直接对应 |
| SQLite PRAGMA（WAL/busy_timeout 等 7 条，DatabaseMigrationExtensions） | Ado.ExecuteCommand | Provider 内置 PRAGMA 调优组 + 连接字符串 | 基本对应；`foreign_keys=ON` 需确认每会话重设机制 |
| 健康检查 `Ado.GetScalarAsync("SELECT 1")` | 原生 | `HealthCheckAsync()` / `ScalarAsync` | 直接对应 |
| Aop.OnLogExecuting 开发日志 | Aop | `IQueryInterceptor` | 对应物更强（任意环境可用，带脱敏） |
| 测试造数 `Insertable`（45 处）+ 内存 SQLite | TestDbHelper | DataSession + MigrateAsync + InsertAsync | 需重写；`:memory:` 需保持连接不关闭 |
| 测试 mock `ISqlSugarClient`/`ISugarQueryable`（UserRepositoryCacheTests 4 处接口） | NSubstitute mock 接口 | **QueryBuilder 是 struct，无接口可 mock** | 改为真实内存库测试（测试质量更高，但改写量大） |
| 编译目标 net10.0 | | **仅 net11.0** | **全解决方案升级框架** |
| MIT 应用 + SqlSugar（Apache-2.0 兼容闭源分发） | | **AGPL-3.0-only** | **法务阻塞** |

---

## 4. 关键风险详述

### 4.1 许可证冲突（阻塞级）[事实]

PalORM 6.5.0 全系包 license 表达式为 `AGPL-3.0-only`（nuspec 实测，Core 与 Sqlite 包一致）。zero-nas 为 MIT（LICENSE 头部：MIT License, Copyright 2024-2026 Nexus NAS Team）。AGPL 的传染性在"分发"时触发：用户下载运行 zero-nas 即构成对组合作品的分发，AGPL 第 13 条要求以 AGPL 许可提供全部对应源码。可选出路只有三条：与作者（PalDDD）洽谈双许可或商业授权；zero-nas 整体改 AGPL（与现有 MIT 定位冲突，需团队决策）；不替换。此项不因技术方案优劣而改变，建议作为第一个动作先联系作者。

### 4.2 .NET 11 硬绑定（高）[事实]

PalORM 6.5.0 与旧线 4.0.0 均只有 `net11.0`。zero-nas 六个项目（4 src + 2 test）全为 `net10.0`，且 CI 与本机生产链路均基于 .NET 10 生态（OpenTelemetry 1.15、Serilog.AspNetCore 10.0.0 等一批 10.x 包）。本机已装 11.0.100-rc.1 SDK，可本地构建，但 RC 版用于生产有风险，GA 预计在约一个月后（按年度发布节奏推断）。升级还牵动 docker-compose、CI 工作流、部署文档的镜像基础版本联动修改。

### 4.3 建表迁移语义缺口（高）[事实]

zero-nas 的 schema 演进模型是"启动时 InitTables 差异同步"（DbInitializer.cs 第 50 行注释原话），历史上靠它加过列（364dd55 修 NOT NULL 约束即依赖此机制）。PalORM `MigrateAsync` 文档原话"已建表不补齐"，FK 子句也不补到已建表。切到 PalORM 后每次发版新增列都必须自建迁移步骤（启动时检测 `PRAGMA table_info` 差集并执行 ALTER，或维护手写迁移脚本）。这不是不可解，是把"ORM 免费给的机制"变成"自己维护的机制"，且现有 25 表全部需要在首次迁移时与旧库对齐。

### 4.4 SQLite 引擎并存（中高，需 spike）[事实]+[推断]

现状：zero-nas 进程内是 `Microsoft.Data.Sqlite 9.0.0` + `SQLitePCLRaw.bundle_e_sqlite3 2.1.10`（标准引擎，SqlSugar 与 Hangfire.Storage.SQLite 共用）。PalORM.Sqlite 6.5.0 要求 `Microsoft.Data.Sqlite.Core 11.0.0-rc.1` + `SQLite3MC.PCLRaw.bundle 2.6.1`（加密引擎 e_sqlite3mc）。同一进程加载两个主版本不同的 Microsoft.Data.Sqlite 程序集与两套 SQLite 原生引擎，存在三种可能：高版本统一 Roll Forward 后一切正常；需显式初始化两套 Batteries 才能共存；出现原生符号冲突不可用。此问题必须先用最小工程实测，不能看文档下结论。

### 4.5 查询语义缺口清单（中）[事实]

- 无 Distinct 操作符：4 处 `Select+Distinct` 需改写。
- 无 LIKE/Contains/StartsWith 表达式翻译：约 10 处需手写参数化 LIKE。
- 无字符串动态排序：1 处改表达式 switch。
- `GroupBy` 服务端聚合投影的支持度未文档化：3 处（审计统计、搜索热词）可能要原生 SQL 兜底。
- 复合主键 `GetAsync/DeleteAsync` 传参格式未文档化：当前代码不触发，但属于埋雷。
- 表达式树每次调用重建（约 512 字节、0.5 至 1.6 µs，README 口径），热路径需提为 `static readonly`，这是与 SqlSugar 不同的性能心智。
- `WithCache` 是有界非 LRU 缓存，写后需 `EvictQueryCache()` 显式失效：zero-nas 现在用仓储层 `IMemoryCache`，可平移，但要知道两套缓存并存时的失效责任划分。

---

## 5. 工作量估算 [推断]

以 2026-02 EF Core 到 SqlSugar 迁移（60 文件，+1438/−12260，约一天密集完成）为节奏参照：

| 模块 | 内容 | 估时（人日） |
|---|---|---|
| 实体层 | 26 实体加 partial、特性翻译（SugarTable/SugarColumn/SugarIndex 约 100 处）、索引逐个核对 | 2 至 3 |
| 仓储层 | 15 个仓储、3,657 行逐方法重写；FileRepository(570)/MediaRepository(346)/AIRepository(331)/AuditRepository(322) 最重；23 处原生 SQL 改写 | 10 至 15 |
| 初始化与种子 | DbInitializer 401 行 + 280 行模板种子搬运 + 自建 ALTER 迁移机制 | 3 至 4 |
| API 集成 | Program.cs 注册、DatabaseMigrationExtensions PRAGMA、CoreServiceExtensions 探活、ErrorMiddleware 异常匹配、SqliteHealthCheck | 1 至 2 |
| 测试 | 10 个文件 2,715 行重写；UserRepositoryCacheTests 的接口 mock 改真实内存库；1,340 个测试全量回归 | 5 至 8 |
| 框架升级与 spike | net11.0 升级（含 CI/docker）、SQLite 引擎并存验证、4 个查询语义探针 | 3 至 5 |
| 联调回归与灰度 | 双写对照或影子验证、部署文档同步 | 3 至 5 |
| **合计** | | **27 至 42** |

该数字未含许可证谈判时间与 .NET 11 GA 等待时间。

---

## 6. 建议路径

若团队在解决许可证后仍决定推进，按以下顺序执行，每步设停止条件：

1. **探针一（半天）**：最小工程验证 PalORM.Sqlite 与现有 Microsoft.Data.Sqlite 9.0（SqlSugar/Hangfire）在同一 net11.0 进程共存。不通过则整体方案否决。
2. **探针二（半天）**：用 FileRepository 的 `WITH RECURSIVE` 面包屑查询、AuditRepository 的 GroupBy 统计、SettingsRepository 的 Storageable Upsert 三个最难原型各写一个 PalORM 版本。不通过则明确降级路线（部分查询保留 SqlSugar 双 ORM 并存，或全部原生 SQL 化）。
3. **探针三（半天）**：验证 `MigrateAsync` 对现有 nexus.db 的对齐行为（是否只建缺失表不碰存量），并设计缺列检测补齐机制。
4. **试点（3 至 5 人日）**：选 ShareRepository（122 行，含 1 处原生 SQL、1 处分页、1 处 Contains）做完整垂直迁移，跑通其集成测试，作为其余 14 个仓储的参照实现。
5. **分批推进**：按仓储依赖顺序每批 2 至 3 个，每批全量测试绿后再推进；`ShareLinkFiles` 表缺失 bug 在首批顺手修复。

停止条件：任一探针失败且无降级路线时，回到 SqlSugar，沉没成本控制在 2 人日内。

---

## 7. 备选方案对比

| 方案 | 法务 | 工作量 | 主要收益 | 主要代价 |
|---|---|---|---|---|
| 保持 SqlSugar（推荐） | 无问题 | 0 | 零风险 | 放弃 PalORM 的 AOT/编译期检查收益（而这两项对 zero-nas 当前价值有限） |
| 换 PalORM | **AGPL 冲突待解** | 27 至 42 人日 + 框架升级 | 编译期诊断、略优于 SqlSugar 的查询性能（本场景非瓶颈） | 许可证、RC 框架、迁移机制重建、生态孤岛（1 star 单人项目） |
| 换 Dapper（历史选项） | MIT，无冲突 | 15 至 25 人日 | 性能最高、生态最大 | 无迁移机制、手写 SQL 全面铺开（2026-02 讨论已评估过） |
| 混合：SqlSugar 保底 + Dapper 补热路径 | 无冲突 | 3 至 5 人日 | 针对性优化、风险可控 | 两套数据访问风格并存，需约定边界 |

---

## 8. 附：本报告事实的查证来源

- PalORM 仓库：GitHub API（元数据、目录树）、raw 文档（README、docs/功能特性.md、docs/API参考.md、perf-budgets.md、CHANGELOG.md、Directory.Build.props、src/PalORM.Sqlite/PalORM.Sqlite.csproj）
- PalORM 包：NuGet 搜索 API 与 flat container nuspec（版本、依赖、license、TFM，2026-10-14 实测）
- zero-nas 代码：逐文件扫描 53 个引用文件；grep 计数 129 处引用、1,340 个测试方法；Program.cs、DbInitializer.cs、FileRepository.cs 原文核对
- 历史迁移：git 提交 b32963d、364dd55、c78f301、043cf0e、94f32f3 及 2026-02-05 选型讨论文档
