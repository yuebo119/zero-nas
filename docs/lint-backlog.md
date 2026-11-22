# Lint 与编译警告台账

本文件登记**已知但不处置**的静态检查项，附判定理由与复活触发条件。
目标不是把数字归零，而是让每一条残留都可解释、可检索。

处置优先级：能在不改变行为的前提下一行修掉的，直接修（已做完的见文末「已清零」）；
需要改数据访问层、改全局序列化约定或改产品行为的，登记在这里等明确决策。

## 前端 eslint

### 已豁免：`@next/next/no-img-element`（14 个文件）

这些 `<img>` 的 src 是带 access token 的跨域 API 地址，形如
`http://localhost:5000/api/v1/files/{id}/thumbnail?token=xxx`。改用 `next/image`
会有两个问题：服务端优化器会把带 token 的 URL 整体缓存（token 泄漏），以及用户重新
登录后 token 变化导致缓存全部失效。这些图片本身已由 `LazyImage` 或原生
`loading="lazy"` 做懒加载，优化收益有限。

豁免按文件列在 `frontend/eslint.config.mjs` 的 override 块里，并附了同样说明。
新增 `<img>` 若不属于此类（例如静态资源、公网图片），应改回 `<Image />` 并同步
从该列表移除对应文件。

### 未处置：React Compiler 规则集（102 处）

`eslint-plugin-react-hooks` 7.x 的 recommended 预设打包了 React Compiler 规则
（set-state-in-effect / immutability / refs 等）。本项目未启用 React Compiler，
因此 `frontend/eslint.config.mjs` 只启用了经典两条（rules-of-hooks +
exhaustive-deps）。

复活触发：项目决定采纳 React Compiler 时开启该规则集，并按这 102 处清单整改。

## 后端编译警告

### 已抑制：`PALORM002`（528 处）

PalORM 的映射约定就是属性名即列名，该提示只是告知「未标 [Column] 所以按约定映射」。
给全部实体属性补 `[Column]` 是纯噪声。在 `backend/.editorconfig` 置为 none。

注意该分析器只认 `dotnet_diagnostic` 前缀，`dotnet_analyzer_diagnostic` 不生效
（两种前缀实测对比过）。

### 未处置：`PALORM005` 循环内数据库调用（13 个站点）

逐站点核查结论：

| 站点 | 形态 | 判定 |
|---|---|---|
| `ShareRepository.GetByOwnerAsync` | 按 `FileIdChunkSize` 分片查询后在内存合并分页 | **已是优化后的写法**。文件数量大时无界 IN 会撑爆 SQLite 变量上限，分片是必要的，不是待修的 N+1 |
| `SettingsRepository.SaveManyAsync`、`RoleRepository.SaveManyAsync` | 启动时按 key/name 逐条 upsert | 行数在十量级、只在启动跑一次，批量改写收益低于风险 |
| `FolderPermissionRepository.UpdateManyAsync` | 逐条 update + 逐条失效内存缓存 | update 可批量，但缓存失效必须逐条；混在一起改写收益有限 |
| `FileRepository.UpdateManyAsync` | 逐条 update 实体列表 | **唯一可能大的 N**（批量移动/删除时可上千）。PalORM 6.5 有 `BatchUpdateSqlBuilder`，但它是按方言分支的底层 SQL 构建器（参数池、Postgres 走 Unnest），接入需单独一轮并配集成测试 |
| `AIRepository.DeleteManyAsync`、`ComposeRepository.DeleteVersionsAsync` | 逐条 delete | 实际行数小；且 PalORM 无高层批量删除入口 |

复活触发：`FileRepository.UpdateManyAsync` 所在路径出现可测量的慢查询，或需要支持
万级批量文件操作时，接入 `BatchUpdateSqlBuilder` 并补集成测试。

## 已清零（2026-10-19 清理轮）

- `CS8625` 无法将 null 字面量转换为非 null 引用类型（13 处）：根因是
  `ApiResponse<T>.Ok(T data, ...)` 的入参不可空，而删除/启停类响应习惯传
  `Ok(null, "消息")`。改为 `Ok(T? data, ...)`，与 `Data` 属性本身的 `T?` 一致。
- `CS0618` Fido2Configuration.ServerDomain/ServerName 已过时（2 处）：改用
  RPID/RPName。
- 前端 `react-hooks/exhaustive-deps`（14 处）：区分两类，缺稳定引用的直接补依赖
  （next-intl 的 `t`、父组件传入的 callback），组件内函数改为 `useCallback`
  后补依赖；`ComposeServiceLogs` 卸载清理里的 ref 读取加带理由的行内禁用。
- 前端 `@typescript-eslint/no-explicit-any`（1 处）：`FilePreview` 的
  `t(errorMessage as any)`。根因是 `errorMessage` 混用 i18n key 与已翻译文本，
  统一为 key 形态后 cast 自然消失，同时消掉一处二次翻译。

## 时区口径（待决策，未改代码）

所有实体时间列都写 `DateTime.UtcNow`，但经 SQLite 文本列往返后 `DateTimeKind`
丢失（变为 Unspecified），`System.Text.Json` 因此不带 `Z` 后缀输出；前端
`new Date(str)` 把无后缀字符串当本地时间解析，于是**除执行日志外的所有时间戳都把
UTC 墙上时间直接显示成本地时间**（本机 UTC+8，差 8 小时）。

执行日志是唯一的例外：`ExecutionLogService` 用 `DateTime.UtcNow.ToString("O")`
存字符串，`O` 格式带 `Z`，前端按 UTC 正确转换成本地时间。两条路径在同一页面
显示不一致即由此而来。

不半修的原因：只把备份/快照一类 DTO 归一成 UTC，会让同一页面里备份时间与文件
修改时间互相差 8 小时，比现在的一致更糟。彻底的修法有两种，都需要产品决策：

1. 在 DTO 边界统一 `DateTime.SpecifyKind(x, Utc)`，全部时间显示正确（相对当前会
   整体偏移 8 小时，用户可见变化）。
2. 保持现状但在文档与 UI 上明确「所有时间为 UTC」。

风险点：媒体EXIF 取到的时间是相机本地时间（Kind 同为 Unspecified），方案 1 会把它
误标成 UTC，需要单独区分存储。
