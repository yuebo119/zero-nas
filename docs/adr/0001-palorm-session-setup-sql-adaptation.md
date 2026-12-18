# ADR-0001：PalORM 7.1 池化会话 SessionSetupSql 回归的应用层适配

- 状态：已采纳（2026-12-02）
- 相关：`backend/src/Nexus.Infrastructure/Data/PalSessionPool.cs`、`PragmaPerSessionTests`、`PalSessionPoolTests`

## 背景

PalORM 6.7.0 起，`DataSessionPool.RentAsync` 在租出时无条件调用 `PrepareForRentAsync` → `InitializeConnectionAsync`。而 `DbOptions.SessionSetupSql` 只在会话自身被标脏（`_connectionStateMayBeDirty`）时执行。新建会话路径 `CreateAsync` 先执行 SessionSetupSql，随后 `CreateFreshSessionAsync` 的 `PrepareForRentAsync` 因句柄已被 `InvalidateConnectionInitialization` 摘除登记而重跑完整 Provider PRAGMA（`cache_size=-65536`、`busy_timeout=5000` 等），把用户配置覆盖回默认值。6.6.0 无 `PrepareForRentAsync`，无此问题。

7.1.0 实测仍存在（`PragmaPerSessionTests` 红：期望 `cache_size=-12345`，实际 `-65536`）；2026-12-17 升级 7.8.0 时裸池复测仍存在（新建会话 `cache_size=-2000`，即 Provider 默认 2MB）。上游为第三方库（github.com/yuebo119/PalORM），至 7.8.0 无修复版本。

## 决策

在应用层引入 `PalSessionPool` 包装 `DataSessionPool<SqliteProvider>`：每次租出后通过 `DataSession.GetRawConnection()` 重新执行 `DbOptions.SessionSetupSql`。所有数据访问（Repository、健康检查、备份作业、执行日志、DI 注册、测试基类）统一经此租出。

失败路径：SessionSetupSql 执行失败时关闭物理连接，下次租出 PalORM 判定连接不健康并丢弃重建，半初始化会话不进入下一租期。

## 拒绝的备选方案

1. **自定义 `IDbProvider` 转发 `SqliteProvider`**：`IDbProvider` 有 9 个 `static abstract` + 26 个 `static virtual` 成员。自定义类型必须全量转发才能保持行为一致（模块初始化、脏标记、唯一约束检测等都在 Provider 内）；且 Provider 是 `static` 接口，无法接收实例级 `DbOptions.SessionSetupSql`，只能读静态单例。PalORM 升级新增 virtual 成员时转发实现会静默走默认行为，漂移风险高。
2. **放弃池化，每次 `DataSession.CreateAsync`**：CreateAsync 路径的 SessionSetupSql 顺序正确，但丧失连接复用与惰性晋升收益（会话构造税与每操作分配回归）。
3. **把 PRAGMA 写进连接字符串**：SQLite 连接串只支持 `Default Timeout`/`Cache`/`Mode`/`Pooling`，`cache_size`/`mmap_size`/`synchronous`/`temp_store`/`foreign_keys` 无对应项。
4. **等待上游修复**：上游无时间线；适配层功能完整，等待不产生阻塞。

## 后果

- 每次租出多执行一组 PRAGMA（Provider 注释实测约 8.6µs/3KB），换取 `database.json` 的调优配置在池化形态下确定生效。
- `SessionSetupSql` 为空时包装层不注入额外命令（`PalSessionPoolTests.RentAsync_WithoutSessionSetupSql_LeavesProviderDefaults` 锁定）。
- 上游修复（Initialize 后保证 SessionSetupSql 最后生效）后，可移除 `PalSessionPool` 并恢复直接注入 `DataSessionPool<SqliteProvider>`；届时 `PragmaPerSessionTests` 与 `PalSessionPoolTests` 需同步调整。升级 PalORM 时先以裸池（不经包装层）复测租出后的 `PRAGMA cache_size` 是否保持，再决定是否继续保留本层。
